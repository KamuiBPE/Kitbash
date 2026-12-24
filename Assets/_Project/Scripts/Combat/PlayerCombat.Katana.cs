// PlayerCombat.Katana.cs
// 太刀专属战斗逻辑。与其他武器分开实现命中判定与状态，只复用 PlayerCombat 的扣血结算、
// 通用数学工具、WeaponView 的四段贴图运动以及 PlayerController 的冲刺贴图/距离参数。
//   首：独立的三段 70% 太刀普攻（节奏、后摇与骑士剑一致）
//   中：短按/长按格挡与招架 → 完美格挡 → 1 秒内左键优先接一闪
//   后：Q 居合势，10 秒内一闪与 E 四连斩的「一闪类」伤害乘算 +50%
//   末：E 四连斩，每段 90%，刀身独立前伸/回位四次，角色不位移
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Weapons;
using Kitbash.Enemies;

namespace Kitbash.Combat
{
    public partial class PlayerCombat
    {
        // ---------------- 太刀运行时状态 ----------------
        private bool _katanaGuardButtonHeld;
        private bool _katanaGuardStance;
        private float _katanaGuardStart = -999f;
        private float _katanaGuardPoseUntil = -999f;
        /// <summary>太刀格挡/招架赋给角色的无敌截止时间（完美格挡本身也使用这个时间窗）。</summary>
        private float _katanaGuardInvulnUntil;
        /// <summary>完美格挡后允许按左键释放一闪的截止时间；没有就绪时为负。</summary>
        private float _katanaIaiReadyUntil = -1f;
        private float _iaiBuffUntil;
        private bool _katanaIaiActive;
        private bool _katanaSkillEActive;

        /// <summary>Q 的「一闪增伤」是否生效（10 秒）。</summary>
        public bool IaiBuffActive => Time.time < _iaiBuffUntil;
        /// <summary>有效期内按左键会优先释放一闪。</summary>
        public bool IsIaiReady => !_katanaIaiActive && Time.time < _katanaIaiReadyUntil;
        /// <summary>当前处于横刀格挡或招架姿态。</summary>
        public bool IsKatanaGuarding => _katanaGuardStance;
        /// <summary>当前是否被完美格挡/一闪的无敌帧覆盖（不含受击无敌、Shift 冲刺或圣枪形态）。</summary>
        public bool IsKatanaInvulnerable => _katanaIaiActive || Time.time < _katanaGuardInvulnUntil;
        public float KatanaGuardInvulnRemaining => Mathf.Max(0f, _katanaGuardInvulnUntil - Time.time);
        public bool IsKatanaIaiActive => _katanaIaiActive;
        public bool IsKatanaESkillActive => _katanaSkillEActive;
        /// <summary>累计触发次数（HUD/自动化验收用）：完美格挡、普通格挡。</summary>
        public int KatanaPerfectGuardCount { get; private set; }
        public int KatanaNormalBlockCount { get; private set; }
        /// <summary>右键成功按下举刀次数；连续快速点击每次都+1，用于验证无后摇抖刀。</summary>
        public int KatanaGuardPressCount { get; private set; }
        public float IaiReadyRemaining => IsIaiReady ? _katanaIaiReadyUntil - Time.time : 0f;
        public float IaiBuffRemaining => IaiBuffActive ? _iaiBuffUntil - Time.time : 0f;
        /// <summary>按当前状态，一闪命中时的最终倍率（不含旧版骑士剑 Q 的全局增伤）。</summary>
        public float KatanaIaiMultiplier => KatanaRules.EffectiveIaiMultiplier(IaiBuffActive);
        /// <summary>按当前状态，E 每段斩击的最终倍率；Q 生效时视作一闪取 ×1.5。</summary>
        public float KatanaESlashMultiplier => KatanaRules.EffectiveESlashMultiplier(IaiBuffActive);

        /// <summary>
        /// 换武器时清掉上一把太刀的临时姿态和反击窗口；Q 增伤与其他现有增益一样按剩余时间自然结束。
        /// 如果正在一闪/E 协程中，让协程自己收尾，不在这里强行释放 _busy（避免出现重叠出招）。
        /// </summary>
        private void CancelKatanaTransientState()
        {
            bool wasGuarding = _katanaGuardStance;
            _katanaGuardButtonHeld = false;
            _katanaGuardStance = false;
            _katanaGuardInvulnUntil = 0f;
            _katanaGuardStart = -999f;
            _katanaGuardPoseUntil = -999f;
            _katanaIaiReadyUntil = -1f;
            if (View != null) View.SetGuardPose(false);
            if (wasGuarding)
            {
                _bufferedAttackAt = -999f;
                _busy = false;
            }
        }

        // ---------------- 左键分发：一闪优先于普通攻击 ----------------

        private void HandleLeftClick()
        {
            // 需求：先判断是否满足一闪，满足则优先释放；不满足才进入普攻/普攻输入缓存。
            if (IsIaiReady)
            {
                if (TryStartKatanaIai()) return;
            }
            // 专属动作（格挡/一闪/E）期间左键不打断；完美格挡后 _busy 已清，IsIaiReady 优先分支已处理一闪。
            if (_busy || _katanaGuardStance || _katanaIaiActive || _katanaSkillEActive) return;
            // 普攻自己的动作/后摇未走完：只缓存左键，等自己的独立计时结束。
            // 重击动作/蓄力期间不自动缓存，必须玩家主动点击才取消重击。
            if (_normalActive || Time.time < _normalReadyAt)
            {
                if (!_heavyActive && !IsCharging) _bufferedAttackAt = Time.time;
                return;
            }
            if (StartNormalAttack()) return;
        }

        /// <summary>按首部类型分发普攻；圣枪形态仍是原有的形态特例，会把普攻替换成 HolyDash。</summary>
        private bool StartNormalAttack()
        {
            if (_busy || _katanaGuardStance || _katanaIaiActive || _katanaSkillEActive) return false;
            if (_normalActive || Time.time < _normalReadyAt) return false;
            // 普攻可以取消重击：蓄力中按下左键直接放弃蓄力；重击动作中立刻停掉重击协程。
            // 重击自己的后摇截止时间保持原样，下一次重击仍需等它自己的计时走完。
            if (IsCharging) { IsCharging = false; ChargeRatio = 0f; }
            CancelHeavyActive();
            _bufferedAttackAt = -999f;
            _normalActive = true;
            if (PartWeapon(PartSlot.Head) == WeaponType.Katana && !HolyStance)
                _normalRoutine = StartCoroutine(KatanaNormalAttackStep());
            else
                _normalRoutine = StartCoroutine(NormalAttackStep());
            return true;
        }

        // ---------------- 首部：太刀三段普攻 ----------------

        /// <summary>
        /// 太刀版三段普攻。表现复用 WeaponView.PlaySwing（四段 16×16 贴图绕握持轴挥扫）
        /// 和 Slash 刀光；命中由 KatanaNormalStrike 用太刀自己的范围/倍率公式独立判定。
        /// 节奏与骑士剑一致：前摇 0.12 → 挥扫 0.16（过半命中，伤害 70%）→ 后摇 0.3 ÷ 攻速。
        /// </summary>
        private IEnumerator KatanaNormalAttackStep()
        {
            _normalActive = true;
            _bufferedAttackAt = -999f;
            yield return null;

            float recovery = KatanaRules.NormalRecoverySeconds / SpeedMul;
            int step = Mathf.Clamp(_comboStep, 0, KatanaRules.NormalHitCount - 1);
            _normalReadyAt = Time.time + KatanaRules.NormalWindupSeconds + KatanaRules.NormalSwingSeconds + recovery;

            // 1) 前摇：刀未动、无刀光、无伤害
            yield return new WaitForSeconds(KatanaRules.NormalWindupSeconds);

            Vector2 dir = AimDir();
            float swing = KatanaRules.NormalSwingSeconds;
            float swingHalf = swing * 0.5f;
            float dirSign = step % 2 == 0 ? 1f : -1f;   // 与骑士剑一样正/反手交替
            Sfx.PlayWeaponSwing();
            if (View != null) View.PlaySwing(KatanaRules.NormalArcDegrees * dirSign, swing);

            // 2) 挥到一半（刀正指向瞄准方向）才判定太刀伤害并出刀光
            yield return new WaitForSeconds(swingHalf);
            KatanaNormalStrike(dir);
            CombatVisuals.Slash(transform.position, dir, KatanaRules.NormalArcDegrees, KatanaRules.NormalRadius,
                new Color(1f, 1f, 1f, 0.75f), Mathf.Max(0.1f, swing));
            yield return new WaitForSeconds(swing - swingHalf);

            // 3) 动作完成；自己的后摇截止时间已在起手时排好，重击可以随时取消这里的动作而普攻计时仍独立保留。
            _comboStep = (step + 1) % KatanaRules.NormalHitCount;
            _comboExpire = Mathf.Max(Time.time, _normalReadyAt) + ComboWindow;
            _normalActive = false;
            _normalRoutine = null;
        }

        /// <summary>太刀普攻命中：自己的 120°/2.6 单位扇形与 70% 倍率；结算沿用通用 HitOne。</summary>
        private void KatanaNormalStrike(Vector2 direction)
        {
            Vector2 origin = transform.position;
            int damage = DamageMath.RollDamage(PanelAttack, KatanaRules.NormalDamageMultiplier * DamageMul);
            var snapshot = new List<CombatTarget>(CombatTarget.All);
            for (int i = 0; i < snapshot.Count; i++)
            {
                var target = snapshot[i];
                if (target == null || target.Health == null || target.Health.IsDead) continue;
                if (!DamageMath.InSector(origin, direction, KatanaRules.NormalRadius, KatanaRules.NormalArcDegrees,
                        target.transform.position)) continue;
                HitOne(target, damage, false);
            }
            if (HasSecondarySkill(PartSlot.Head, out _)) EchoSecondaryNormalHit(direction, _comboStep);
        }

        // ---------------- 中部：格挡 / 招架 / 完美格挡 ----------------

        /// <summary>
        /// 右键按下：举刀横于身前，同时开启 0.5 秒无敌 + 完美格挡窗口。
        /// 按住满 0.5 秒后视为长按，进入招架状态：完美窗口自然结束后仍是普通格挡，可挡下伤害但没有完美反击；
        /// 等松手时再开一段新的完美窗口。
        /// </summary>
        private void TryBeginKatanaGuard()
        {
            if (Health == null || Health.IsDead || _katanaGuardButtonHeld) return;
            if (_katanaIaiActive || _katanaSkillEActive) return;   // 一闪/E 自身动画不与格挡叠放
            if (_busy && !_katanaGuardStance) return;
            // 太刀中部的右键也是重击位：按下立即取消普攻动作（普攻自己的后摇计时保留），
            // 格挡/招架自身没有后摇；松手后哪怕姿态窗口未结束，下一次右键也能立即重新举刀并重置完美窗口。
            if (IsCharging) { IsCharging = false; ChargeRatio = 0f; }
            CancelNormalActive();
            CancelHeavyActive();
            _bufferedAttackAt = -999f;
            if (!_katanaGuardStance)
            {
                _katanaGuardStance = true;
                _busy = true;
            }
            // 连点抖刀时逻辑判定窗可能仍在，但0.3秒横刀表现已经收回：重新举刀并重置表现时长。
            if (View != null) View.SetGuardPose(true);
            _katanaGuardButtonHeld = true;
            _katanaGuardStart = Time.time;
            _katanaGuardPoseUntil = Time.time + KatanaRules.GuardPoseDuration;
            _katanaGuardInvulnUntil = Time.time + KatanaRules.GuardPerfectWindow;
            KatanaGuardPressCount++;
            if (View != null) View.PlayGuardTwitch();
        }

        /// <summary>
        /// 右键松开：短按（按住不足 0.5 秒）时沿用按下即开始的 0.5 秒格挡窗；
        /// 长按（已进入招架状态）时松手这一刻重新开启 0.5 秒完美格挡窗口——敌人攻击在松手后 0.5 秒内
        /// 命中即触发完美格挡；松手过早、窗口都走完后放下刀则正常受伤。
        /// </summary>
        private void HandleKatanaGuardReleased()
        {
            if (!_katanaGuardButtonHeld) return;
            _katanaGuardButtonHeld = false;
            if (!_katanaGuardStance) return;

            float held = Time.time - _katanaGuardStart;
            if (held >= KatanaRules.GuardHoldThreshold)
            {
                _katanaGuardInvulnUntil = Time.time + KatanaRules.GuardPerfectWindow;
            }
            // 短按：_katanaGuardInvulnUntil 仍是最初按下时算的 0.5 秒；未到点之前保持横刀与无敌。
        }

        /// <summary>无右键事件时推进格挡计时：松手后窗口结束（或短按窗口自然结束）就放下武器恢复行动。</summary>
        private void TickKatanaGuard()
        {
            if (!_katanaGuardStance) return;
            // 短按已松手：横刀动画到0.3s就收回，但0.4s完美判定仍保持到窗口结束。
            if (!_katanaGuardButtonHeld && Time.time >= _katanaGuardPoseUntil && View != null && View.IsGuardPose)
                View.SetGuardPose(false);
            if (_katanaGuardButtonHeld) return;
            if (Time.time >= _katanaGuardInvulnUntil) EndKatanaGuardStance();
        }

        private void EndKatanaGuardStance()
        {
            _katanaGuardStance = false;
            if (View != null) View.SetGuardPose(false);
            if (!_katanaIaiActive && !_katanaSkillEActive)
            {
                _bufferedAttackAt = -999f;
                _busy = false;
            }
        }

        /// <summary>
        /// 任何来袭（近战扇形、冲撞、爆炸、箭矢/Boss 弹幕、F3 调试受击）都走 TakeHit；
        /// 在太刀格挡/招架姿态下先到这里：
        ///   1) 格挡/松手窗口内 → 完美格挡：清脆音、免伤、退出姿态、开启 1 秒一闪就绪窗口；
        ///   2) 窗口外、仍按着右键持续招架 → 普通格挡：沉闷音、免伤、但保持招架且不给一闪。
        /// 完美窗口自带的无敌时间仍保留到其自然结束，所以不会立刻被同一波第二段伤害打中。
        /// </summary>
        private bool TryKatanaGuardIncoming()
        {
            if (!_katanaGuardStance) return false;
            if (Time.time >= _katanaGuardInvulnUntil)
            {
                // 已经松手且新的完美窗口也走完：姿态应结束，不能靠 Update 的先后顺序多挡一下。
                if (!_katanaGuardButtonHeld)
                {
                    EndKatanaGuardStance();
                    return false;
                }
                // 普通格挡（非完美）：长按招架但没卡在完美窗口内。只挡伤害，不触发反击窗口，也继续举刀。
                KatanaNormalBlockCount++;
                Sfx.PlayGuardDull();
                CombatVisuals.Ring(transform.position, new Color(0.72f, 0.77f, 0.84f, 0.62f));
                Debug.Log(string.Format("[Katana] normalBlock count={0} hp={1}", KatanaNormalBlockCount,
                    Health != null ? Health.Current : -1));
                return true;
            }

            KatanaPerfectGuardCount++;
            _katanaGuardStance = false;
            _katanaGuardButtonHeld = false;
            _katanaIaiReadyUntil = Time.time + KatanaRules.IaiReadyWindow;
            _bufferedAttackAt = -999f;
            _busy = false;   // 允许玩家下一秒立刻用左键接一闪，也可以继续移动
            if (View != null) View.SetGuardPose(false);
            Sfx.PlayGuardPerfect();
            CombatVisuals.Ring(transform.position, new Color(0.82f, 0.95f, 1f, 1f));
            Debug.Log(string.Format("[Katana] perfectGuard at={0:F3}s readyFor={1:F1}s invulnLeft={2:F2}s",
                Time.time, KatanaRules.IaiReadyWindow, Mathf.Max(0f, _katanaGuardInvulnUntil - Time.time)));
            return true;
        }

        // ---------------- 一闪 ----------------

        private bool TryStartKatanaIai()
        {
            if (!IsIaiReady) return false;
            // 完美格挡会清 busy；这里仍防御其他正在进行的出招，避免重叠协程。
            if (_busy || _katanaGuardStance || _katanaSkillEActive || _katanaIaiActive) return false;
            _katanaIaiReadyUntil = -1f;
            StartCoroutine(KatanaIaiRoutine());
            return true;
        }

        /// <summary>
        /// 一闪：锁定挥出瞬间的鼠标方向，用距离 = 一次 Shift 冲刺的距离（dodgeSpeed × dodgeDuration）
        /// 在 0.3 秒内突进；全程无敌、朝鼠标方向、不消耗冲刺次数。伤害 150%，
        /// Q 生效时按 KatanaRules 乘算为 225%。移动只作用于角色本体（刀身再由 PlayThrust 快斩）。
        /// </summary>
        private IEnumerator KatanaIaiRoutine()
        {
            _katanaIaiActive = true;
            _busy = true;
            _bufferedAttackAt = -999f;

            bool buffed = IaiBuffActive;   // 一次出招内快照，避免 10 秒竞态导致半个一闪吃不到增伤
            Vector2 start = transform.position;
            Vector2 dir = AimDir();
            if (dir.sqrMagnitude < 0.0001f) dir = Vector2.right;
            float duration = KatanaRules.IaiDuration;
            float dodgeDistance = Controller != null
                ? Controller.dodgeSpeed * Controller.dodgeDuration
                : 10f * 0.28f;
            Vector2 end = ClampDashEnd(start, start + dir * dodgeDistance, dir, true);
            float moved = Vector2.Distance(start, end);
            var rb = GetComponent<Rigidbody2D>();

            _invulnUntil = Mathf.Max(_invulnUntil, Time.time + duration);
            if (Controller != null) Controller.PlayDashPose(dir, duration);   // 只是冲刺贴图，不消耗次数
            if (View != null) View.PlayThrust(dir, 1.15f, duration);
            Sfx.PlayKatanaIai(false);   // 拔刀斩：与 E 四连斩共用同一素材
            CombatVisuals.KatanaIaiTrail(start, end, dir, 0.22f);
            Debug.Log(string.Format("[Katana] iai start dir=({0:F2},{1:F2}) distance={2:F3} buffed={3} multiplier={4:F3} duration={5:F2}",
                dir.x, dir.y, moved, buffed, KatanaRules.EffectiveIaiMultiplier(buffed), duration));

            var hitOnce = new HashSet<CombatTarget>();
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = Mathf.Min(Time.deltaTime, duration - elapsed);
                elapsed += dt;
                float k = Mathf.Clamp01(elapsed / duration);
                Vector2 pos = Vector2.Lerp(start, end, k);
                if (rb != null) rb.position = pos; else transform.position = pos;
                KatanaIaiSweep(start, dir, Vector2.Distance(start, pos), hitOnce, buffed);
                yield return null;
            }

            if (rb != null)
            {
                rb.position = end;
                // Rigidbody2D 的插值会让 transform 在最后几帧仍停在 end 前一点；
                // 收招时把两者都落到精确终点，实际站立位置才真正等于一个完整闪避距离。
                transform.position = end;
                rb.linearVelocity = Vector2.zero;
            }
            else transform.position = end;
            KatanaIaiSweep(start, dir, moved, hitOnce, buffed);

            _katanaIaiActive = false;
            _busy = false;
            Debug.Log(string.Format("[Katana] iai done elapsed={0:F3}s moved={1:F3} hits={2}",
                duration, Vector2.Distance(start, end), hitOnce.Count));
        }

        /// <summary>一闪的专属沿路径判定：每个目标只吃一次，倍率 = 150% ×（Q 时 1.5）。</summary>
        private void KatanaIaiSweep(Vector2 start, Vector2 dir, float travelled, HashSet<CombatTarget> hitOnce, bool buffed)
        {
            int damage = DamageMath.RollDamage(PanelAttack, KatanaRules.EffectiveIaiMultiplier(buffed) * DamageMul);
            var snapshot = new List<CombatTarget>(CombatTarget.All);
            for (int i = 0; i < snapshot.Count; i++)
            {
                var target = snapshot[i];
                if (target == null || target.Health == null || target.Health.IsDead || hitOnce.Contains(target)) continue;
                if (!DamageMath.InLine(start, dir, travelled + KatanaRules.IaiPathReach, KatanaRules.IaiPathWidth,
                        target.transform.position)) continue;
                hitOnce.Add(target);
                HitOne(target, damage, true);
            }
        }

        // ---------------- 末部：E 四连斩 ----------------

        /// <summary>
        /// 太刀 E：按 E 后不立刻出任何刀光。刀身（仅武器贴图）在 0.18 秒的节拍里前伸再回位，共四次；
        /// 每次只在前伸到顶点那一瞬命中前方并生成该段月牙，随后该月牙在自己 0.16 秒的淡出中消失，
        /// 所以四个特效依次出现、不会同时堆在屏幕上。角色本体与 Rigidbody2D 完全不动。
        /// </summary>
        private IEnumerator KatanaESkillRoutine(Vector2 dir)
        {
            _katanaSkillEActive = true;
            _busy = true;
            _bufferedAttackAt = -999f;
            bool iaiBuffed = IaiBuffActive;   // Q 生效期间整招都被视作一闪；开招快照倍率
            Debug.Log(string.Format("[Katana] E start hits={0} perHit={1:F3} iai={2} cost={3}",
                KatanaRules.EHitCount, KatanaRules.EffectiveESlashMultiplier(iaiBuffed),
                iaiBuffed, FreeSkills ? 0 : KatanaRules.ESkillCost));

            float half = KatanaRules.EHitInterval * 0.5f;
            for (int i = 0; i < KatanaRules.EHitCount; i++)
            {
                // 剑气不是凭空出现在技能末端：每一拍从静止刀尖出发，沿锁定方向飞向 ERadius 末端，同时由1/2大小长到正常大小。
                Vector2 bladeTip = View != null
                    ? (Vector2)View.RestBladeTipWorld(dir)
                    : (Vector2)transform.position + dir * 1.65625f;
                CombatVisuals.KatanaEWave(bladeTip, transform.position, dir, i, KatanaRules.EWaveFinalRadii[i]);
                // 只让武器局部坐标在朝向前方做短距离前伸→收回，不改角色/刚体位置。
                if (View != null) View.PlayThrust(dir, KatanaRules.EWeaponLunge, KatanaRules.EHitInterval);
                yield return new WaitForSeconds(half);

                // 前伸顶点：这一刀才真正命中；此时该道剑气已在飞行途中并长大，按原节拍结算伤害。
                KatanaESlashStrike(dir, i, iaiBuffed);
                yield return new WaitForSeconds(half);
            }

            _katanaSkillEActive = false;
            _busy = false;
            Debug.Log("[Katana] E done hits=" + KatanaRules.EHitCount + " iai=" + iaiBuffed);
        }

        /// <summary>E 的一段：太刀独立的正面半圆判定，倍率 90%，Q 期间按乘算变成 135%。</summary>
        private void KatanaESlashStrike(Vector2 dir, int index, bool iaiBuffed)
        {
            // 第 index 刀伸到最前、出月牙的同一拍才播一次拔刀声；四次按 0.18 秒间隔连续出现。
            Sfx.PlayKatanaIai(true);
            Vector2 origin = transform.position;
            int damage = DamageMath.RollDamage(PanelAttack,
                KatanaRules.EffectiveESlashMultiplier(iaiBuffed) * DamageMul);
            var snapshot = new List<CombatTarget>(CombatTarget.All);
            int hits = 0;
            for (int i = 0; i < snapshot.Count; i++)
            {
                var target = snapshot[i];
                if (target == null || target.Health == null || target.Health.IsDead) continue;
                if (!DamageMath.InSector(origin, dir, KatanaRules.ERadius, KatanaRules.EArcDegrees,
                        target.transform.position)) continue;
                HitOne(target, damage, true);
                hits++;
            }

            Debug.Log(string.Format("[Katana] E slash#{0} t={1:F3}s dmg={2} targets={3} iai={4}",
                index + 1, Time.time, damage, hits, iaiBuffed));
        }

        // ---------------- 自动化测试接口（走与真实输入相同的入口） ----------------

        /// <summary>测试：模拟一次鼠标左键按下。完整经过「先判断一闪，否则普攻」的分发。</summary>
        public void TestLeftClick() => HandleLeftClick();
        /// <summary>测试：模拟鼠标右键按下（格挡开始）。</summary>
        public void TestKatanaGuardDown() => TryBeginKatanaGuard();
        /// <summary>测试：模拟鼠标右键松开（短按结束或长按招架释放）。</summary>
        public void TestKatanaGuardUp() => HandleKatanaGuardReleased();
    }
}
