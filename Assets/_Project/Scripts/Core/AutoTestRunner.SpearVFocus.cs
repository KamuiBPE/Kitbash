// AutoTestRunner.SpearVFocus.cs
// 第十六轮专项轻量验收（-spearvtest）：只验证长枪戳刺 V 形气浪贴枪尖 16px，并随枪尖实时移动（枪收回时不再被甩远）。
using System.Collections;
using UnityEngine;
using Kitbash.Combat;
using Kitbash.Weapons;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private int _spearVFocusFailures;
        private void Focus16Expect(bool ok, string label) { if (!ok) { _spearVFocusFailures++; Debug.LogError("[SpearVFocus] FAIL " + label); } }

        private IEnumerator RunSpearVFocus()
        {
            _spearVFocusFailures = 0;
            yield return new WaitForSecondsRealtime(0.5f);
            var combat = _boot.Combat;
            _player.SetTestInput(Vector2.zero);
            _boot.SelectWeapon(WeaponType.Spear);
            yield return null;
            yield return null;
            var view = _player.transform.Find("Weapon").GetComponent<WeaponView>();
            combat.SetTestAim((Vector2)_player.transform.position + Vector2.right * 40f);
            bool constantOk = Mathf.Abs(SpearRules.AirWaveGapPixels - 16f) < 1e-5f
                && Mathf.Abs(SpearRules.AirWaveGapWorld - 0.5f) < 1e-5f;

            // ---------- 1) 普攻戳刺：V 在枪尖前 16px，并跟随前刺/收回的枪尖 ----------
            combat.TestNormalAttack();
            // 等到 V 出现（每帧轮询）
            float wait = 0f;
            SpearAirWaveInfo wave = null;
            while (wave == null && wait < 0.8f)
            {
                yield return null;
                wait += Time.unscaledDeltaTime;
                var go = GameObject.Find("SpearAirWave");
                if (go != null) wave = go.GetComponent<SpearAirWaveInfo>();
            }
            yield return new WaitForEndOfFrame();   // 等本帧 WeaponView.Update + SpearAirWaveInfo.LateUpdate 都走完再采样
            bool normalSpawnOk = wave != null && Mathf.Abs(wave.GapPixels - 16f) < 0.02f;
            Vector2 tip1 = view.BladeTipWorldAlong(Vector2.right);
            float curGap1 = wave != null ? wave.CurrentGapPixels : -1f;
            Vector2 anchor1 = wave != null ? wave.CurrentAnchorWorld : Vector2.zero;
            Vector2 tipReported1 = wave != null ? wave.CurrentTipWorld : Vector2.zero;
            bool normalFollowSpawnOk = wave != null && Mathf.Abs(curGap1 - 16f) < 0.05f
                && Vector2.Distance(tipReported1, tip1) < 0.02f
                && Mathf.Abs(anchor1.x - (tip1.x + SpearRules.AirWaveGapWorld)) < 0.05f;
            Shot("round16focus_01_v_spawn");
            yield return null;
            yield return null;
            yield return null;   // 约 0.05s 后：枪身正在收回，V 必须跟着枪尖退回来
            yield return new WaitForEndOfFrame();
            bool aliveLater = wave != null;
            float curGap2 = aliveLater ? wave.CurrentGapPixels : -1f;
            Vector2 anchor2 = aliveLater ? wave.CurrentAnchorWorld : Vector2.zero;
            Vector2 tip2 = view.BladeTipWorldAlong(Vector2.right);
            float anchorBack = anchor1.x - anchor2.x;
            float tipBack = tip1.x - tip2.x;
            bool normalFollowLaterOk = aliveLater && Mathf.Abs(curGap2 - 16f) < 0.05f
                && Vector2.Distance(wave.CurrentTipWorld, tip2) < 0.02f
                && Mathf.Abs(anchor2.x - (tip2.x + SpearRules.AirWaveGapWorld)) < 0.05f
                && anchorBack > 0.08f && Mathf.Abs(anchorBack - tipBack) < 0.05f;
            Shot("round16focus_02_v_following_tip");
            yield return null;
            Debug.Log(string.Format("[SpearVFocus] normal spawnGap={0:F2} curGap1={1:F2} anchor1x={2:F2} tip1x={3:F2} | later curGap2={4:F2} anchor2x={5:F2} tip2x={6:F2} anchorBack={7:F3}u tipBack={8:F3}u alive={9}",
                wave != null ? wave.GapPixels : -1f, curGap1, anchor1.x, tip1.x, curGap2, anchor2.x, tip2.x, anchorBack, tipBack, aliveLater));

            while (combat.IsBusy) yield return null;
            yield return null;
            yield return null;

            // ---------- 2) 右键快速点按重击（中=长枪）：同一套跟随，同样 16px ----------
            combat.SetTestAim((Vector2)_player.transform.position + Vector2.right * 40f);
            combat.TestHeavyTap();
            wait = 0f;
            SpearAirWaveInfo heavyWave = null;
            while (heavyWave == null && wait < 0.8f)
            {
                yield return null;
                wait += Time.unscaledDeltaTime;
                var go = GameObject.Find("SpearAirWave");
                if (go != null) heavyWave = go.GetComponent<SpearAirWaveInfo>();
            }
            yield return new WaitForEndOfFrame();
            Vector2 heavyTip1 = view.BladeTipWorldAlong(Vector2.right);
            Vector2 heavyAnchor1 = heavyWave != null ? heavyWave.CurrentAnchorWorld : Vector2.zero;
            float heavyGap1 = heavyWave != null ? heavyWave.CurrentGapPixels : -1f;
            bool heavySpawnOk = heavyWave != null && Mathf.Abs(heavyGap1 - 16f) < 0.05f
                && Vector2.Distance(heavyWave.CurrentTipWorld, heavyTip1) < 0.02f
                && Mathf.Abs(heavyAnchor1.x - (heavyTip1.x + SpearRules.AirWaveGapWorld)) < 0.05f;
            yield return null;
            yield return null;
            yield return null;
            yield return new WaitForEndOfFrame();
            bool heavyAlive = heavyWave != null;
            float heavyGap2 = heavyAlive ? heavyWave.CurrentGapPixels : -1f;
            Vector2 heavyTip2 = view.BladeTipWorldAlong(Vector2.right);
            Vector2 heavyAnchor2 = heavyAlive ? heavyWave.CurrentAnchorWorld : Vector2.zero;
            bool heavyOk = heavySpawnOk
                && heavyAlive && Mathf.Abs(heavyGap2 - 16f) < 0.05f && Mathf.Abs(heavyAnchor2.x - (heavyTip2.x + SpearRules.AirWaveGapWorld)) < 0.05f
                && (heavyAnchor1.x - heavyAnchor2.x) > 0.05f && Mathf.Abs(heavyAnchor1.x - heavyAnchor2.x - (heavyTip1.x - heavyTip2.x)) < 0.05f;
            Debug.Log(string.Format("[SpearVFocus] heavy gap1={0:F2} gap2={1:F2} anchorBack={2:F3}u tipBack={3:F3}u alive={4} heavyOk={5}",
                heavyGap1, heavyGap2, heavyAnchor1.x - heavyAnchor2.x, heavyTip1.x - heavyTip2.x, heavyAlive, heavyOk));

            // ---------- 3) 第十七轮：戳刺命中判定必须是包住“枪身+枪尖+V气浪”的矩形 ----------
            while (combat.IsBusy) yield return null;
            yield return null;
            yield return null;
            _boot.SelectWeapon(WeaponType.Spear);
            yield return null;
            yield return null;
            combat = _boot.Combat;
            _player.SetTestInput(Vector2.zero);
            Vector2 p0 = (Vector2)_player.transform.position;
            combat.SetTestAim(p0 + Vector2.right * 40f);
            yield return null;
            // 普攻戳刺命中瞬间（前刺 0.9u 到最前）的枪尖：与气浪生成/跟随用同一公式。
            Vector2 tipPeak = p0 + new Vector2(10f / 32f, -3f / 32f) + Vector2.right * (0.9f + WeaponView.BladeLength);
            SpearRules.ThrustHitRect(tipPeak, Vector2.right, out Vector2 rectOrigin, out Vector2 rectDir, out float rectLen, out float rectWidth);
            bool rectNumbersOk = Mathf.Abs(SpearRules.ThrustHitLengthPixels - 109f) < 1e-4f
                && Mathf.Abs(SpearRules.ThrustHitWidthPixels - 26f) < 1e-4f
                && Mathf.Abs(rectLen - 109f / 32f) < 1e-4f && Mathf.Abs(rectWidth - 26f / 32f) < 1e-4f
                && Mathf.Abs(rectOrigin.x - (tipPeak.x - 61f / 32f)) < 1e-4f && Mathf.Abs(rectOrigin.y - tipPeak.y) < 1e-4f;
            var dFront = Round6Dummy(new Vector3(rectOrigin.x + rectLen - 0.25f, tipPeak.y, 0f));          // 矩形前端内侧（V 气浪最前缘里 8px，留出逐帧前刺误差）
            var dTop = Round6Dummy(new Vector3(rectOrigin.x + 1.5f, tipPeak.y + rectWidth * 0.5f - 0.02f, 0f));   // 宽度上边界内侧（V 气浪上端里）
            var dBeyondFront = Round6Dummy(new Vector3(rectOrigin.x + rectLen + 0.25f, tipPeak.y, 0f));  // 超过 V 气浪最前端 8px
            var dWide = Round6Dummy(new Vector3(p0.x + 2.0f, p0.y + 1.0f, 0f));                          // 旧 90° 扇形能打到，但在 V 气浪横向范围外
            var dBehind = Round6Dummy(new Vector3(p0.x + 0.35f, p0.y, 0f));                              // 枪柄尾端之后（含矩形后缘余量之外）
            yield return null;
            yield return null;
            combat.TestNormalAttack();
            float hitWait = 0f;
            while (combat.IsBusy && hitWait < 1.5f) { yield return null; hitWait += Time.unscaledDeltaTime; }
            yield return null;
            int hpFront = dFront.Health.Current, hpTop = dTop.Health.Current;
            int hpBeyondFront = dBeyondFront.Health.Current, hpWide = dWide.Health.Current, hpBehind = dBehind.Health.Current;
            bool hitboxOk = rectNumbersOk
                && hpFront < 500 && hpTop < 500 && hpFront == hpTop
                && hpBeyondFront == 500 && hpWide == 500 && hpBehind == 500;
            Debug.Log(string.Format("[SpearVFocus] hitbox rect={0:F2}x{1:F2}px originX-p={2:F3}u tipPeakX-p={3:F3}u | insideFront hp={4} insideTop hp={5} | beyondFront hp={6} wideOutsideOldSector hp={7} behindTail hp={8} ok={9}",
                SpearRules.ThrustHitLengthPixels, SpearRules.ThrustHitWidthPixels, rectOrigin.x - p0.x, tipPeak.x - p0.x, hpFront, hpTop, hpBeyondFront, hpWide, hpBehind, hitboxOk));
            Object.Destroy(dFront.gameObject); Object.Destroy(dTop.gameObject); Object.Destroy(dBeyondFront.gameObject);
            Object.Destroy(dWide.gameObject); Object.Destroy(dBehind.gameObject);
            yield return null;

            Focus16Expect(constantOk, "V 气浪与枪尖的距离常量应为 16 游戏像素");
            Focus16Expect(normalSpawnOk && normalFollowSpawnOk, "长枪普攻戳刺的 V 气浪生成时应贴在枪尖前 16px");
            Focus16Expect(normalFollowLaterOk, "枪身收回过程中 V 气浪应继续贴在枪尖前 16px（跟随枪尖移动，不再被甩远）");
            Focus16Expect(heavyOk, "长枪右键点按戳刺的 V 气浪同样应 16px 并跟随枪尖");
            Focus16Expect(hitboxOk, "长枪戳刺应使用包住枪身+枪尖+V气浪的矩形判定：前端/上边界内侧命中，超出前端/横向旧扇形区/枪柄尾端后不命中");
            Debug.Log("[SpearVFocus] " + string.Format("constant16={0} normalSpawn={1} normalFollowSpawn={2} normalFollowLater={3} heavy={4} hitbox={5}", constantOk, normalSpawnOk, normalFollowSpawnOk, normalFollowLaterOk, heavyOk, hitboxOk));
            Debug.Log("[SpearVFocus] done failures=" + _spearVFocusFailures);
        }

    }
}
