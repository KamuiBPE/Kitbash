// PlayerCombat.cs
// 作用：M4 战斗核心——三套武器的普攻/重击（含蓄力）、Q/E 技能、技力、回血、受击无敌与吸血。
// 技巧：招式参数集中在 NormalProfile / HeavyProfile 表里，命中判定用 DamageMath 的扇形/线段/圆形；伤害结算走 4.3 的取整规则。
// 第九轮（v1.16）：首=普攻、中=重击、后=Q、末=E 各管各的模组；普攻挥到一半才出特效/结算，每段结束固定 0.3s 后摇，攻速封顶 200%。
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Weapons;
using Kitbash.Enemies;

namespace Kitbash.Combat
{
    /// <summary>玩家战斗控制器（挂在玩家身上）。</summary>
    public class PlayerCombat : MonoBehaviour
    {
        public PlayerController Controller;
        public Health Health;
        public WeaponRuntime Weapon;
        public WeaponView View;

        public int Tech { get; private set; }
        public int MaxTech { get; private set; } = 20;
        public int HealCharges { get; private set; } = 1;
        public int HealEnergy { get; private set; }

        /// <summary>第七轮 #3：初始房内所有武器技能不消耗技力（只在初始房为 true，由 GameBootstrap 切换）。</summary>
        public bool FreeSkills;

        public bool IsCharging { get; private set; }
        public float ChargeRatio { get; private set; }
        public bool HolyStance => Time.time < _holyStanceUntil;
        /// <summary>受击无敌：受击后的 0.3s、圣枪形态全程，以及 Shift 冲刺赋予的无敌帧（第十轮反馈 #5：0.5s）。</summary>
        public bool IsInvulnerable => Time.time < _invulnUntil || HolyStance || (Controller != null && Controller.IsInvulnerable);

        public int PanelAttack => 5 + (Weapon != null ? Weapon.BonusAttack : 0);
        public int DefensePercent => Weapon != null ? Weapon.BonusDefensePercent : 0;
        public int LifestealPercent => Weapon != null ? Weapon.BonusLifestealPercent : 0;
        public int AspdPercent => 100 + (Weapon != null ? Weapon.BonusAttackSpeedPercent : 0) + (Time.time < _aspdBuffUntil ? 40 : 0);

        private bool _busy;
        /// <summary>是否正在普攻（含后摇）。只有普攻期间才缓存左键，重击不缓存。</summary>
        private bool _normalBusy;
        private float _chargeStart;
        /// <summary>本次按住右键时的攻速倍率快照（蓄力过程中攻速 buff 到期也不改变本次蓄力节奏）。</summary>
        private float _chargeAspdMul = 1f;
        private float _invulnUntil;
        private float _flashUntil;
        private float _damageBuffUntil;
        private float _aspdBuffUntil;
        private float _extraCrackUntil;
        private float _holyStanceUntil;
        private SpriteRenderer _playerRenderer;

        // 三段连招（反馈 #2）：一次点击出一段，窗口内再点出下一段
        private const float ComboWindow = 0.5f;
        private int _comboStep;
        private float _comboExpire;
        /// <summary>最近一次在普攻出招期间按下的左键时刻（只缓存一次点击意图）。</summary>
        private float _bufferedAttackAt = -999f;

        // 第九轮反馈 #2 + 第十轮反馈 #4：普攻节奏（三套武器通用）
        /// <summary>100% 攻速时每一段普攻动作（前摇 + 挥砍/戳刺）做完后的基础后摇，单位秒。实际时长 = 本值 ÷ 攻速倍率。</summary>
        public const float NormalRecovery = 0.3f;
        /// <summary>
        /// 攻速倍率上限 200%。第十轮反馈 #4：攻速只影响「普攻后摇」和「重击蓄力时间」——
        /// 前摇 / 挥砍 / 戳刺 / 点按重击动作都是固定时长，不再被攻速缩短。
        /// </summary>
        public const float MaxAttackSpeedMul = 2.0f;
        /// <summary>后摇结束前这段时间内的左键点击会被缓存，收招一结束立刻接下一段（不会让出招早于后摇）。</summary>
        public const float AttackBufferWindow = 0.25f;

        // 右键点按重击的术中/后摇（反馈 #6）
        /// <summary>点按重击的挥扫时长：挥到一半（0.15s）命中并出金扇，挥完再进 0.3s 后摇。</summary>
        public const float HeavySwingTime = 0.3f;
        private const float HeavyRecovery = 0.3f;

        // 蓄力起止（反馈 #7）：100% 攻速时 0.5s 开始算蓄，总计 1.5s 蓄满；第十轮反馈 #4 起整体按攻速倍率缩短
        public const float ChargeStartTime = 0.5f;
        public const float ChargeFullSpan = 1.0f;

        // 自动化测试用的瞄准注入（不依赖真实鼠标）
        private bool _useTestAim;
        private Vector2 _testAim;

        /// <summary>当前攻速倍率：由面板攻速换算，并夹在 [20%, 200%] 之间。只用于缩短普攻后摇和重击蓄力。</summary>
        private float SpeedMul => Mathf.Clamp(AspdPercent / 100f, 0.2f, MaxAttackSpeedMul);
        private float DamageMul => Time.time < _damageBuffUntil ? 1.3f : 1f;

        /// <summary>普攻模组（只由首部武器类型决定）。前摇/动作时长固定（秒），不随攻速变化。</summary>
        private struct NormalProfile
        {
            public int Hits;
            public float Arc;
            public float Radius;
            public float Windup;
            public float SwingTime;
            public float ThrustTime;
        }

        /// <summary>点按重击的挥扫扇区（只由中部武器类型决定）。</summary>
        private struct HeavyProfile
        {
            public float Arc;
            public float Radius;
        }

        /// <summary>是否正在出招（普攻含后摇 / 点按重击）。自动化测试与输入缓存用。</summary>
        public bool IsBusy => _busy;

        /// <summary>当前面板攻速换算出的有效普攻倍率（已封顶，测试用）。</summary>
        public float EffectiveAttackSpeedMul => SpeedMul;

        /// <summary>当前攻速下实际的一段普攻后摇时长（秒）：基础 0.3s ÷ 攻速倍率。</summary>
        public float EffectiveNormalRecovery => NormalRecovery / SpeedMul;

        /// <summary>当前攻速下重击从按下到开始蓄力（可松手放蓄力重击）的门槛时长（秒）：0.5 ÷ 攻速倍率。</summary>
        public float EffectiveChargeStartTime => ChargeStartTime / SpeedMul;

        /// <summary>当前攻速下重击从起蓄到蓄满的跨度（秒）：1.0 ÷ 攻速倍率。</summary>
        public float EffectiveChargeFullSpan => ChargeFullSpan / SpeedMul;

        private void Awake()
        {
            _playerRenderer = GetComponentInChildren<SpriteRenderer>();
            if (Health == null) Health = GetComponent<Health>();
        }

        public void SetWeapon(WeaponRuntime weapon)
        {
            Weapon = weapon;
            if (Health != null) Health.Configure(20 + weapon.BonusHealth, true);
            Tech = MaxTech;
        }

        /// <summary>
        /// 把武器属性（部件词条 + 宝石）算出来的生命上限同步到 Health（反馈 #4）。
        /// 装备/镶嵌/替换部件都只调 Weapon.Recalculate()，不会通知这里，所以每帧顺手比一次最省心，
        /// 也覆盖读档、换武器等所有路径。
        /// 注意：必须在 timeScale==0（背包打开）时也执行，否则镶嵌完要关背包才生效。
        /// </summary>
        private void SyncMaxHealth()
        {
            if (Health == null || Weapon == null) return;
            int want = 20 + Weapon.BonusHealth;
            if (want != Health.Max) Health.SetMax(want, true);
        }

        public void SetLayer(int layer)
        {
            MaxTech = 20 + (Mathf.Clamp(layer, 1, 3) - 1) * 20;
            Tech = MaxTech;
        }

        /// <summary>读档恢复技力/回血状态。</summary>
        public void RestoreState(int tech, int healCharges, int healEnergy)
        {
            Tech = Mathf.Clamp(tech, 0, MaxTech);
            HealCharges = Mathf.Max(0, healCharges);
            HealEnergy = Mathf.Clamp(healEnergy, 0, 10);
        }

        private void Update()
        {
            if (Health == null) return;

            // 先同步生命上限：背包打开时 timeScale=0，必须在这之前执行（反馈 #4）
            SyncMaxHealth();

            if (Health.IsDead) return;
            if (Time.timeScale == 0f) return; // 背包/暂停时不响应
            if (View != null) View.SetAim(AimDir());

            // 普攻：点一次出一段；连招窗口过期就回到第一段（反馈 #2）
            if (!_busy && _comboStep > 0 && Time.time > _comboExpire) _comboStep = 0;

            // 第九轮反馈 #2：左键只在「真正能出手」时开一段普攻；出招中再点不会加速，
            // 只会把这一次点击意图缓存下来（后摇快结束时），等后摇走完才接下一段。
            if (Input.GetMouseButtonDown(0))
            {
                if (!_busy) StartCoroutine(NormalAttackStep());
                else if (_normalBusy) _bufferedAttackAt = Time.time;
            }

            // 右键：短按点按重击 / 长按蓄力（反馈 #6 / #7）
            // 第十轮反馈 #4：100% 攻速时 0.5s 起蓄、1.5s 蓄满；攻速越高，起蓄门槛和蓄满所需时间按同一倍率缩短
            if (Input.GetMouseButtonDown(1) && !_busy)
            {
                IsCharging = true;
                _chargeStart = Time.time;
                _chargeAspdMul = Mathf.Max(0.2f, SpeedMul);
                ChargeRatio = 0f;
            }
            if (IsCharging)
            {
                float held = Time.time - _chargeStart;
                float chargeStart = ChargeStartTime / _chargeAspdMul;
                float chargeSpan = ChargeFullSpan / _chargeAspdMul;
                ChargeRatio = Mathf.Clamp01((held - chargeStart) / chargeSpan);

                if (Input.GetMouseButtonUp(1))
                {
                    IsCharging = false;
                    if (held < chargeStart)
                    {
                        // 不到起蓄门槛算点按重击（100% 攻速时门槛 0.5s）
                        StartCoroutine(HeavyTapRoutine());
                    }
                    else
                    {
                        ChargedHeavy(Mathf.Clamp01((held - chargeStart) / chargeSpan));
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.Q)) CastQ();
            if (Input.GetKeyDown(KeyCode.E)) CastE();
            if (Input.GetKeyDown(KeyCode.R)) UseHeal();
            if (Input.GetKeyDown(KeyCode.F3)) TakeHit(6f); // 调试受击
        }

        // ---------------- 招式 ----------------

        /// <summary>
        /// 打一段普攻：点一次出一段，段数在连招窗口内递增。
        /// 第九轮反馈 #1/#2 + 第十轮反馈 #4 后的节奏（三套武器通用）：
        ///   前摇（固定，无特效无伤害）→ 挥扫/戳刺动作（固定）→ 动作过半命中并出特效 → 把动作做完
        ///   → 后摇（基础 0.3s ÷ 攻速倍率，随攻速增加而缩短）。
        /// 整段期间 _busy 都为 true，鼠标点得再快也不会缩短任何一段；攻速只缩短后摇与重击蓄力（封顶 200%）。
        /// 普攻模组只看【首】部，和重击/Q/E 用哪个部位无关（第九轮反馈 #3）。
        /// </summary>
        private IEnumerator NormalAttackStep()
        {
            _busy = true;
            _normalBusy = true;
            _bufferedAttackAt = -999f;
            yield return null;

            if (HolyStance)
            {
                yield return HolyDash();
                _normalBusy = false;
                _busy = false;
                yield break;
            }

            // 攻速快照：只用来缩短这一段的后摇；前摇、挥扫、戳刺的动画时长固定，保证特效时机永远对准动作中点
            float recovery = NormalRecovery / SpeedMul;
            WeaponType attackType = PartWeapon(PartSlot.Head);
            NormalProfile p = GetNormalProfile(attackType);
            int hits = Mathf.Max(1, p.Hits);
            int step = Mathf.Clamp(_comboStep, 0, hits - 1);

            // 1) 前摇：武器还没挥出去，不出特效也不结算伤害
            yield return new WaitForSeconds(p.Windup);

            Vector2 dir = AimDir();
            // 第七轮 #1：长枪三段 = 戳刺 / 戳刺 / 上挑横扫，只有第三段是扇形
            bool spear = attackType == WeaponType.Spear;
            bool spearSweep = spear && hits >= 3 && step == hits - 1;

            if (spear && !spearSweep)
            {
                // 2a) 戳刺（长枪前两段）：武器从收回到伸到最前再收回，峰值在动作正中。
                //     伤害在枪尖伸到最前时结算；按第七轮 #1 不画扇形特效，前刺的枪身本身就是表现。
                float thrust = p.ThrustTime;
                float thrustHalf = thrust * 0.5f;
                if (View != null) View.PlayThrust(dir, 0.9f, thrust);
                yield return new WaitForSeconds(thrustHalf);
                HitSector(dir, p.Radius, p.Arc, 0.7f, false);
                yield return new WaitForSeconds(thrust - thrustHalf);
            }
            else
            {
                // 2b) 横扫（骑士剑普攻 / 巨斧普攻 / 长枪第三段）：
                //     起手只让武器转起来；挥到一半（武器正指向瞄准方向）才生成扇形并结算伤害。
                float swing = p.SwingTime;
                float swingHalf = swing * 0.5f;
                float dirSign = step % 2 == 0 ? 1f : -1f;
                if (View != null) View.PlaySwing(p.Arc * dirSign, swing);
                yield return new WaitForSeconds(swingHalf);
                HitSector(dir, p.Radius, p.Arc, 0.7f, false);
                CombatVisuals.Slash(transform.position, dir, p.Arc, p.Radius,
                    new Color(1f, 1f, 1f, 0.75f), Mathf.Max(0.1f, swing));
                // 武器把剩下的半程挥完
                yield return new WaitForSeconds(swing - swingHalf);
            }

            // 3) 后摇（随攻速缩短）：这段时间 _busy 仍为 true，任何左键点击都不会立刻开下一段
            yield return new WaitForSeconds(recovery);

            // 4) 收招结束才推进连招段数并开窗口（从玩家真正能再次出手时开始计时，不会被 0.3s 后摇吃掉）
            _comboStep = (step + 1) % hits;
            _comboExpire = Time.time + ComboWindow;
            _normalBusy = false;
            _busy = false;

            // 5) 玩家在后摇快结束的窗口内点过左键：立刻接下一段。出手时间仍是在后摇走完之后，不会加快攻速。
            float bufferedAt = _bufferedAttackAt;
            _bufferedAttackAt = -999f;
            if (Time.time - bufferedAt <= AttackBufferWindow)
            {
                StartCoroutine(NormalAttackStep());
            }
        }

        /// <summary>
        /// 右键点按重击（反馈 #6）：挥扫动作共 0.3s，挥到一半（0.15s）时结算伤害并出金色扇形，
        /// 挥完再 0.3s 后摇才能再次出手（总时长与原来一致，只是特效/命中挪到了武器真正扫过的那一瞬）。
        /// 重击模组只看【中】部（第九轮反馈 #3）。
        /// </summary>
        private IEnumerator HeavyTapRoutine()
        {
            _busy = true;
            yield return null;

            WeaponType heavyType = PartWeapon(PartSlot.Mid);
            HeavyProfile p = GetHeavyProfile(heavyType);
            Vector2 dir = AimDir();
            float half = HeavySwingTime * 0.5f;
            if (View != null) View.PlaySwing(p.Arc, HeavySwingTime);

            // 前半个挥扫：只转武器，不出特效
            yield return new WaitForSeconds(half);

            // 挥到一半：命中 + 金色扇形
            HitSector(dir, p.Radius, p.Arc, 1.5f, true);
            CombatVisuals.Slash(transform.position, dir, p.Arc, p.Radius,
                new Color(1f, 0.9f, 0.5f, 0.9f), HeavySwingTime);

            // 第五轮反馈 #3：巨斧的「重击」也要留地面裂痕（点按重击比蓄力砸地短一些）
            if (heavyType == WeaponType.Axe)
            {
                CombatVisuals.Crack(transform.position, dir, 4.5f, new Color(1f, 0.95f, 0.88f, 1f));
            }

            // 把剩下的半程挥完，再进后摇：这段时间内不能再出普攻/重击
            yield return new WaitForSeconds(half);
            yield return new WaitForSeconds(HeavyRecovery);
            _busy = false;
        }

        /// <summary>蓄力重击的模组只看【中】部（第九轮反馈 #3）：剑=月牙剑气、枪=连续突刺、斧=砸地裂痕。</summary>
        private void ChargedHeavy(float ratio)
        {
            StartCoroutine(ChargedHeavyRoutine(Mathf.Clamp01(ratio)));
        }

        /// <summary>
        /// 蓄力重击协程：月牙剑气和巨斧砸地都等武器挥到一半时才放出，
        /// 不再一松手特效就先于挥砍出现（第九轮反馈 #1 的同一原则）。
        /// </summary>
        private IEnumerator ChargedHeavyRoutine(float ratio)
        {
            Vector2 dir = AimDir();
            switch (PartWeapon(PartSlot.Mid))
            {
                case WeaponType.KnightSword:
                {
                    // 反馈 #7：向鼠标方向发射有飞行速度的月牙剑气，沿途伤害
                    float mult = 1.5f + ratio;
                    const float swing = 0.2f;
                    if (View != null) View.PlaySwing(120f, swing);
                    yield return new WaitForSeconds(swing * 0.5f);
                    CrescentWave.Spawn(transform.position, dir,
                        CrescentRangePixels / PixelArt.PPU, mult, this);
                    break;
                }

                case WeaponType.Spear:
                    yield return ThrustBurst();
                    break;

                default:
                    yield return AxeSlamRoutine(dir);
                    break;
            }
        }

        /// <summary>
        /// 长枪 E（第七轮 #2 / #4）：连续 4 次朝鼠标方向的冲刺式突刺——和冲刺同样的时长/速度，
        /// 角色换冲刺贴图、连人带武器向前冲，每一下重新读取鼠标方向；撞墙/撞目标会停在前面。
        /// </summary>
        private IEnumerator ThrustBurst()
        {
            var rb = GetComponent<Rigidbody2D>();
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = AimDir();                 // 每一下都跟随鼠标指针
                float dashTime = Controller != null ? Controller.dodgeDuration : 0.28f;
                float dashDist = (Controller != null ? Controller.dodgeSpeed : 10f) * dashTime;

                Vector2 start = transform.position;
                Vector2 end = ClampDashEnd(start, start + dir * dashDist, dir);
                float moved = Vector2.Distance(start, end);

                if (Controller != null) Controller.PlayDashPose(dir, dashTime);   // 角色冲刺贴图
                if (View != null) View.PlayThrust(dir, 1.2f, dashTime);            // 武器前刺

                float t = 0f;
                while (t < dashTime)
                {
                    t += Time.deltaTime;
                    Vector2 pos = Vector2.Lerp(start, end, Mathf.Clamp01(t / dashTime));
                    if (rb != null) rb.position = pos; else transform.position = pos;
                    yield return null;
                }
                if (rb != null) rb.position = end; else transform.position = end;

                // 沿突刺路径结算伤害（冲刺段 + 枪尖长度）
                HitLine(start, dir, moved + 1.6f, 1.4f, 0.6f, true);
                CombatVisuals.Wave(start, dir, Mathf.Max(1.5f, moved + 1.2f), new Color(0.8f, 0.95f, 1f, 0.75f));

                // 第十轮反馈 #4：攻速只作用于普攻后摇与重击蓄力，不再改变连刺之间的节奏
                yield return new WaitForSeconds(0.28f);
            }
        }

        /// <summary>冲刺/戳刺位移的防穿墙夹取：沿 dir 圆投射，撞到墙或带碰撞体的目标就停在前面。</summary>
        private Vector2 ClampDashEnd(Vector2 start, Vector2 end, Vector2 dir)
        {
            float dist = Vector2.Distance(start, end);
            if (dist <= 0.01f) return end;
            var hits = Physics2D.CircleCastAll(start, 0.24f, dir, dist);
            float nearest = dist;
            for (int h = 0; h < hits.Length; h++)
            {
                if (hits[h].collider == null || hits[h].collider.gameObject == gameObject) continue;
                if (hits[h].collider.isTrigger) continue;
                if (hits[h].distance < nearest) nearest = hits[h].distance;
            }
            if (nearest < dist) end = start + dir * Mathf.Max(0f, nearest - 0.05f);
            return end;
        }

        /// <summary>巨斧蓄力砸地：挥扫 0.25s，挥到一半（0.125s）斧头落地时才结算命中并生成裂痕。</summary>
        private IEnumerator AxeSlamRoutine(Vector2 dir)
        {
            const float swing = 0.25f;
            if (View != null) View.PlaySwing(180f, swing);
            yield return new WaitForSeconds(swing * 0.5f);

            HitLine(transform.position, dir, 3.2f, 1.8f, 2.0f, true);
            HitLine(transform.position, dir, 7f, 1.2f, 2.0f, true);
            CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.95f, 0.88f, 1f));

            if (Time.time < _extraCrackUntil)
            {
                HitLine(transform.position, dir, 7f, 1.2f, 2.0f, true);
                CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.95f, 0.88f, 1f));
            }
        }

        private void CastQ()
        {
            // 第七轮 #3：初始房内练招不消耗技力
            if (!FreeSkills)
            {
                if (Tech < 10) return;
                Tech -= 10;
            }

            // 第九轮反馈 #3：Q 技能模组只看【后】部
            switch (PartWeapon(PartSlot.Rear))
            {
                case WeaponType.KnightSword:
                    _damageBuffUntil = Time.time + 20f;
                    CombatVisuals.Ring(transform.position, new Color(0.5f, 0.7f, 1f, 0.9f));
                    break;
                case WeaponType.Spear:
                    _aspdBuffUntil = Time.time + 20f;
                    CombatVisuals.Ring(transform.position, new Color(0.6f, 1f, 0.7f, 0.9f));
                    break;
                default:
                    _extraCrackUntil = Time.time + 20f;
                    CombatVisuals.Ring(transform.position, new Color(1f, 0.6f, 0.4f, 0.9f));
                    break;
            }
        }

        private void CastE()
        {
            // 骑士形态（由【后】部为骑士剑的 Q 开启）生效期间，E 的技力消耗降为 5；E 的具体模组由【末】部决定
            int cost = Time.time < _damageBuffUntil ? 5 : 10;
            if (FreeSkills) cost = 0;   // 第七轮 #3：初始房内不消耗技力
            if (Tech < cost) return;

            // 第九轮反馈 #3：E 技能模组只看【末】部
            switch (PartWeapon(PartSlot.Tip))
            {
                case WeaponType.KnightSword:
                {
                    Tech -= cost;
                    Vector2 target = MouseWorld();
                    // 反馈 #2：剑尖落点 = 鼠标点，伤害与金色十字都在落地那一刻结算
                    var self = this;
                    CombatVisuals.HolySword(target, Color.white, () =>
                    {
                        if (self == null) return;
                        self.HitCircle(target, CombatVisuals.HolySwordDamageRadius, 3.0f, true);
                    });
                    break;
                }
                case WeaponType.Spear:
                {
                    Tech -= cost;
                    float duration = 5f + Mathf.Floor((AspdPercent - 100) / 20f);
                    _holyStanceUntil = Time.time + duration;
                    _invulnUntil = Mathf.Max(_invulnUntil, _holyStanceUntil);
                    CombatVisuals.Ring(transform.position, new Color(1f, 0.9f, 0.4f, 1f));
                    break;
                }
                default:
                {
                    Tech -= cost;
                    Vector2 dir = AimDir();
                    for (int i = -1; i <= 1; i++)
                    {
                        Vector2 crackDir = Quaternion.Euler(0f, 0f, i * 15f) * dir;
                        HitLine(transform.position, crackDir, 7f, 1.1f, 1.5f, true);
                        CombatVisuals.Crack(transform.position, crackDir, 7f, new Color(1f, 0.93f, 0.85f, 1f));

                        if (Time.time < _extraCrackUntil)
                        {
                            HitLine(transform.position, crackDir, 7f, 1.1f, 1.5f, true);
                            CombatVisuals.Crack(transform.position, crackDir, 7f, new Color(1f, 0.93f, 0.85f, 1f));
                        }
                    }
                    break;
                }
            }
        }

        /// <summary>
        /// 第七轮 #4：圣枪形态（E 开启）下的特殊攻击——和冲刺一样：同一套冲刺时长/速度、
        /// 冲刺贴图 + 位移过程，朝鼠标方向冲过去并沿路戳刺命中。
        /// </summary>
        private IEnumerator HolyDash()
        {
            Vector2 dir = AimDir();
            float duration = Controller != null ? Controller.dodgeDuration : 0.28f;
            float speed = Controller != null ? Controller.dodgeSpeed : 10f;

            Vector2 start = transform.position;
            Vector2 end = ClampDashEnd(start, start + dir * (speed * duration), dir);
            float moved = Vector2.Distance(start, end);
            var rb = GetComponent<Rigidbody2D>();

            if (Controller != null) Controller.PlayDashPose(dir, duration);   // 冲刺贴图
            if (View != null) View.PlayThrust(dir, 1.2f, duration);            // 武器前刺

            float t = 0f;
            while (t < duration)
            {
                t += Time.deltaTime;
                Vector2 pos = Vector2.Lerp(start, end, Mathf.Clamp01(t / duration));
                if (rb != null) rb.position = pos; else transform.position = pos;
                yield return null;
            }
            if (rb != null) rb.position = end; else transform.position = end;

            HitLine(start, dir, moved + 1.2f, 1.4f, 0.7f, true);
            CombatVisuals.Wave(start, dir, Mathf.Max(1.5f, moved + 0.8f), new Color(1f, 0.9f, 0.4f, 0.85f));
            yield return new WaitForSeconds(0.12f);
        }

        // ---------------- 技力 / 回血 / 受击 ----------------

        public void UseHeal()
        {
            if (Health == null || Health.IsDead) return;

            if (HealCharges > 0)
            {
                HealCharges--;
                Health.Heal(Mathf.CeilToInt(Health.Max * 0.5f));
                CombatVisuals.Ring(transform.position, new Color(0.5f, 1f, 0.6f, 0.9f));
                return;
            }
            if (HealEnergy >= 10)
            {
                HealEnergy = 0;
                Health.Heal(Mathf.CeilToInt(Health.Max * 0.5f));
                CombatVisuals.Ring(transform.position, new Color(0.5f, 1f, 0.6f, 0.9f));
            }
        }

        /// <summary>受到伤害：按防御向下取整，随后 0.3 秒无敌并红白闪烁（4.1）。</summary>
        public void TakeHit(float rawDamage)
        {
            if (Health == null || Health.IsDead || IsInvulnerable) return;

            int damage = DamageMath.DamageTaken(rawDamage, DefensePercent);
            Health.Take(damage);
            _invulnUntil = Time.time + 0.3f;

            if (Health.IsDead && GameBootstrap.Instance != null)
            {
                GameBootstrap.Instance.OnPlayerDied();
            }

            StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            _flashUntil = Time.time + 0.3f;
            while (Time.time < _flashUntil)
            {
                if (_playerRenderer != null)
                {
                    _playerRenderer.color = Mathf.FloorToInt(Time.time * 20f) % 2 == 0 ? Color.white : Color.red;
                }
                yield return null;
            }
            if (_playerRenderer != null) _playerRenderer.color = Color.white;
        }

        // ---------------- 命中判定 ----------------

        private void HitSector(Vector2 dir, float radius, float arc, float mult, bool heavy)
        {
            HitTargets(t => DamageMath.InSector(transform.position, dir, radius, arc, t.transform.position), mult, heavy);
        }

        private void HitCircle(Vector2 center, float radius, float mult, bool heavy)
        {
            // 第九轮反馈 #4：严格的圆形范围（DamageMath.InCircle 含边界），圆心 = 圣剑落点
            HitTargets(t => DamageMath.InCircle(center, radius, t.transform.position), mult, heavy);
        }

        private void HitLine(Vector2 origin, Vector2 dir, float length, float width, float mult, bool heavy)
        {
            HitTargets(t => DamageMath.InLine(origin, dir, length, width, t.transform.position), mult, heavy);
        }

        private void HitTargets(System.Func<CombatTarget, bool> filter, float mult, bool heavy)
        {
            int damage = DamageMath.RollDamage(PanelAttack, mult * DamageMul);
            var snapshot = new List<CombatTarget>(CombatTarget.All);

            for (int i = 0; i < snapshot.Count; i++)
            {
                var target = snapshot[i];
                if (target == null || target.Health == null || target.Health.IsDead) continue;
                if (!filter(target)) continue;
                HitOne(target, damage, heavy);
            }
        }

        /// <summary>对单个目标结算一次命中（含格挡、吸血、技力、闪白、击退）。</summary>
        private void HitOne(CombatTarget target, int damage, bool heavy)
        {
            // 持盾怪正面格挡：伤害归零，不吸血不回技力
            var blocker = target.GetComponent<IBlocksAttack>();
            if (blocker != null && blocker.BlocksFrom(transform.position))
            {
                CombatVisuals.Ring(target.transform.position, new Color(0.7f, 0.8f, 1f, 0.9f));
                return;
            }

            bool wasDead = target.Health.IsDead;

            // 反馈 #9：受击瞬间闪白。SpriteRenderer 的颜色是乘法，所以给 >1 的白把贴图提亮成白闪；
            // 原来传的是暗红 (1, 0.4, 0.4)，在深色场景里几乎看不出来。
            target.Hurt(damage, new Color(3f, 3f, 3f, 1f));

            // 反馈 #9：击退，方向 = 从玩家指向目标
            Vector2 away = (Vector2)target.transform.position - (Vector2)transform.position;
            target.ApplyKnockback(away, KnockbackDistance);

            int heal = DamageMath.LifestealHeal(damage, LifestealPercent);
            if (heal > 0 && Health != null) Health.Heal(heal);

            if (target.Health.IsDead && !wasDead)
            {
                // 第六轮反馈 #5：击杀回能从 5 削到 2
                Tech = Mathf.Min(MaxTech, Tech + 2);
                HealEnergy = Mathf.Min(10, HealEnergy + 1);
            }
            else
            {
                // 第六轮反馈 #5：重击（含普通命中）回能从 2 削到 1
                Tech = Mathf.Min(MaxTech, Tech + (heavy ? 1 : 1));
            }
        }

        /// <summary>
        /// 击退距离：反馈 #9 给的「6 个像素格」= 6 / 32 = 0.1875 世界单位；
        /// 第十轮反馈 #7：改为原来的 1.6 倍 = 9.6 / 32 = 0.3 世界单位。觉得太轻/太重改这里。
        /// </summary>
        public const float KnockbackDistance = 6f / 32f * 1.6f;

        /// <summary>月牙剑气射程（像素）。反馈 #7 指定 160 像素，第五轮反馈 #1 改成两倍 = 320。</summary>
        public const float CrescentRangePixels = 320f;

        /// <summary>供飞行道具调用：对单个目标按倍率结算一次命中。</summary>
        public void HitTargetDirect(CombatTarget target, float mult, bool heavy = true)
        {
            if (target == null || target.Health == null || target.Health.IsDead) return;
            int damage = DamageMath.RollDamage(PanelAttack, mult * DamageMul);
            HitOne(target, damage, heavy);
        }

        // ---------------- 工具 ----------------

        /// <summary>
        /// 第九轮反馈 #3：取指定部位上那件部件的武器类型。不同招式各问各的位置，不再全部看首部。
        /// 映射规则集中在 WeaponRuntime.TypeAt / NormalAttackType / HeavyAttackType / SkillQType / SkillEType。
        /// </summary>
        private WeaponType PartWeapon(PartSlot slot)
        {
            return Weapon != null ? Weapon.TypeAt(slot) : WeaponType.KnightSword;
        }

        /// <summary>
        /// 判定范围按「武器贴图实际长度」来定（反馈 #5）：
        /// 四段部件各 0.5 单位 = 2.0，加上武器挂点离角色中心 0.55 ≈ 2.55 单位，
        /// 所以普攻半径取 2.6、重击略远取 3.0，和画面上看到的刀身长度对齐。
        /// </summary>
        private const float MeleeReachNormal = 2.6f;
        private const float MeleeReachHeavy = 3.0f;

        /// <summary>普攻模组（只看首部）：骑士剑 120° 三连横斩；长枪两下戳刺 + 第三下 90° 上挑；巨斧 360° 回旋三连。</summary>
        private static NormalProfile GetNormalProfile(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Spear:
                    return new NormalProfile { Hits = 3, Arc = 90f, Radius = MeleeReachNormal, Windup = 0.10f, SwingTime = 0.16f, ThrustTime = 0.15f };
                case WeaponType.Axe:
                    return new NormalProfile { Hits = 3, Arc = 360f, Radius = MeleeReachNormal, Windup = 0.18f, SwingTime = 0.16f, ThrustTime = 0.15f };
                default:
                    return new NormalProfile { Hits = 3, Arc = 120f, Radius = MeleeReachNormal, Windup = 0.12f, SwingTime = 0.16f, ThrustTime = 0.15f };
            }
        }

        /// <summary>点按重击的挥扫扇区（只看中部）：巨斧 360°，骑士剑 / 长枪 180°。</summary>
        private static HeavyProfile GetHeavyProfile(WeaponType type)
        {
            if (type == WeaponType.Axe)
            {
                return new HeavyProfile { Arc = 360f, Radius = MeleeReachHeavy };
            }
            return new HeavyProfile { Arc = 180f, Radius = MeleeReachHeavy };
        }

        private Vector2 AimDir()
        {
            Vector2 delta = MouseWorld() - (Vector2)transform.position;
            return delta.sqrMagnitude > 0.001f ? delta.normalized : Vector2.right;
        }

        private Vector2 MouseWorld()
        {
            if (_useTestAim) return _testAim;
            var cam = Camera.main;
            if (cam == null) return (Vector2)transform.position + Vector2.right;
            return cam.ScreenToWorldPoint(Input.mousePosition);
        }

        /// <summary>测试接口：注入瞄准点。</summary>
        public void SetTestAim(Vector2 worldPoint)
        {
            _useTestAim = true;
            _testAim = worldPoint;
        }

        private CombatTarget NearestTarget(float maxDistance)
        {
            CombatTarget best = null;
            float bestDist = maxDistance;
            for (int i = 0; i < CombatTarget.All.Count; i++)
            {
                var t = CombatTarget.All[i];
                if (t == null || t.Health == null || t.Health.IsDead) continue;
                float d = Vector2.Distance(transform.position, t.transform.position);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = t;
                }
            }
            return best;
        }

        // ---------------- 测试接口 ----------------

        public void TestNormalAttack()
        {
            if (!_busy) StartCoroutine(NormalAttackStep());
        }

        public void TestHeavyTap()
        {
            if (!_busy) StartCoroutine(HeavyTapRoutine());
        }
        public void TestSkillQ() => CastQ();
        public void TestSkillE() => CastE();

        /// <summary>测试接口：直接放一次蓄力重击（ratio=1 为蓄满），给 -autotest 截月牙剑气。</summary>
        public void TestChargedHeavy(float ratio) => ChargedHeavy(Mathf.Clamp01(ratio));
    }
}
