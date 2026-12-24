// FollowCamera.cs
// 作用：相机跟随玩家，并把相机位置吸附到 1/32 世界单位（= 1 个游戏像素）的栅格上。
// 技巧：LateUpdate 里 Round 到像素栅格，配合 Pixel Perfect Camera 的 Pixel Snapping，避免移动时画面出现半像素抖动。
using UnityEngine;

namespace Kitbash
{
    /// <summary>
    /// 像素级跟随相机：只跟随位置，不做平滑；平滑会引入亚像素位移，和像素完美冲突。
    /// </summary>
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public float depth = -10f;

        public static FollowCamera Instance { get; private set; }
        private float _shakeDuration;
        private float _shakeRemaining;
        private float _shakeAmplitudePixels;
        private float _shakeSustainFraction = 0.68f;
        private Vector2 _lastShakeOffsetPixels;

        /// <summary>屏幕震动剩余秒数/是否仍在震（自动化验收用）。</summary>
        public float ShakeRemaining => Mathf.Max(0f, _shakeRemaining);
        public bool IsShaking => _shakeRemaining > 0f;
        /// <summary>当前这一帧按包络衰减后的最大振幅（游戏像素，整像素取整前）。</summary>
        public float CurrentShakeAmplitudePixels
        {
            get
            {
                if (_shakeRemaining <= 0f || _shakeDuration <= 0f) return 0f;
                float progress = Mathf.Clamp01(1f - _shakeRemaining / _shakeDuration);
                return _shakeAmplitudePixels * ShakeEnvelope(progress, _shakeSustainFraction);
            }
        }
        public Vector2 LastShakeOffsetPixels => _lastShakeOffsetPixels;

        private void Awake()
        {
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>
        /// 开始一次有明确总时长的屏幕震动：持续段满幅，后段（默认最后32%）平滑衰减到0。
        /// 振幅以“游戏像素”为单位（PPU=32 的像素网格），最终位移取整像素以保持像素画面锐利。
        /// </summary>
        public static void BeginScreenShake(float duration, float amplitudePixels, float sustainFraction = 0.68f)
        {
            if (Instance == null) return;
            if (duration <= 0f || amplitudePixels <= 0f)
            {
                Instance.FinishShake();
                return;
            }
            Instance._shakeDuration = duration;
            Instance._shakeRemaining = duration;
            Instance._shakeAmplitudePixels = amplitudePixels;
            Instance._shakeSustainFraction = Mathf.Clamp(sustainFraction, 0f, 1f);
            Instance._lastShakeOffsetPixels = Vector2.zero;
        }

        /// <summary>立即收尾（落地时调用）；此前包络已衰减接近0，所以不是突兀截断。</summary>
        public void FinishShake()
        {
            _shakeRemaining = 0f;
            _shakeAmplitudePixels = 0f;
            _lastShakeOffsetPixels = Vector2.zero;
        }

        public static void FinishScreenShake()
        {
            if (Instance != null) Instance.FinishShake();
        }

        private static float ShakeEnvelope(float progress, float sustainFraction)
        {
            if (progress <= sustainFraction) return 1f;
            float t = (progress - sustainFraction) / Mathf.Max(0.0001f, 1f - sustainFraction);
            return Mathf.SmoothStep(1f, 0f, Mathf.Clamp01(t));
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 p = target.position;
            // 吸附到 1/32 单位栅格：PPU=32 时正好是一个游戏像素
            p.x = Mathf.Round(p.x * PixelArt.PPU) / PixelArt.PPU;
            p.y = Mathf.Round(p.y * PixelArt.PPU) / PixelArt.PPU;
            p.z = depth;

            _lastShakeOffsetPixels = Vector2.zero;
            if (_shakeRemaining > 0f)
            {
                _shakeRemaining = Mathf.Max(0f, _shakeRemaining - Time.deltaTime);
                float progress = _shakeDuration > 0f ? Mathf.Clamp01(1f - _shakeRemaining / _shakeDuration) : 1f;
                float amplitude = _shakeAmplitudePixels * ShakeEnvelope(progress, _shakeSustainFraction);
                // 两组不同频率叠加，避免来回规律弹跳；x/y 相位错开，像地面震动的抖动。
                float t = Time.time;
                float ox = Mathf.Sin(t * 63f) * 0.65f + Mathf.Sin(t * 97f + 1.3f) * 0.35f;
                float oy = Mathf.Cos(t * 71f + 0.4f) * 0.65f + Mathf.Sin(t * 89f + 2.1f) * 0.35f;
                float px = Mathf.Round(ox * amplitude);
                float py = Mathf.Round(oy * amplitude);
                _lastShakeOffsetPixels = new Vector2(px, py);
                p.x += px / PixelArt.PPU;
                p.y += py / PixelArt.PPU;
                if (_shakeRemaining <= 0f) _shakeAmplitudePixels = 0f;
            }
            transform.position = p;
        }
    }
}
