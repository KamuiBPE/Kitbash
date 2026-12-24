// AutoTestRunner.Round3.cs
// 第三轮反馈验收：普攻↔重击互相取消、各自后摇独立、太刀右键无后摇抖刀、蓄力条距头顶12像素。
using System.Collections;
using UnityEngine;
using Kitbash.Combat;
using Kitbash.Weapons;
using Kitbash.UI;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _round3Failures;

        private void Round3Expect(bool ok, string label)
        {
            if (ok) return;
            _round3Failures++;
            Debug.LogError("[Round3Test] FAIL " + label);
        }

        private void Round3Prepare(CombatTarget dummy, Vector3 dummyHome, Vector3 attackPos)
        {
            var rb = _player.GetComponent<Rigidbody2D>();
            Round2Place(_player, rb, attackPos);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            _boot.Combat.SetTestAim(dummyHome);
            _boot.Combat.Health.Configure(_boot.Combat.Health.Max, true);
            _boot.Combat.TestClearWeaponBuffs();
            _boot.Combat.RestoreState(_boot.Combat.MaxTech, _boot.Combat.HealCharges, _boot.Combat.HealEnergy);
        }

        private IEnumerator Round3WaitIdle(PlayerCombat combat, float timeout = 3f)
        {
            float t = Time.time;
            while (combat.IsBusy && Time.time - t < timeout) yield return null;
        }

        private IEnumerator RunRound3Checks(CombatTarget dummy)
        {
            _round3Failures = 0;
            var combat = _boot.Combat;
            var pc = _player.GetComponent<PlayerController>();
            var rb = _player.GetComponent<Rigidbody2D>();
            var view = _player.transform.Find("Weapon").GetComponent<WeaponView>();
            Vector3 playerHome = _player.transform.position;
            Vector3 dummyHome = dummy.transform.position;
            Vector3 attackPos = dummyHome + new Vector3(-1.8f, 0f, 0f);
            int normalHit = DamageMath.RollDamage(combat.PanelAttack, 0.7f);
            int heavyHit = DamageMath.RollDamage(combat.PanelAttack, 1.5f);
            _boot.SelectWeapon(WeaponType.KnightSword);
            yield return Round3WaitIdle(combat);

            // ---------- A. 重击取消普攻动作；普攻自己的后摇继续按原截止时间走 ----------
            Round3Prepare(dummy, dummyHome, attackPos);
            yield return null;
            int hpA0 = dummy.Health.Current;
            float tA = Time.time;
            combat.TestNormalAttack();
            bool normalAStarted = combat.IsNormalAttacking;
            yield return new WaitForSeconds(0.060f);
            bool normalStillSwinging = combat.IsNormalAttacking;
            float normalRemainingBeforeCancel = combat.NormalRecoveryRemaining;
            float tHeavyA = Time.time;
            combat.TestHeavyTap();
            bool heavyStartedA = combat.IsHeavyAttacking;
            bool heavyCancelledNormal = normalStillSwinging && combat.IsHeavyAttacking && !combat.IsNormalAttacking;
            float normalRemainingAfterCancel = combat.NormalRecoveryRemaining;
            while (combat.IsHeavyAttacking && Time.time - tHeavyA < 1.2f) yield return null;
            int dropAfterCancelledNormal = hpA0 - dummy.Health.Current;
            bool bothInIndependentRecovery = combat.IsNormalRecovering && combat.IsHeavyRecovering;
            float nRemAtHeavyActiveEnd = combat.NormalRecoveryRemaining;
            float hRemAtHeavyActiveEnd = combat.HeavyRecoveryRemaining;
            while (combat.NormalRecoveryRemaining > 0f && Time.time - tA < 2f) yield return null;
            float normalBecameReadyAt = Time.time - tA;
            bool heavyStillRecoveringThen = combat.IsHeavyRecovering;
            int hpBeforeFollowNormal = dummy.Health.Current;
            combat.TestNormalAttack();
            bool normalStartedInHeavyRecovery = combat.IsNormalAttacking && heavyStillRecoveringThen;
            while (combat.IsNormalAttacking && Time.time - tA < 2f) yield return null;
            int followNormalDrop = hpBeforeFollowNormal - dummy.Health.Current;
            int totalDropA = hpA0 - dummy.Health.Current;
            Round3Expect(normalAStarted && heavyCancelledNormal && dropAfterCancelledNormal == heavyHit
                && normalRemainingBeforeCancel > 0.2f && normalRemainingAfterCancel > 0.2f && normalRemainingAfterCancel <= normalRemainingBeforeCancel + 0.002f
                && bothInIndependentRecovery && nRemAtHeavyActiveEnd > 0.02f && hRemAtHeavyActiveEnd > 0.02f
                && heavyStillRecoveringThen && normalStartedInHeavyRecovery && followNormalDrop == normalHit && totalDropA == heavyHit + normalHit,
                "重击应取消普攻动作但保留普攻自己的后摇；普攻计时走完时即使重击还在后摇也应能立刻普攻");
            Debug.Log(string.Format("[Round3Test] A heavyCancelsNormal: normalStarted={0}, stillSwingingBeforeHeavy={1}, heavyStarted={2}, cancelledNormalDealtDamage=0, heavyDealt={3}(expect{4}) | ownRecovery normal {5:F3}s->{6:F3}s, heavyStart={7:F3}s | bothRecovering={8} (normalRemain={9:F3},heavyRemain={10:F3}) | normalReadyAfterOriginalTimer={11:F3}s whileHeavyStillRecovering={12} -> followNormalStarted={13} dealt={14}, total={15}",
                normalAStarted, normalStillSwinging, heavyStartedA, dropAfterCancelledNormal, heavyHit,
                normalRemainingBeforeCancel, normalRemainingAfterCancel, tHeavyA - tA, bothInIndependentRecovery,
                nRemAtHeavyActiveEnd, hRemAtHeavyActiveEnd, normalBecameReadyAt, heavyStillRecoveringThen,
                normalStartedInHeavyRecovery, followNormalDrop, totalDropA));
            yield return Round3WaitIdle(combat);

            // ---------- B. 普攻取消正在挥出的重击；重击自己的后摇继续独立倒计时，期间可再普攻 ----------
            Round3Prepare(dummy, dummyHome, attackPos);
            yield return null;
            int hpB0 = dummy.Health.Current;
            float tB = Time.time;
            combat.TestHeavyTap();
            bool heavyBStarted = combat.IsHeavyAttacking;
            yield return new WaitForSeconds(0.055f);
            bool heavyStillSwinging = combat.IsHeavyAttacking;
            float heavyRemainingAtCancel = combat.HeavyRecoveryRemaining;
            combat.TestNormalAttack();
            bool normalStartedB = combat.IsNormalAttacking;
            bool normalCancelledHeavy = heavyStillSwinging && combat.IsNormalAttacking && !combat.IsHeavyAttacking;
            float heavyRemainingAfterNormalStart = combat.HeavyRecoveryRemaining;
            while (combat.IsNormalAttacking && Time.time - tB < 1.2f) yield return null;
            int dropAfterCancelledHeavy = hpB0 - dummy.Health.Current;
            bool bothRecoveringB = combat.IsNormalRecovering && combat.IsHeavyRecovering;
            Round3Expect(heavyBStarted && normalCancelledHeavy && dropAfterCancelledHeavy == normalHit
                && heavyRemainingAtCancel > 0.2f && heavyRemainingAfterNormalStart > 0.2f && bothRecoveringB,
                "普攻应取消重击动作且重击被取消后不造成伤害，重击后摇计时仍独立保留");
            Debug.Log(string.Format("[Round3Test] B normalCancelsHeavyTap: heavyStarted={0}, stillSwingingBeforeNormal={1}, normalStarted={2}, cancelledHeavyDealtDamage=0, normalDealt={3}(expect{4}) | heavyOwnRecovery remaining={5:F3}s->{6:F3}s after cancel | bothRecoveringAfterNormalActive={7}",
                heavyBStarted, heavyStillSwinging, normalStartedB, dropAfterCancelledHeavy, normalHit,
                heavyRemainingAtCancel, heavyRemainingAfterNormalStart, bothRecoveringB));
            yield return Round3WaitIdle(combat);

            // ---------- C. 普攻正常收招进入自己的后摇：立刻用重击，不被普攻后摇阻挡 ----------
            Round3Prepare(dummy, dummyHome, attackPos);
            yield return null;
            int hpC0 = dummy.Health.Current;
            float tC = Time.time;
            combat.TestNormalAttack();
            while (combat.IsNormalAttacking && Time.time - tC < 1f) yield return null;
            float normalActiveEndedAt = Time.time - tC;
            bool normalInRecovery = combat.IsNormalRecovering && combat.NormalRecoveryRemaining > 0.15f;
            float normalRemainingAtHeavyStart = combat.NormalRecoveryRemaining;
            int hpAfterNormalSwing = dummy.Health.Current;
            combat.TestHeavyTap();
            bool heavyStartedC = combat.IsHeavyAttacking;
            bool heavyStartedDuringNormalRecovery = normalInRecovery && combat.IsHeavyAttacking && combat.IsNormalRecovering;
            while (combat.IsHeavyAttacking && Time.time - tC < 1.2f) yield return null;
            int normalPartC = hpC0 - hpAfterNormalSwing;
            int heavyPartC = hpAfterNormalSwing - dummy.Health.Current;
            Round3Expect(heavyStartedDuringNormalRecovery && normalPartC == normalHit && heavyPartC == heavyHit,
                "普攻进入后摇时应能立刻使用重击，两段伤害分别为70%与150%");
            Debug.Log(string.Format("[Round3Test] C heavyDuringNormalRecovery: normalActiveEndedAt={0:F3}s normalRemaining={1:F3}s -> heavyStarted={2} whileNormalRecovering={3} | normalDealt={4} heavyDealt={5} total={6}",
                normalActiveEndedAt, normalRemainingAtHeavyStart, heavyStartedC, heavyStartedDuringNormalRecovery,
                normalPartC, heavyPartC, normalPartC + heavyPartC));
            yield return Round3WaitIdle(combat);

            // ---------- D. 普攻也能取消蓄力重击动作（月牙尚未放出前取消，不产生额外伤害） ----------
            Round3Prepare(dummy, dummyHome, attackPos);
            yield return null;
            int hpD0 = dummy.Health.Current;
            float tD = Time.time;
            combat.TestChargedHeavy(0f);
            bool chargedHeavyStarted = combat.IsHeavyAttacking;
            yield return new WaitForSeconds(0.035f);
            bool chargedStillActive = combat.IsHeavyAttacking;
            float chargedRemainingAtCancel = combat.HeavyRecoveryRemaining;
            combat.TestNormalAttack();
            bool normalStartedD = combat.IsNormalAttacking;
            bool normalCancelledCharged = chargedStillActive && combat.IsNormalAttacking && !combat.IsHeavyAttacking;
            while (Time.time - tD < 0.68f) yield return null;
            int dropD = hpD0 - dummy.Health.Current;
            Round3Expect(chargedHeavyStarted && normalCancelledCharged && dropD == normalHit && chargedRemainingAtCancel > 0.3f,
                "普攻应能取消蓄力重击的动作；被取消的月牙不出伤害，重击后摇仍保留");
            Debug.Log(string.Format("[Round3Test] D normalCancelsChargedHeavy: chargedHeavyStarted={0}, stillChargedAttackBeforeNormal={1}, normalStarted={2}, chargedHeavyRemainingAtCancel={3:F3}s, finalDrop={4} expectedOnlyNormal={5}",
                chargedHeavyStarted, chargedStillActive, normalStartedD, chargedRemainingAtCancel, dropD, normalHit));
            yield return Round3WaitIdle(combat);

            // ---------- E. 太刀右键：取消普攻、无后摇连续抖刀；每一下重开完美窗口 ----------
            _boot.SelectWeapon(WeaponType.Katana);
            combat.TestClearWeaponBuffs();
            Round3Prepare(dummy, dummyHome, attackPos);
            yield return null;
            combat.TestNormalAttack();
            yield return new WaitForSeconds(0.06f);
            bool katanaNormalActive = combat.IsNormalAttacking;
            int pressesBefore = combat.KatanaGuardPressCount;
            int twitchesBefore = view.GuardTwitchCount;
            combat.TestKatanaGuardDown();
            bool guardCancelledNormal = katanaNormalActive && combat.IsKatanaGuarding && view.IsGuardPose && !combat.IsNormalAttacking;
            combat.TestKatanaGuardUp();
            const int rapidTaps = 8;
            float tapStart = Time.time;
            bool everyPressAccepted = true;
            float maxTwitchDegrees = 0f;
            for (int i = 0; i < rapidTaps; i++)
            {
                yield return null;
                combat.TestKatanaGuardDown();
                everyPressAccepted &= combat.IsKatanaGuarding && view.IsGuardPose;
                combat.TestKatanaGuardUp();
                yield return null;
                maxTwitchDegrees = Mathf.Max(maxTwitchDegrees, Mathf.Abs(view.GuardTwitchOffsetDegrees));
            }
            float tapsElapsed = Time.time - tapStart;
            int expectedPresses = pressesBefore + 1 + rapidTaps;
            int expectedTwitches = twitchesBefore + 1 + rapidTaps;
            bool noRecoveryGuard = everyPressAccepted && combat.IsKatanaGuarding
                && combat.KatanaGuardPressCount == expectedPresses && view.GuardTwitchCount == expectedTwitches;
            // 最后一次仍处于刚重开的完美窗口：普通来袭应直接完美格挡，而不是只能普通格挡。
            int hpTap = combat.Health.Current;
            int perfectBeforeTap = combat.KatanaPerfectGuardCount;
            combat.TakeHit(6f);
            bool lastTapStillPerfect = combat.Health.Current == hpTap && combat.IsIaiReady && !combat.IsKatanaGuarding
                && combat.KatanaPerfectGuardCount == perfectBeforeTap + 1;
            Round3Expect(guardCancelledNormal && noRecoveryGuard && maxTwitchDegrees > 0.5f && lastTapStillPerfect,
                "太刀右键应取消普攻且无后摇抖刀：每次按下立即计数/抖动/重置完美窗，连续每帧点击均生效");
            Debug.Log(string.Format("[Round3Test] E katanaGuardTap: guardCancelledNormal={0} presses={1}->{2} (expect{3}) twitches={4}->{5} (expect{6}) rapidTaps={7} in {8:F3}s maxTwitchOffset={9:F2}deg everyPressAccepted={10} lastTapStillPerfect={11}",
                guardCancelledNormal, pressesBefore, combat.KatanaGuardPressCount, expectedPresses,
                twitchesBefore, view.GuardTwitchCount, expectedTwitches, 1 + rapidTaps, tapsElapsed,
                maxTwitchDegrees, everyPressAccepted, lastTapStillPerfect));
            _boot.SelectWeapon(WeaponType.KnightSword);
            combat.TestClearWeaponBuffs();
            yield return Round3WaitIdle(combat);

            // ---------- F. 蓄力条位置：条底边在头顶上方12px；正常取消蓄力 ----------
            Round3Prepare(dummy, dummyHome, attackPos);
            yield return null;
            yield return new WaitForEndOfFrame();
            float gapPixels = HudDebug.ChargeBarTopAboveActorPixels - HudDebug.ChargeBarHeight - HudDebug.ActorHalfHeightPixels;
            bool constantsOk = Mathf.Abs(gapPixels - 12f) < 1e-4f && Mathf.Abs(HudDebug.ChargeBarTopAboveActorPixels - 34f) < 1e-4f;
            bool chargeStarted = combat.TestBeginHeavyCharge();
            yield return null;
            yield return null;
            bool barVisible = _boot.Hud.ChargeBarVisible;
            Vector2 actual = _boot.Hud.ChargeBarAnchoredPosition;
            float scale = Screen.height / UIRoot.DesignHeight;
            Vector3 sp = Camera.main.WorldToScreenPoint(_player.transform.position
                + Vector3.up * (HudDebug.ChargeBarTopAboveActorPixels / PixelArt.PPU));
            float cx = sp.x / scale;
            float cy = (Screen.height - sp.y) / scale;
            Vector2 expected = new Vector2(cx - HudDebug.ChargeBarWidth * 0.5f, -cy);
            bool barPositionOk = barVisible && Mathf.Abs(actual.x - expected.x) < 0.08f && Mathf.Abs(actual.y - expected.y) < 0.08f;
            Debug.Log(string.Format("[Round3Test] F chargeBar topAboveActor={0:F1}px height={1:F1}px bottomAboveActor={2:F1}px actorTop=16px gap={3:F1}px | visibleWhileCharging={4} anchored={5} expected={6} ok={7}",
                HudDebug.ChargeBarTopAboveActorPixels, HudDebug.ChargeBarHeight,
                HudDebug.ChargeBarTopAboveActorPixels - HudDebug.ChargeBarHeight, gapPixels,
                barVisible, actual.ToString("F2"), expected.ToString("F2"), barPositionOk));
            Shot("43_charge_bar_12px_above_head");
            yield return null;
            // 普攻立即取消蓄力，不放出任何重击
            int hpF = dummy.Health.Current;
            bool wasCharging = combat.IsCharging;
            float tF = Time.time;
            combat.TestNormalAttack();
            bool normalCancelledCharge = wasCharging && !combat.IsCharging && combat.IsNormalAttacking && combat.ChargeRatio == 0f;
            yield return null;
            bool barHiddenAfterCancel = !_boot.Hud.ChargeBarVisible;
            while (combat.IsNormalAttacking && Time.time - tF < 2f) yield return null;
            int dropF = hpF - dummy.Health.Current;
            Round3Expect(constantsOk && chargeStarted && barPositionOk && normalCancelledCharge && barHiddenAfterCancel && dropF == normalHit,
                "蓄力条应在头顶上方12px并随角色位置正确锚定；普攻应取消蓄力且只造成普攻击伤害");
            Debug.Log(string.Format("[Round3Test] F chargeCancel normalCancelledCharge={0} barHidden={1} dealt={2} expectedOnlyNormal={3}",
                normalCancelledCharge, barHiddenAfterCancel, dropF, normalHit));
            yield return Round3WaitIdle(combat);
            dummy.transform.position = dummyHome;
            dummy.Health.Configure(dummy.Health.Max, true);
            Round2Place(_player, rb, playerHome);
            _boot.SelectWeapon(WeaponType.KnightSword);
            yield return null;
            Debug.Log("[Round3Test] done failures=" + _round3Failures);
        }
    }
}
