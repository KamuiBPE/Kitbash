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
    public partial class PlayerCombat : MonoBehaviour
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
        /// <summary>最近一次蓄力重击（长枪）按蓄力比例决定的连戳次数；其他中部武器为0。自动化验收用。</summary>
        public int LastChargedHeavyThrustCount { get; private set; }
        public bool HolyStance => Time.time < _holyStanceUntil;
        public float HolyStanceRemaining => HolyStance ? _holyStanceUntil - Time.time : 0f;
        /// <summary>受击无敌：受击后的 0.3s、圣枪形态全程，以及 Shift 冲刺赋予的无敌帧（第十轮反馈 #5：0.5s）。</summary>
        public bool IsInvulnerable => Time.time < _invulnUntil || HolyStance
            || (Controller != null && Controller.IsInvulnerable) || IsKatanaInvulnerable;

        public int PanelAttack => 5 + (Weapon != null ? Weapon.BonusAttack : 0);
        public int DefensePercent => Weapon != null ? Weapon.BonusDefensePercent : 0;
        public int LifestealPercent => Weapon != null ? Weapon.BonusLifestealPercent : 0;
        public int AspdPercent => 100 + (Weapon != null ? Weapon.BonusAttackSpeedPercent : 0)
            + (Time.time < _aspdBuffUntil ? SpearQAttackSpeedBonus : 0);

        // ---------------- Q 技能（后部）统一数值 ----------------
        public const int QSkillCost = 10;
        public const float QBuffDuration = 10f;
        /// <summary>骑士剑 Q：当前攻击力 ×1.3（乘算），持续 10 秒；同时使 E 的技力消耗 10→5。</summary>
        public const float KnightQDamageMultiplier = 1.3f;
        public const int KnightQESkillCost = 5;
        /// <summary>长枪 Q：攻速 +60%，持续 10 秒。</summary>
        public const int SpearQAttackSpeedBonus = 60;
        /// <summary>巨斧 Q：释放 E 时额外/倍增的裂痕每道 150% 倍率。</summary>
        public const float AxeQCrackMultiplier = 1.5f;

        public bool KnightQActive => Time.time < _damageBuffUntil;
        public bool SpearQActive => Time.time < _aspdBuffUntil;
        public bool AxeQActive => Time.time < _axeQBuffUntil;
        public float KnightQRemaining => Mathf.Max(0f, _damageBuffUntil - Time.time);
        public float SpearQRemaining => Mathf.Max(0f, _aspdBuffUntil - Time.time);
        public float AxeQRemaining => Mathf.Max(0f, _axeQBuffUntil - Time.time);
        public float CurrentDamageMultiplier => DamageMul;

        // 不可被普通/重击互相取消的专属状态（太刀格挡、一闪、E四连斩）仍由 _busy 独占。
        private bool _busy;
        // 普攻/重击各自的动作与后摇：动作可以被另一类取消，后摇用独立截止时间计算，彼此不读写对方的计时器。
        private bool _normalActive;
        private bool _heavyActive;
        private float _normalReadyAt;
        private float _heavyReadyAt;
        private Coroutine _normalRoutine;
        private Coroutine _heavyRoutine;
        private float _chargeStart;
        /// <summary>本次按住右键时的攻速倍率快照（蓄力过程中攻速 buff 到期也不改变本次蓄力节奏）。</summary>
        private float _chargeAspdMul = 1f;
        private float _invulnUntil;
        private float _flashUntil;
        private float _damageBuffUntil;
        private float _aspdBuffUntil;
        private float _axeQBuffUntil;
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

        // 蓄力起止（第四轮）：100% 攻速时按下0.3s后开始算蓄，再用1.2s蓄满，总计1.5s；仍按攻速倍率同比缩短。
        public const float ChargeStartTime = 0.3f;
        public const float ChargeFullSpan = 1.2f;

        // 自动化测试用的瞄准注入（不依赖真实鼠标）
        private bool _useTestAim;
        private Vector2 _testAim;

        /// <summary>当前攻速倍率：由面板攻速换算，并夹在 [20%, 200%] 之间。只用于缩短普攻后摇和重击蓄力。</summary>
        private float SpeedMul => Mathf.Clamp(AspdPercent / 100f, 0.2f, MaxAttackSpeedMul);
        private float DamageMul => Time.time < _damageBuffUntil ? KnightQDamageMultiplier : 1f;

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

        /// <summary>任一专属动作/普攻或重击动作/后摇/蓄力中。只作总体进度查询；输入放行看各自的独立计时器。</summary>
        public bool IsBusy => _busy || _normalActive || _heavyActive || Time.time < _normalReadyAt || Time.time < _heavyReadyAt || IsCharging;
        public bool IsNormalAttacking => _normalActive;
        public bool IsHeavyAttacking => _heavyActive;
        public bool IsNormalRecovering => !_normalActive && Time.time < _normalReadyAt;
        public bool IsHeavyRecovering => !_heavyActive && Time.time < _heavyReadyAt;
        /// <summary>普攻冷却（动作+后摇）剩余秒数；与重击的计时完全独立。</summary>
        public float NormalRecoveryRemaining => Mathf.Max(0f, _normalReadyAt - Time.time);
        public float HeavyRecoveryRemaining => Mathf.Max(0f, _heavyReadyAt - Time.time);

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
            // 换武器时清掉上一把太刀留下的格挡/招架/一闪预输入，避免旧状态锁住新手感。
            CancelKatanaTransientState();
            IsCharging = false;
            ChargeRatio = 0f;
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
            TickKatanaGuard();
            TickBufferedNormal();

            // 普攻：点一次出一段；连招窗口过期就回到第一段（反馈 #2）
            if (!_normalActive && !_busy && Time.time >= _normalReadyAt && _comboStep > 0 && Time.time > _comboExpire) _comboStep = 0;

            // 第九轮反馈 #2：左键只在「真正能出手」时开一段普攻；出招中再点不会加速，
            // 只会把这一次点击意图缓存下来（后摇快结束时），等后摇走完才接下一段。
            // 太刀：左键先查是否满足一闪条件，满足则优先一闪；否则才走普攻。
            if (Input.GetMouseButtonDown(0)) HandleLeftClick();

            // 右键：短按点按重击 / 长按蓄力（反馈 #6 / #7）
            // 第十轮反馈 #4：100% 攻速时 0.5s 起蓄、1.5s 蓄满；攻速越高，起蓄门槛和蓄满所需时间按同一倍率缩短
            if (PartWeapon(PartSlot.Mid) == WeaponType.Katana)
            {
                // 太刀中部不再走其他武器的点按/蓄力重击，而是一套独立的格挡、招架、完美格挡。
                if (Input.GetMouseButtonDown(1)) TryBeginKatanaGuard();
                if (Input.GetMouseButtonUp(1)) HandleKatanaGuardReleased();
            }
            else
            {
                // 重击只看自己的后摇是否走完；普攻正在前摇/挥砍/后摇都可以被这次重击起手取消。
                if (Input.GetMouseButtonDown(1)) TryBeginHeavyCharge();
                if (IsCharging)
                {
                    float held = Time.time - _chargeStart;
                    float chargeStart = ChargeStartTime / _chargeAspdMul;
                    float chargeSpan = ChargeFullSpan / _chargeAspdMul;
                    ChargeRatio = Mathf.Clamp01((held - chargeStart) / chargeSpan);

                    if (Input.GetMouseButtonUp(1)) TryReleaseHeavyCharge();
                }
            }

            if (Input.GetKeyDown(KeyCode.Q)) CastQ();
            if (Input.GetKeyDown(KeyCode.E)) CastE();
            if (Input.GetKeyDown(KeyCode.R)) UseHeal();
            if (Input.GetKeyDown(KeyCode.F3)) TakeHit(6f); // 调试受击
        }

        // ---------------- 普攻 / 重击：独立动作与独立后摇 ----------------

        /// <summary>重击起手只检查自己的动作/后摇与专属锁；不查询普攻的 _normalActive/_normalReadyAt。</summary>
        private bool CanBeginHeavy()
        {
            if (_busy || _heavyActive || Time.time < _heavyReadyAt) return false;
            return true;
        }

        /// <summary>右键按下：只在重击自身可用时进入蓄力，并立即取消普攻动作（普攻自己的后摇倒计时不改）。</summary>
        private bool TryBeginHeavyCharge()
        {
            if (!CanBeginHeavy()) return false;
            CancelNormalActive();
            _bufferedAttackAt = -999f;
            IsCharging = true;
            _chargeStart = Time.time;
            _chargeAspdMul = Mathf.Max(0.2f, SpeedMul);
            ChargeRatio = 0f;
            return true;
        }

        /// <summary>右键松开：未到起蓄门槛放出点按重击，否则按当前蓄力比例放出蓄力重击。</summary>
        private bool TryReleaseHeavyCharge()
        {
            if (!IsCharging) return false;
            float held = Time.time - _chargeStart;
            float chargeStart = ChargeStartTime / _chargeAspdMul;
            float chargeSpan = ChargeFullSpan / _chargeAspdMul;
            IsCharging = false;
            if (held < chargeStart) return TryStartHeavyTap();
            float before = Time.time;
            ChargedHeavy(Mathf.Clamp01((held - chargeStart) / chargeSpan));
            return _heavyActive && _heavyReadyAt > before;
        }

        /// <summary>
        /// 后摇计时器统一在 Update 推进：普攻独立计时走完后，如果之前缓存过一次左键且仍在窗口内，自动接下一段。
        /// 重击在动作中/蓄力中/专属技能中不会抢着自动普攻（必须玩家此时主动点击才能取消重击）。
        /// </summary>
        private void TickBufferedNormal()
        {
            if (_normalActive || _busy || _heavyActive || IsCharging) return;
            if (Time.time < _normalReadyAt) return;
            if (_bufferedAttackAt < -900f) return;
            float bufferedAt = _bufferedAttackAt;
            _bufferedAttackAt = -999f;
            if (Time.time - bufferedAt <= AttackBufferWindow) StartNormalAttack();
        }

        /// <summary>取消普攻当前的动作协程；普攻自己已排定的后摇截止时间不归零、不被重击的后摇改写。</summary>
        private void CancelNormalActive()
        {
            if (!_normalActive && _normalRoutine == null) return;
            if (_normalRoutine != null) StopCoroutine(_normalRoutine);
            _normalRoutine = null;
            _normalActive = false;
            _bufferedAttackAt = -999f;
            if (View != null) View.CancelMotion();
        }

        /// <summary>取消重击当前的动作协程；重击自己的后摇截止时间保持原样。</summary>
        private void CancelHeavyActive()
        {
            if (!_heavyActive && _heavyRoutine == null) return;
            if (_heavyRoutine != null) StopCoroutine(_heavyRoutine);
            _heavyRoutine = null;
            _heavyActive = false;
            if (View != null) View.CancelMotion();
        }

        /// <summary>蓄力重击的完整动作时长（不含收招后的 HeavyRecovery）。</summary>
        private float ChargedHeavyActiveDuration(WeaponType midType, float chargeRatio)
        {
            switch (midType)
            {
                case WeaponType.KnightSword: return 0.2f;   // 月牙剑气挥扫
                case WeaponType.Spear:
                    return SpearRules.ThrustCountForCharge(chargeRatio) * SpearRules.HeavyThrustBeat;   // 原地1~4连戳
                default: return 0.25f;                     // 巨斧砸地
            }
        }

        private bool TryStartHeavyTap()
        {
            if (!CanBeginHeavy()) return false;
            if (IsCharging) { IsCharging = false; ChargeRatio = 0f; }
            CancelNormalActive();
            _bufferedAttackAt = -999f;
            _heavyActive = true;
            // 从重击起手即独立计时：普通点按挥完0.3s、长枪点戳0.18s，接0.3s重击后摇；提前被普攻取消也不归还这段时间。
            float tapAction = PartWeapon(PartSlot.Mid) == WeaponType.Spear ? SpearRules.HeavyThrustBeat : HeavySwingTime;
            _heavyReadyAt = Time.time + HeavyRecovery + tapAction;
            _heavyRoutine = StartCoroutine(HeavyTapRoutine());
            return true;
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
            _normalActive = true;
            _bufferedAttackAt = -999f;
            yield return null;

            if (HolyStance)
            {
                _normalReadyAt = Time.time + (Controller != null ? Controller.dodgeDuration : 0.28f) + 0.12f;
                yield return HolyDash();
                _normalActive = false;
                _normalRoutine = null;
                yield break;
            }

            // 攻速快照：只用来缩短这一段的后摇；前摇、挥扫、戳刺的动画时长固定，保证特效时机永远对准动作中点
            float recovery = NormalRecovery / SpeedMul;
            WeaponType attackType = PartWeapon(PartSlot.Head);
            NormalProfile p = GetNormalProfile(attackType);
            int hits = Mathf.Max(1, p.Hits);
            int step = Mathf.Clamp(_comboStep, 0, hits - 1);
            bool spear = attackType == WeaponType.Spear;
            bool spearSweep = spear && hits >= 3 && step == hits - 1;
            // 普攻自己的后摇从起手就排好：前摇 + 挥扫/戳刺 + 0.3÷攻速。它只限制下一次普攻，不阻挡重击。
            _normalReadyAt = Time.time + p.Windup + (spear && !spearSweep ? p.ThrustTime : p.SwingTime) + recovery;

            // 1) 前摇：武器还没挥出去，不出特效也不结算伤害
            yield return new WaitForSeconds(p.Windup);

            Vector2 dir = AimDir();
            // 第七轮 #1：长枪三段 = 戳刺 / 戳刺 / 上挑横扫，只有第三段是扇形
            if (spear && !spearSweep)
            {
                // 2a) 戳刺（长枪前两段）：武器从收回到伸到最前再收回，峰值在动作正中。
                //     伤害在枪尖伸到最前时结算；按第七轮 #1 不画扇形特效，前刺的枪身本身就是表现。
                float thrust = p.ThrustTime;
                float thrustHalf = thrust * 0.5f;
                Sfx.PlayWeaponSwing();
                if (View != null) View.PlayThrust(dir, 0.9f, thrust);
                yield return new WaitForSeconds(thrustHalf);
                // 第十七轮：长枪戳刺改为与可见“枪身+枪尖+V气浪”包围盒一致的矩形判定（不再用扇形）。
                HitSpearThrust(dir, 0.7f, false);
                EchoSecondaryNormalHit(dir, step);
                // 枪尖伸到最前的一瞬，在枪尖前方16px划出朝瞄准方向的V形气浪（之后随枪尖收回一起移动）。
                SpawnSpearThrustWave(dir);
                yield return new WaitForSeconds(thrust - thrustHalf);
            }
            else
            {
                // 2b) 横扫（骑士剑普攻 / 巨斧普攻 / 长枪第三段）：
                //     起手只让武器转起来；挥到一半（武器正指向瞄准方向）才生成扇形并结算伤害。
                float swing = p.SwingTime;
                float swingHalf = swing * 0.5f;
                float dirSign = step % 2 == 0 ? 1f : -1f;
                Sfx.PlayWeaponSwing();
                if (View != null) View.PlaySwing(p.Arc * dirSign, swing);
                yield return new WaitForSeconds(swingHalf);
                HitSector(dir, p.Radius, p.Arc, 0.7f, false);
                EchoSecondaryNormalHit(dir, step);
                CombatVisuals.Slash(transform.position, dir, p.Arc, p.Radius,
                    new Color(1f, 1f, 1f, 0.75f), Mathf.Max(0.1f, swing));
                // 武器把剩下的半程挥完
                yield return new WaitForSeconds(swing - swingHalf);
            }

            // 3) 动作收完；后摇由独立计时器接管，不再用协程等待阻塞重击。
            // 普攻段数照旧推进，连招窗口从真正可再次普攻的 _normalReadyAt 起算 0.5s。
            _comboStep = (step + 1) % hits;
            _comboExpire = Mathf.Max(Time.time, _normalReadyAt) + ComboWindow;
            _normalActive = false;
            _normalRoutine = null;
        }

        /// <summary>
        /// 右键点按重击（反馈 #6）：挥扫动作共 0.3s，挥到一半（0.15s）时结算伤害并出金色扇形，
        /// 挥完再 0.3s 后摇才能再次出手（总时长与原来一致，只是特效/命中挪到了武器真正扫过的那一瞬）。
        /// 重击模组只看【中】部（第九轮反馈 #3）。
        /// </summary>
        private IEnumerator HeavyTapRoutine()
        {
            yield return null;

            WeaponType heavyType = PartWeapon(PartSlot.Mid);
            if (heavyType == WeaponType.Spear)
            {
                // 第四轮：长枪点按重击也统一为新模组——原地一记直线点戳、一枪一份V气浪（60%），不再横扫金扇。
                Vector2 pokeDir = AimDir();
                yield return SpearThrustSequence(pokeDir, 1, true);
                _heavyActive = false;
                _heavyRoutine = null;
                yield break;
            }
            HeavyProfile p = GetHeavyProfile(heavyType);
            Vector2 dir = AimDir();
            float half = HeavySwingTime * 0.5f;
            Sfx.PlayWeaponSwing(true);
            if (View != null) View.PlaySwing(p.Arc, HeavySwingTime);

            // 前半个挥扫：只转武器，不出特效
            yield return new WaitForSeconds(half);

            // 挥到一半：命中 + 金色扇形
            HitSector(dir, p.Radius, p.Arc, 1.5f, true);
            EchoSecondaryTapHeavy(dir);
            CombatVisuals.Slash(transform.position, dir, p.Arc, p.Radius,
                new Color(1f, 0.9f, 0.5f, 0.9f), HeavySwingTime);

            // 把剩下的半程挥完；重击后摇由开始时就排好的独立计时器约束（只限制下一次重击，不挡住普攻）。
            yield return new WaitForSeconds(half);
            _heavyActive = false;
            _heavyRoutine = null;
        }

        /// <summary>蓄力重击的模组只看【中】部（第九轮反馈 #3）：剑=月牙剑气、枪=连续突刺、斧=砸地裂痕。</summary>
        private void ChargedHeavy(float ratio)
        {
            if (!CanBeginHeavy()) return;
            if (IsCharging) { IsCharging = false; ChargeRatio = 0f; }
            CancelNormalActive();
            _bufferedAttackAt = -999f;
            float clamped = Mathf.Clamp01(ratio);
            LastChargedHeavyThrustCount = PartWeapon(PartSlot.Mid) == WeaponType.Spear
                ? SpearRules.ThrustCountForCharge(clamped) : 0;
            float active = ChargedHeavyActiveDuration(PartWeapon(PartSlot.Mid), clamped);
            _heavyActive = true;
            _heavyReadyAt = Time.time + active + HeavyRecovery;
            _heavyRoutine = StartCoroutine(ChargedHeavyRoutine(clamped));
            // 左部动作照旧；若为神器，右部蓄力技能组作为额外伤害/效果同时追加。
            EchoSecondaryChargedHeavy(AimDir(), clamped);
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
                    Sfx.PlayWeaponSwing(true);
                    if (View != null) View.PlaySwing(120f, swing);
                    yield return new WaitForSeconds(swing * 0.5f);
                    CrescentWave.Spawn(transform.position, dir,
                        CrescentRangePixels / PixelArt.PPU, mult, this);
                    yield return new WaitForSeconds(swing * 0.5f);
                    break;
                }

                case WeaponType.Spear:
                    yield return SpearThrustSequence(dir, SpearRules.ThrustCountForCharge(ratio));
                    break;

                default:
                    yield return AxeSlamRoutine(dir, ratio);
                    break;
            }
            _heavyActive = false;
            _heavyRoutine = null;
        }

        /// <summary>
        /// 在武器此刻前伸到的枪尖前方16px生成V形气浪；传入枪尖实时查询，气浪存活期间每帧跟随枪尖，
        /// 枪身收回时不会被落下（内部方法保证16px空隙与朝鼠标方向）。
        /// </summary>
        private void SpawnSpearThrustWave(Vector2 dir)
        {
            Vector2 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            var view = View;
            Vector2 tip = view != null
                ? (Vector2)view.BladeTipWorldAlong(d)
                : (Vector2)transform.position + d * 1.65625f;
            System.Func<Vector2> tipProvider = view != null ? (System.Func<Vector2>)(() => view.BladeTipWorldAlong(d)) : null;
            CombatVisuals.SpearAirWave(tip, d, SpearRules.AirWaveDuration, tipProvider);
        }

        /// <summary>
        /// 第四轮长枪蓄力重击：像太刀E一样的原地直线连戳（1~4次），只做武器贴图前后短位移，角色本体/刚体完全不动。
        /// 每拍0.18s：前半程推出，正中枪尖命中一条直线并生成一次V气浪，后半程收回；方向锁定为释放时的鼠标方向。
        /// </summary>
        private IEnumerator SpearThrustSequence(Vector2 dir, int count, bool echoSecondaryTap = false)
        {
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            count = Mathf.Clamp(count, 1, SpearRules.HeavyMaxThrusts);
            float half = SpearRules.HeavyThrustBeat * 0.5f;
            for (int i = 0; i < count; i++)
            {
                if (View != null) View.PlayThrust(dir, SpearRules.HeavyWeaponLunge, SpearRules.HeavyThrustBeat);
                Sfx.PlayWeaponSwing(true);
                Sfx.PlaySpearThrust();   // 每一枪的破空气浪声；与太刀E一样逐拍出现
                yield return new WaitForSeconds(half);

                // 枪到最前：矩形判定只朝指针方向，完全按可见“枪身+枪尖+V气浪”的包围盒；每枪沿用70%。
                HitSpearThrust(dir, SpearRules.HeavyPerThrustMultiplier, true);
                SpawnSpearThrustWave(dir);
                if (echoSecondaryTap && i == 0) EchoSecondaryTapHeavy(dir);
                Debug.Log(string.Format("[Spear] thrust#{0}/{1} t={2:F3}s dir=({3:F2},{4:F2}) playerMoved=0",
                    i + 1, count, Time.time, dir.x, dir.y));
                yield return new WaitForSeconds(half);
            }
        }

        /// <summary>冲刺/戳刺位移的防穿墙夹取：沿 dir 圆投射，撞到墙或带碰撞体的目标就停在前面。</summary>
        private Vector2 ClampDashEnd(Vector2 start, Vector2 end, Vector2 dir, bool ignoreCombatTargets = false)
        {
            float dist = Vector2.Distance(start, end);
            if (dist <= 0.01f) return end;
            var hits = Physics2D.CircleCastAll(start, 0.24f, dir, dist);
            float nearest = dist;
            for (int h = 0; h < hits.Length; h++)
            {
                if (hits[h].collider == null || hits[h].collider.gameObject == gameObject) continue;
                if (hits[h].collider.isTrigger) continue;
                // 一闪必须位移完整的一次闪避距离：木桩等可受击目标不挡路，只由墙壁截停。
                if (ignoreCombatTargets && hits[h].collider.GetComponentInParent<CombatTarget>() != null) continue;
                if (hits[h].distance < nearest) nearest = hits[h].distance;
            }
            if (nearest < dist) end = start + dir * Mathf.Max(0f, nearest - 0.05f);
            return end;
        }

        /// <summary>巨斧蓄力砸地：挥扫 0.25s，挥到一半（0.125s）斧头落地时才结算命中并生成裂痕。</summary>
        private IEnumerator AxeSlamRoutine(Vector2 dir, float chargeRatio)
        {
            const float swing = 0.25f;
            Sfx.PlayWeaponSwing(true);
            if (View != null) View.PlaySwing(180f, swing);
            yield return new WaitForSeconds(swing * 0.5f);

            // 第六轮：蓄力斧本体从100%平滑升到200%；砸地必带一条固定150%裂痕，两段分别结算。
            float axeMult = Mathf.Lerp(1.0f, 2.0f, Mathf.Clamp01(chargeRatio));
            HitLine(transform.position, dir, 7f, 1.8f, axeMult, true);
            HitLine(transform.position, dir, 7f, 1.2f, AxeQCrackMultiplier, true);
            CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.95f, 0.88f, 1f));
            yield return new WaitForSeconds(swing * 0.5f);   // 剩下半程挥扫；整段动作共0.25s
        }

        private void CastQ()
        {
            // 第七轮 #3：初始房内练招不消耗技力
            if (!FreeSkills)
            {
                if (Tech < QSkillCost) return;
                Tech -= QSkillCost;
            }
            // 四把武器的 Q 共用同一个 buff 生效音效（资源：Resources/Audio/buff_q）。
            Sfx.PlayBuff();
            WeaponType rearType = PartWeapon(PartSlot.Rear);
            ApplyQEffect(rearType);
            // 神器：左部为主动作，右部Q技能组也同时生效；只消耗一次10技力。
            if (HasSecondarySkill(PartSlot.Rear, out var secondaryQ)) ApplyQEffect(secondaryQ);
        }

        private void ApplyQEffect(WeaponType type)
        {
            const float duration = QBuffDuration;
            switch (type)
            {
                case WeaponType.KnightSword:
                    // 新效果：攻击伤害 ×1.3（乘算），持续10秒；CastE 同时把 E 的消耗按 KnightQActive 降为5。
                    _damageBuffUntil = Time.time + duration;
                    CombatVisuals.Ring(transform.position, WeaponTheme.QRingColor(WeaponType.KnightSword), CombatVisuals.QBuffRingScale);
                    break;
                case WeaponType.Spear:
                    _aspdBuffUntil = Time.time + duration;
                    CombatVisuals.Ring(transform.position, WeaponTheme.QRingColor(WeaponType.Spear), CombatVisuals.QBuffRingScale);
                    break;
                case WeaponType.Katana:
                    // Q 居合势：只给「一闪」（以及 Q 持续期间被视为一闪的 E 四连斩）乘算增伤 50%。
                    _iaiBuffUntil = Time.time + KatanaRules.IaiBuffDuration;
                    CombatVisuals.Ring(transform.position, WeaponTheme.QRingColor(WeaponType.Katana), CombatVisuals.QBuffRingScale);
                    Debug.Log(string.Format("[Katana] Q iaiBuff={0:F1}s cost={1} tech={2}",
                        KatanaRules.IaiBuffDuration, FreeSkills ? 0 : KatanaRules.QSkillCost, Tech));
                    break;
                default:
                    // 巨斧 Q：持续10秒的裂痕强化，只在 CastE 里生效（不再影响蓄力重击）。
                    _axeQBuffUntil = Time.time + duration;
                    CombatVisuals.Ring(transform.position, WeaponTheme.QRingColor(WeaponType.Axe), CombatVisuals.QBuffRingScale);
                    break;
            }
        }

        private void CastE()
        {
            // 骑士形态（由【后】部为骑士剑的 Q 开启）生效期间，E 的技力消耗降为 5；E 的具体模组由【末】部决定
            int cost = KnightQActive ? KnightQESkillCost : 10;
            if (FreeSkills) cost = 0;   // 第七轮 #3：初始房内不消耗技力
            if (Tech < cost) return;

            // 第九轮反馈 #3：E 技能模组只看【末】部；神器以左部为主动作，右部只追加其E技能组。
            WeaponType primaryTip = PartWeapon(PartSlot.Tip);
            switch (primaryTip)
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
                        Sfx.PlayHolySwordLand();   // 圣剑真正落地的那一帧
                        self.HitCircle(target, CombatVisuals.HolySwordDamageRadius, 3.0f, true);
                    });
                    ReleaseAxeQExtraCrack(target - (Vector2)transform.position);
                    break;
                }
                case WeaponType.Spear:
                {
                    Tech -= cost;
                    Sfx.PlayBuff();   // 长枪 E 开启与长枪 Q 共用同一个 buff 生效声
                    // 额外攻速 = 超过100%的部分；每15%额外攻速使圣枪形态+1秒。
                    int extraAspd = Mathf.Max(0, AspdPercent - 100);
                    float duration = 5f + Mathf.Floor(extraAspd / 15f);
                    _holyStanceUntil = Time.time + duration;
                    _invulnUntil = Mathf.Max(_invulnUntil, _holyStanceUntil);
                    CombatVisuals.Ring(transform.position, new Color(1f, 0.9f, 0.4f, 1f));
                    ReleaseAxeQExtraCrack(AimDir());
                    break;
                }
                case WeaponType.Katana:
                {
                    // 四连斩：不瞬发四道特效，也不推着角色走；由协程让刀身四次前伸/回位，
                    // 每一刀伸到最前才命中并生成该刀的月牙。
                    if (_katanaSkillEActive || _katanaGuardStance || _busy || _normalActive || _heavyActive
                        || IsCharging || Time.time < _normalReadyAt || Time.time < _heavyReadyAt) return;
                    Vector2 katanaDir = AimDir();
                    Tech -= cost;
                    StartCoroutine(KatanaESkillRoutine(katanaDir));
                    ReleaseAxeQExtraCrack(katanaDir);
                    break;
                }
                case WeaponType.Axe:
                {
                    Tech -= cost;
                    PerformAxeECracks(AimDir());
                    break;
                }
            }
            if (HasSecondarySkill(PartSlot.Tip, out var secondaryE)) EchoSecondaryE(secondaryE);
        }

        /// <summary>巨斧E本体（也是神器右部的追加组）：正前与左右各一道150%，Q生效时再整组一轮。</summary>
        private void PerformAxeECracks(Vector2 dir)
        {
            Sfx.PlayAxeCrack();
            int passes = AxeQActive ? 2 : 1;
            for (int pass = 0; pass < passes; pass++)
            {
                for (int i = -1; i <= 1; i++)
                {
                    Vector2 crackDir = Quaternion.Euler(0f, 0f, i * 15f) * dir;
                    HitLine(transform.position, crackDir, 7f, 1.1f, AxeQCrackMultiplier, true);
                    CombatVisuals.Crack(transform.position, crackDir, 7f, new Color(1f, 0.93f, 0.85f, 1f));
                }
            }
        }

        private float CurrentHolyStanceDuration(float aspd)
        {
            int extra = Mathf.Max(0, Mathf.RoundToInt(aspd) - 100);
            return 5f + Mathf.Floor(extra / 15f);
        }

        /// <summary>
        /// 神器末部追加技能（不再收费）：左部动作/特效保留，右部独特效果再执行一次。
        /// 明确示例：左太刀右巨斧E → 太刀四连斩照旧 + 追加巨斧三道裂痕。
        /// </summary>
        private void EchoSecondaryE(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.Axe:
                    PerformAxeECracks(AimDir());
                    break;
                case WeaponType.KnightSword:
                {
                    Vector2 target = MouseWorld();
                    var self = this;
                    CombatVisuals.HolySword(target, Color.white, () =>
                    {
                        if (self == null) return;
                        Sfx.PlayHolySwordLand();
                        self.HitCircle(target, CombatVisuals.HolySwordDamageRadius, 3.0f, true);
                    });
                    break;
                }
                case WeaponType.Spear:
                {
                    float dur = CurrentHolyStanceDuration(AspdPercent);
                    _holyStanceUntil = Time.time + dur;
                    _invulnUntil = Mathf.Max(_invulnUntil, _holyStanceUntil);
                    CombatVisuals.Ring(transform.position, new Color(1f, 0.9f, 0.4f, 1f));
                    break;
                }
                case WeaponType.Katana:
                    if (!_busy && !_katanaSkillEActive) StartCoroutine(KatanaESkillRoutine(AimDir()));
                    break;
            }
        }

        /// <summary>
        /// 后部巨斧 Q 的跨部位效果：若末部不是巨斧，释放 E 时仍沿鼠标方向追加一道 150% 裂痕。
        /// 末部是巨斧时由 CastE 的巨斧分支直接把裂痕数量翻倍（3→6 道），不再重复调用这里。
        /// </summary>
        private void ReleaseAxeQExtraCrack(Vector2 direction)
        {
            if (!AxeQActive) return;
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : AimDir();
            Sfx.PlayAxeCrack();
            HitLine(transform.position, dir, 7f, 1.1f, AxeQCrackMultiplier, true);
            CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.93f, 0.85f, 1f));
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
            Sfx.PlaySpearThrust();   // 圣枪冲刺突刺的“咻”声

            float t = 0f;
            bool airWaveSpawned = false;
            while (t < duration)
            {
                t += Time.deltaTime;
                Vector2 pos = Vector2.Lerp(start, end, Mathf.Clamp01(t / duration));
                if (rb != null) rb.position = pos; else transform.position = pos;
                yield return null;
                if (!airWaveSpawned && t >= duration * 0.5f)
                {
                    // 圣枪冲刺的武器前伸顶点：用新的枪尖V气浪替换旧的黄色细长条。
                    airWaveSpawned = true;
                    SpawnSpearThrustWave(dir);
                }
            }
            if (rb != null) rb.position = end; else transform.position = end;
            if (!airWaveSpawned) SpawnSpearThrustWave(dir);

                // 第十七轮：圣枪冲刺扫过的整条“枪身+枪尖+V气浪”轨迹用同一个矩形判定包住。
                HitSpearHolyDash(start, dir, moved, 1.2f, SpearRules.HolyDashMultiplier);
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

        /// <summary>
        /// 受到伤害：按防御向下取整；红0.2s→白0.1s→红0.2s滤镜、0.5s无敌，并沿攻击来源反方向击退10px+向上击飞5px/0.2s。
        /// hitSource 为攻击者/爆炸来源的世界坐标；没有来源的调试伤害只结算滤镜与无敌，不产生方向击退。
        /// </summary>
        public void TakeHit(float rawDamage, Vector2? hitSource = null)
        {
            if (Health == null || Health.IsDead) return;
            // 太刀格挡/招架必须先于无敌判定：完美窗口本身就带无敌帧，也要先识别为完美格挡；窗口外仍举刀则普通格挡。
            if (TryKatanaGuardIncoming()) return;
            if (IsInvulnerable) return;

            int damage = DamageMath.DamageTaken(rawDamage, DefensePercent);
            Health.Take(damage);
            _invulnUntil = Time.time + HitFeedbackRules.PlayerInvulnerabilityDuration;
            if (hitSource.HasValue && Controller != null)
            {
                Vector2 away = (Vector2)transform.position - hitSource.Value;
                Controller.BeginHitKnockback(away, HitFeedbackRules.KnockbackDistanceWorld,
                    HitFeedbackRules.KnockbackDuration, HitFeedbackRules.KnockbackPeakWorld);
            }

            if (Health.IsDead && GameBootstrap.Instance != null)
            {
                GameBootstrap.Instance.OnPlayerDied();
            }

            StartCoroutine(Flash());
        }

        private IEnumerator Flash()
        {
            float elapsed = 0f;
            _flashUntil = Time.time + HitFeedbackRules.TotalDuration;
            if (_playerRenderer != null) _playerRenderer.color = HitFeedbackRules.FilterAt(0f);
            while (elapsed < HitFeedbackRules.TotalDuration)
            {
                yield return null;
                elapsed += Time.deltaTime;
                // 到总时长的那帧直接恢复原色，不把最后一段红多留一帧。
                if (_playerRenderer != null) _playerRenderer.color = HitFeedbackRules.FilterAt(elapsed);
            }
            if (_playerRenderer != null) _playerRenderer.color = Color.white;
        }

        public bool IsHitFlashActive => _playerRenderer != null && Time.time < _flashUntil;
        public Color CurrentHitFilter => _playerRenderer != null ? _playerRenderer.color : Color.white;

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

        /// <summary>
        /// 第十七轮：长枪主招戳刺的矩形命中判定，完全按当前可见特效包围盒：
        /// 取命中瞬间的枪尖世界坐标（含此刻前刺位移，与生成/跟随 V 气浪的枪尖同一套计算），
        /// 由 SpearRules.ThrustHitRect 给出“枪柄尾端 → V 气浪最前端”的矩形（长 109px、宽 26px）。
        /// </summary>
        private void HitSpearThrust(Vector2 dir, float mult, bool heavy)
        {
            Vector2 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            Vector2 tip = View != null
                ? (Vector2)View.BladeTipWorldAlong(d)
                : (Vector2)transform.position + new Vector2(10f / 32f, -3f / 32f) + d * WeaponView.BladeLength;
            SpearRules.ThrustHitRect(tip, d, out Vector2 origin, out Vector2 rectDir, out float length, out float width);
            HitLine(origin, rectDir, length, width, mult, heavy);
        }

        /// <summary>
        /// 圣枪形态冲刺戳刺：枪身与 V 气浪在整个冲刺过程中扫过一条矩形轨迹。
        /// 起点 = 冲刺起点处的枪柄最尾端（武器静止挂点 - 8px），终点要包住两种最远情况：
        /// ① 冲刺结束时“枪尖+48px 气浪最前端”；② 冲刺中点气浪刚生成时（玩家走到一半、武器前伸到最满）的气浪最前端。
        /// 宽度与普通戳刺同一矩形宽度（26px）。
        /// </summary>
        private void HitSpearHolyDash(Vector2 start, Vector2 dir, float moved, float lungeWorld, float mult)
        {
            Vector2 d = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector2.right;
            Vector2 baseOffset = View != null
                ? (Vector2)View.RestPivotWorld - (Vector2)transform.position
                : new Vector2(10f / 32f, -3f / 32f);
            Vector2 origin = start + baseOffset - d * (SpearRules.WeaponTailPixels / PixelArt.PPU);
            float lengthByEnd = moved + SpearRules.ThrustHitLengthWorld;
            float lengthByMid = moved * 0.5f + lungeWorld + SpearRules.ThrustHitLengthWorld;
            float length = Mathf.Max(lengthByEnd, lengthByMid);
            HitLine(origin, d, length, SpearRules.ThrustHitWidthWorld, mult, true);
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
            // Boss 入场降落期间处于不可受击状态：玩家的攻击不扣血、不触发命中反馈。
            var invulnerable = target.GetComponent<IInvulnerableTarget>();
            if (invulnerable != null && invulnerable.BlocksIncomingHit) return;

            // 持盾怪正面格挡：伤害归零，不吸血不回技力
            var blocker = target.GetComponent<IBlocksAttack>();
            if (blocker != null && blocker.BlocksFrom(transform.position))
            {
                CombatVisuals.Ring(target.transform.position, new Color(0.7f, 0.8f, 1f, 0.9f));
                return;
            }

            bool wasDead = target.Health.IsDead;

            // 第四轮：受击滤镜统一为红0.2s→白0.1s→红0.2s；Boss同样闪红白，但不接受击退/击飞。
            target.Hurt(damage, HitFeedbackRules.WhiteFilter);
            Sfx.PlayFleshHit();   // 所有武器/技能的每次实际命中共用利器割开血肉声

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

        /// <summary>小怪/角色普通受击的击退距离：第四轮明确为10游戏像素。</summary>
        public const float KnockbackDistance = HitFeedbackRules.KnockbackDistanceWorld;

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

        private PartInstance PartAt(PartSlot slot)
        {
            return Weapon != null ? Weapon.Get(slot) : null;
        }

        private bool HasSecondarySkill(PartSlot slot, out WeaponType secondary)
        {
            secondary = WeaponType.KnightSword;
            var part = PartAt(slot);
            if (part == null || !part.IsArtifact || part.ArtifactRightWeapon == part.Weapon) return false;
            secondary = part.ArtifactRightWeapon;
            return true;
        }

        /// <summary>神器首部：左边决定动作，右边追加其普攻判定组（伤害倍率同为每段70%）。</summary>
        private void EchoSecondaryNormalHit(Vector2 dir, int step)
        {
            if (!HasSecondarySkill(PartSlot.Head, out var type)) return;
            switch (type)
            {
                case WeaponType.Axe:
                    HitSector(dir, MeleeReachNormal, 360f, 0.7f, false); break;
                case WeaponType.Spear:
                    HitSector(dir, MeleeReachNormal, 90f, 0.7f, false); break;
                default:
                    HitSector(dir, MeleeReachNormal, 120f, 0.7f, false); break;
            }
        }

        /// <summary>神器中部点按重击：左边仍是主招式；右边追加对应点按的150%伤害组（太刀右部为格挡，不产生额外斩击）。</summary>
        private void EchoSecondaryTapHeavy(Vector2 dir)
        {
            if (!HasSecondarySkill(PartSlot.Mid, out var type)) return;
            switch (type)
            {
                case WeaponType.Axe: HitSector(dir, MeleeReachHeavy, 360f, 1.5f, true); break;
                case WeaponType.Spear: HitLine(transform.position, dir, SpearRules.HeavyThrustReach, SpearRules.HeavyHitWidth, 1.5f, true); break;
                case WeaponType.KnightSword: HitSector(dir, MeleeReachHeavy, 180f, 1.5f, true); break;
            }
        }

        /// <summary>
        /// 神器中部蓄力重击的右部追加组：主武器动作/特效仍完全由左部决定。
        /// 追加骑士月牙、长枪多段直线判定或巨斧蓄力伤害+裂痕；右部为太刀时其技能是防御性招架，不叠进攻击型蓄力。
        /// </summary>
        private void EchoSecondaryChargedHeavy(Vector2 dir, float ratio)
        {
            if (!HasSecondarySkill(PartSlot.Mid, out var type)) return;
            ratio = Mathf.Clamp01(ratio);
            switch (type)
            {
                case WeaponType.KnightSword:
                    CrescentWave.Spawn(transform.position, dir, CrescentRangePixels / PixelArt.PPU, 1.5f + ratio, this);
                    break;
                case WeaponType.Spear:
                    int count = SpearRules.ThrustCountForCharge(ratio);
                    for (int i = 0; i < count; i++)
                        HitLine(transform.position, dir, SpearRules.HeavyThrustReach, SpearRules.HeavyHitWidth, SpearRules.HeavyPerThrustMultiplier, true);
                    break;
                case WeaponType.Axe:
                    HitLine(transform.position, dir, 7f, 1.8f, 1f + ratio, true);
                    HitLine(transform.position, dir, 7f, 1.2f, AxeQCrackMultiplier, true);
                    CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.95f, 0.88f, 1f));
                    break;
            }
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
            StartNormalAttack();
        }

        public void TestHeavyTap()
        {
            TryStartHeavyTap();
        }
        /// <summary>测试：与真实右键按下走同一入口，开始蓄力并取消普攻动作。</summary>
        public bool TestBeginHeavyCharge() => TryBeginHeavyCharge();
        /// <summary>测试：与真实右键松开走同一入口，按实际蓄力时间放出点按/蓄力重击。</summary>
        public bool TestReleaseHeavyCharge() => TryReleaseHeavyCharge();
        public void TestSkillQ() => CastQ();
        public void TestSkillE() => CastE();
        /// <summary>测试隔离用：清掉所有 Q 持续增益与圣枪形态，方便逐把武器验证而不互相污染。</summary>
        public void TestClearWeaponBuffs()
        {
            _damageBuffUntil = 0f;
            _aspdBuffUntil = 0f;
            _axeQBuffUntil = 0f;
            _iaiBuffUntil = 0f;
            _holyStanceUntil = 0f;
            _invulnUntil = 0f;
        }

        /// <summary>测试接口：直接放一次蓄力重击（ratio=1 为蓄满），给 -autotest 截月牙剑气。</summary>
        public void TestChargedHeavy(float ratio) => ChargedHeavy(Mathf.Clamp01(ratio));
    }
}
