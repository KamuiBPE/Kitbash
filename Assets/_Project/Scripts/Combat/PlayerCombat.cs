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
            if (Health == null || Health.IsDead) return;
            if (Time.timeScale == 0f) return; // 背包/暂停时不响应
            if (View != null) View.SetAim(AimDir());

            if (Input.GetMouseButtonDown(0) && !_busy)
            {
                StartCoroutine(NormalAttack());
            }

            if (Input.GetMouseButtonDown(1) && !_busy)
            {
                IsCharging = true;
                _chargeStart = Time.time;
            }
            if (IsCharging)
            {
                ChargeRatio = Mathf.Clamp01((Time.time - _chargeStart) / GetProfile().ChargeTime);
                if (Input.GetMouseButtonUp(1))
                {
                    IsCharging = false;
                    float held = Time.time - _chargeStart;
                    if (held < 0.2f) HeavyTap();
                    else ChargedHeavy(Mathf.Clamp01(held / GetProfile().ChargeTime));
                }
            }

            if (Input.GetKeyDown(KeyCode.Q)) CastQ();
            if (Input.GetKeyDown(KeyCode.E)) CastE();
            if (Input.GetKeyDown(KeyCode.R)) UseHeal();
            if (Input.GetKeyDown(KeyCode.F3)) TakeHit(6f); // 调试受击
        }

        // ---------------- 招式 ----------------

        private IEnumerator NormalAttack()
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
            for (int i = 0; i < p.NormalHits; i++)
            {
                yield return new WaitForSeconds(p.Windup / SpeedMul);
                Vector2 dir = AimDir();
                if (View != null)
                {
                    if (CurrentWeaponType() == WeaponType.Spear) View.PlayThrust(dir, 0.9f, 0.15f);
                    else View.PlaySwing(p.NormalArc * (i % 2 == 0 ? 1f : -1f), 0.16f);
                }
                HitSector(dir, p.NormalRadius, p.NormalArc, 0.7f, false);
                CombatVisuals.Slash(transform.position, dir, p.NormalArc, p.NormalRadius, new Color(1f, 1f, 1f, 0.75f));
                yield return new WaitForSeconds(p.Interval / SpeedMul);
            }

            _busy = false;
        }

        private void HeavyTap()
        {
            Profile p = GetProfile();
            Vector2 dir = AimDir();
            if (View != null) View.PlaySwing(p.HeavyArc, 0.2f);
            HitSector(dir, p.HeavyRadius, p.HeavyArc, 1.5f, true);
            CombatVisuals.Slash(transform.position, dir, p.HeavyArc, p.HeavyRadius, new Color(1f, 0.9f, 0.5f, 0.9f));
        }

        private void ChargedHeavy(float ratio)
        {
            Vector2 dir = AimDir();
            switch (CurrentWeaponType())
            {
                case WeaponType.KnightSword:
                    // 剑气：150% 起，蓄满 250%，可穿过路径上的敌人
                    float mult = 1.5f + ratio;
                    if (View != null) View.PlayThrust(dir, 0.6f, 0.15f);
                    HitLine(transform.position, dir, 14f, 1.4f, mult, true);
                    CombatVisuals.Wave(transform.position, dir, 14f, new Color(0.7f, 0.9f, 1f, 0.9f));
                    break;

                case WeaponType.Spear:
                    StartCoroutine(ThrustBurst());
                    break;

                default:
                    AxeSlam();
                    break;
            }
        }

        private IEnumerator ThrustBurst()
        {
            for (int i = 0; i < 4; i++)
            {
                Vector2 dir = AimDir();
                if (View != null) View.PlayThrust(dir, 1f, 0.15f);
                HitSector(dir, 3.2f, 90f, 0.6f, true);
                CombatVisuals.Slash(transform.position, dir, 90f, 3.2f, new Color(0.8f, 0.95f, 1f, 0.8f));
                yield return new WaitForSeconds(0.6f / Mathf.Max(0.5f, SpeedMul));
            }
        }

        private void AxeSlam()
        {
            Vector2 dir = AimDir();
            if (View != null) View.PlaySwing(180f, 0.25f);
            HitLine(transform.position, dir, 3.2f, 1.8f, 2.0f, true);
            HitLine(transform.position, dir, 7f, 1.2f, 2.0f, true);
            CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.6f, 0.3f, 1f));

            if (Time.time < _extraCrackUntil)
            {
                HitLine(transform.position, dir, 7f, 1.2f, 2.0f, true);
                CombatVisuals.Crack(transform.position, dir, 7f, new Color(1f, 0.6f, 0.3f, 1f));
            }
        }

        private void CastQ()
        {
            if (Tech < 10) return;
            Tech -= 10;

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
            if (Tech < cost) return;

            switch (CurrentWeaponType())
            {
                case WeaponType.KnightSword:
                {
                    Tech -= cost;
                    Vector2 target = MouseWorld();
                    HitCircle(target, 1.6f, 3.0f, true);
                    CombatVisuals.HolySword(target, new Color(0.7f, 0.85f, 1f, 1f));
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
                        CombatVisuals.Crack(transform.position, crackDir, 7f, new Color(1f, 0.55f, 0.25f, 1f));

                        if (Time.time < _extraCrackUntil)
                        {
                            HitLine(transform.position, crackDir, 7f, 1.1f, 1.5f, true);
                            CombatVisuals.Crack(transform.position, crackDir, 7f, new Color(1f, 0.55f, 0.25f, 1f));
                        }
                    }
                    break;
                }
            }
        }

        private IEnumerator HolyDash()
        {
            Vector2 dir = AimDir();
            var target = NearestTarget(6f);
            if (target != null)
            {
                dir = ((Vector2)target.transform.position - (Vector2)transform.position).normalized;
            }

            Vector2 start = transform.position;
            Vector2 end = start + dir * 2.5f;
            var rb = GetComponent<Rigidbody2D>();
            if (rb != null) rb.position = end;
            else transform.position = end;

            HitLine(start, dir, 3.2f, 1.4f, 0.7f, true);
            CombatVisuals.Wave(start, dir, 3f, new Color(1f, 0.9f, 0.4f, 0.9f));
            yield return new WaitForSeconds(0.3f);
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

                // 持盾怪正面格挡：伤害归零，不吸血不回技力
                var blocker = target.GetComponent<IBlocksAttack>();
                if (blocker != null && blocker.BlocksFrom(transform.position))
                {
                    CombatVisuals.Ring(target.transform.position, new Color(0.7f, 0.8f, 1f, 0.9f));
                    continue;
                }

                bool wasDead = target.Health.IsDead;
                target.Hurt(damage, new Color(1f, 0.4f, 0.4f, 1f));

                int heal = DamageMath.LifestealHeal(damage, LifestealPercent);
                if (heal > 0 && Health != null) Health.Heal(heal);

                if (target.Health.IsDead && !wasDead)
                {
                    Tech = Mathf.Min(MaxTech, Tech + 5);
                    HealEnergy = Mathf.Min(10, HealEnergy + 1);
                }
                else
                {
                    Tech = Mathf.Min(MaxTech, Tech + (heavy ? 2 : 1));
                }
            }
        }

        // ---------------- 工具 ----------------

        private WeaponType CurrentWeaponType()
        {
            return Weapon != null && Weapon.Parts[0] != null ? Weapon.Parts[0].Weapon : WeaponType.KnightSword;
        }

        private Profile GetProfile()
        {
            switch (CurrentWeaponType())
            {
                case WeaponType.Spear:
                    return new Profile { NormalHits = 3, NormalArc = 90f, NormalRadius = 2.8f, Windup = 0.1f, Interval = 0.26f, HeavyArc = 180f, HeavyRadius = 2.8f, ChargeTime = 2f };
                case WeaponType.Axe:
                    return new Profile { NormalHits = 3, NormalArc = 360f, NormalRadius = 2.0f, Windup = 0.18f, Interval = 0.34f, HeavyArc = 360f, HeavyRadius = 2.2f, ChargeTime = 1.5f };
                default:
                    return new Profile { NormalHits = 3, NormalArc = 120f, NormalRadius = 2.2f, Windup = 0.12f, Interval = 0.28f, HeavyArc = 180f, HeavyRadius = 2.4f, ChargeTime = 2f };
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
            if (!_busy) StartCoroutine(NormalAttack());
        }

        public void TestHeavyTap() => HeavyTap();
        public void TestSkillQ() => CastQ();
        public void TestSkillE() => CastE();
    }
}



