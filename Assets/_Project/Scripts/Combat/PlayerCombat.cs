// PlayerCombat.cs
// 作用：M4 战斗核心——三套武器的普攻/重击（含蓄力）、Q/E 技能、技力、回血、受击无敌与吸血。
// 技巧：招式参数集中在 Profile 表里，命中判定用 DamageMath 的扇形/线段/圆形；伤害结算走 4.3 的取整规则。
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
        public bool IsInvulnerable => Time.time < _invulnUntil || HolyStance;

        public int PanelAttack => 5 + (Weapon != null ? Weapon.BonusAttack : 0);
        public int DefensePercent => Weapon != null ? Weapon.BonusDefensePercent : 0;
        public int LifestealPercent => Weapon != null ? Weapon.BonusLifestealPercent : 0;
        public int AspdPercent => 100 + (Weapon != null ? Weapon.BonusAttackSpeedPercent : 0) + (Time.time < _aspdBuffUntil ? 40 : 0);

        private bool _busy;
        private float _chargeStart;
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

        // 右键点按重击的术中/后摇（反馈 #6）
        private const float HeavyWindup = 0.3f;
        private const float HeavyRecovery = 0.3f;

        // 蓄力起止（反馈 #7）：0.5s 开始算蓄，1.5s 蓄满
        public const float ChargeStartTime = 0.5f;
        public const float ChargeFullSpan = 1.0f;

        // 自动化测试用的瞄准注入（不依赖真实鼠标）
        private bool _useTestAim;
        private Vector2 _testAim;

        private float SpeedMul => Mathf.Max(0.2f, AspdPercent / 100f);
        private float DamageMul => Time.time < _damageBuffUntil ? 1.3f : 1f;

        private struct Profile
        {
            public int NormalHits;
            public float NormalArc;
            public float NormalRadius;
            public float Windup;
            public float Interval;
            public float HeavyArc;
            public float HeavyRadius;
            public float ChargeTime;
        }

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

            if (Input.GetMouseButtonDown(0) && !_busy)
            {
                StartCoroutine(NormalAttackStep());
            }

            // 右键：短按点按重击 / 长按蓄力，0.5s 起蓄、1.5s 蓄满（反馈 #6 / #7）
            if (Input.GetMouseButtonDown(1) && !_busy)
            {
                IsCharging = true;
                _chargeStart = Time.time;
                ChargeRatio = 0f;
            }
            if (IsCharging)
            {
                float held = Time.time - _chargeStart;
                ChargeRatio = Mathf.Clamp01((held - ChargeStartTime) / ChargeFullSpan);

                if (Input.GetMouseButtonUp(1))
                {
                    IsCharging = false;
                    if (held < ChargeStartTime)
                    {
                        // 不到 0.5 秒算点按重击
                        StartCoroutine(HeavyTapRoutine());
                    }
                    else
                    {
                        ChargedHeavy(Mathf.Clamp01((held - ChargeStartTime) / ChargeFullSpan));
                    }
                }
            }

            if (Input.GetKeyDown(KeyCode.Q)) CastQ();
            if (Input.GetKeyDown(KeyCode.E)) CastE();
            if (Input.GetKeyDown(KeyCode.R)) UseHeal();
            if (Input.GetKeyDown(KeyCode.F3)) TakeHit(6f); // 调试受击
        }

        // ---------------- 招式 ----------------

        /// <summary>打一段普攻（反馈 #2）：点一次出一段，段数在连招窗口内递增。</summary>
        private IEnumerator NormalAttackStep()
        {
            _busy = true;
            yield return null;

            if (HolyStance)
            {
                yield return HolyDash();
                _busy = false;
                yield break;
            }

            Profile p = GetProfile();
            int hits = Mathf.Max(1, p.NormalHits);
            int step = Mathf.Clamp(_comboStep, 0, hits - 1);

            yield return new WaitForSeconds(p.Windup / SpeedMul);

            Vector2 dir = AimDir();
            bool spear = CurrentWeaponType() == WeaponType.Spear;
            // 第七轮 #1：长枪三段 = 戳刺 / 戳刺 / 横扫，只有第三段是扇形
            bool spearSweep = spear && hits >= 3 && step == hits - 1;

            if (spear && !spearSweep)
            {
                // 前两段：戳刺动作，不画扇形特效
                if (View != null) View.PlayThrust(dir, 0.9f, 0.15f);
                HitSector(dir, p.NormalRadius, p.NormalArc, 0.7f, false);
            }
            else
            {
                // 骑士剑普攻 / 长枪第三段横扫：武器扫过扇形 + 扇形白色特效
                if (View != null) View.PlaySwing(p.NormalArc * (step % 2 == 0 ? 1f : -1f), 0.16f);
                HitSector(dir, p.NormalRadius, p.NormalArc, 0.7f, false);
                CombatVisuals.Slash(transform.position, dir, p.NormalArc, p.NormalRadius, new Color(1f, 1f, 1f, 0.75f));
            }

            // 这一段打完后开连招窗口：0.5 秒内再点就出下一段，否则下次从第一段重来
            _comboStep = (step + 1) % hits;
            _comboExpire = Time.time + ComboWindow;
            _busy = false;
        }

        /// <summary>右键点按重击（反馈 #6）：0.3s 术中动作后命中，再 0.3s 后摇才能再次出手。</summary>
        private IEnumerator HeavyTapRoutine()
        {
            _busy = true;
            yield return null;

            Profile p = GetProfile();
            Vector2 dir = AimDir();
            if (View != null) View.PlaySwing(p.HeavyArc, HeavyWindup);

            // 术中：挥砍过程
            yield return new WaitForSeconds(HeavyWindup);

            HitSector(dir, p.HeavyRadius, p.HeavyArc, 1.5f, true);
            CombatVisuals.Slash(transform.position, dir, p.HeavyArc, p.HeavyRadius, new Color(1f, 0.9f, 0.5f, 0.9f));

            // 第五轮反馈 #3：巨斧的「重击」也要留地面裂痕（点按重击比蓄力砸地短一些）
            if (CurrentWeaponType() == WeaponType.Axe)
            {
                CombatVisuals.Crack(transform.position, dir, 4.5f, new Color(1f, 0.95f, 0.88f, 1f));
            }

            // 后摇：这段时间内不能再出普攻/重击
            yield return new WaitForSeconds(HeavyRecovery);
            _busy = false;
        }

        private void ChargedHeavy(float ratio)
        {
            Vector2 dir = AimDir();
            switch (CurrentWeaponType())
            {
                case WeaponType.KnightSword:
                    // 反馈 #7：改成向鼠标方向发射一道有飞行速度的月牙剑气，沿途伤害（不再是瞬间的整条射线）
                    float mult = 1.5f + ratio;
                    if (View != null) View.PlaySwing(120f, 0.2f);
                    CrescentWave.Spawn(transform.position, dir,
                        CrescentRangePixels / PixelArt.PPU, mult, this);
                    break;

                case WeaponType.Spear:
                    StartCoroutine(ThrustBurst());
                    break;

                default:
                    AxeSlam();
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

                yield return new WaitForSeconds(0.28f / Mathf.Max(0.5f, SpeedMul));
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

        private void AxeSlam()
        {
            Vector2 dir = AimDir();
            if (View != null) View.PlaySwing(180f, 0.25f);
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

            switch (CurrentWeaponType())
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
            int cost = (CurrentWeaponType() == WeaponType.KnightSword && Time.time < _damageBuffUntil) ? 5 : 10;
            if (FreeSkills) cost = 0;   // 第七轮 #3：初始房内不消耗技力
            if (Tech < cost) return;

            switch (CurrentWeaponType())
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
            HitTargets(t => Vector2.Distance(t.transform.position, center) <= radius, mult, heavy);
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

        /// <summary>击退距离：反馈 #9 给的「6 个像素格」= 6 / 32 = 0.1875 世界单位。觉得太轻改这里。</summary>
        private const float KnockbackDistance = 6f / 32f;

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

        private WeaponType CurrentWeaponType()
        {
            return Weapon != null && Weapon.Parts[0] != null ? Weapon.Parts[0].Weapon : WeaponType.KnightSword;
        }

        /// <summary>
        /// 判定范围按「武器贴图实际长度」来定（反馈 #5）：
        /// 四段部件各 0.5 单位 = 2.0，加上武器挂点离角色中心 0.55 ≈ 2.55 单位，
        /// 所以普攻半径取 2.6、重击略远取 3.0，和画面上看到的刀身长度对齐。
        /// </summary>
        private const float MeleeReachNormal = 2.6f;
        private const float MeleeReachHeavy = 3.0f;

        private Profile GetProfile()
        {
            switch (CurrentWeaponType())
            {
                case WeaponType.Spear:
                    return new Profile { NormalHits = 3, NormalArc = 90f, NormalRadius = MeleeReachNormal, Windup = 0.1f, Interval = 0.26f, HeavyArc = 180f, HeavyRadius = MeleeReachHeavy, ChargeTime = 2f };
                case WeaponType.Axe:
                    return new Profile { NormalHits = 3, NormalArc = 360f, NormalRadius = MeleeReachNormal, Windup = 0.18f, Interval = 0.34f, HeavyArc = 360f, HeavyRadius = MeleeReachHeavy, ChargeTime = 1.5f };
                default:
                    return new Profile { NormalHits = 3, NormalArc = 120f, NormalRadius = MeleeReachNormal, Windup = 0.12f, Interval = 0.28f, HeavyArc = 180f, HeavyRadius = MeleeReachHeavy, ChargeTime = 2f };
            }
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



