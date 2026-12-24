// AutoTestRunner.FootstepFocus.cs
// 第十一轮专项轻量验收（-footsteptest）：只检查本轮重制的 5 个脚步素材能否加载、时长在收紧后的范围内，以及 PlayFootstep 确实会发声。
using System.Collections;
using UnityEngine;

namespace Kitbash
{
    public partial class AutoTestRunner
    {
        private IEnumerator RunFootstepFocus()
        {
            yield return new WaitForSecondsRealtime(0.4f);
            int failures = 0;
            bool clipsOk = true;
            string lengths = string.Empty;
            for (int i = 0; i < 5; i++)
            {
                var clip = Resources.Load<AudioClip>("Audio/footstep_" + i);
                bool ok = clip != null && clip.length > 0.07f && clip.length < 0.20f;
                clipsOk &= ok;
                lengths += (clip != null ? clip.length.ToString("F3") : "null") + (i < 4 ? "/" : "");
                if (!ok) { failures++; Debug.LogError("[FootstepFocus] FAIL footstep_" + i + " length=" + (clip != null ? clip.length.ToString("F3") : "null")); }
            }
            int before = Sfx.Instance != null ? Sfx.Instance.GetPlayCount("footstep") : 0;
            for (int i = 0; i < 5; i++) Sfx.PlayFootstep();
            yield return null;
            int after = Sfx.Instance != null ? Sfx.Instance.GetPlayCount("footstep") : 0;
            bool playedOk = after == before + 5;
            if (!playedOk) { failures++; Debug.LogError("[FootstepFocus] FAIL PlayFootstep should play 5 clips, delta=" + (after - before)); }
            bool volumeOk = Mathf.Abs(Sfx.FootstepVolume - 0.375f) < 1e-5f;
            if (!volumeOk) { failures++; Debug.LogError("[FootstepFocus] FAIL FootstepVolume should be 0.375 (previous 0.5 reduced by a quarter), got " + Sfx.FootstepVolume); }
            Debug.Log("[FootstepFocus] clips=" + clipsOk + " lengths=" + lengths + " playedDelta=" + (after - before) + " playedOk=" + playedOk + " footstepVolume=" + Sfx.FootstepVolume);
            Debug.Log("[FootstepFocus] done failures=" + failures);
            yield return new WaitForSecondsRealtime(0.25f);
            Application.Quit();
        }
    }
}
