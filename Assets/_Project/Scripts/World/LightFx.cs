// LightFx.cs
// 作用：第六轮反馈 #13 的暖光滤镜——火把/篝火周围的圆形暖光，范围缓慢忽大忽小（火焰闪烁感）。
// 技巧：只缩放柔光精灵的大小，不改变颜色 alpha → 亮度保持不变；底图本身不加暗角，没光源时场景亮度照常。
using UnityEngine;

namespace Kitbash.World
{
    /// <summary>挂在火把 / 篝火上的暖光滤镜。</summary>
    public class WarmLight : MonoBehaviour
    {
        private Transform _glow;
        private float _baseScale;
        private float _speed;
        private float _phase;
        private float _amp;

        /// <summary>在 parent 位置挂一个暖光。radius 是基础半径（世界单位）。</summary>
        public static WarmLight Attach(Transform parent, float radius, float intensity = 0.20f, float period = 3.2f)
        {
            var go = new GameObject("WarmLight");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = Vector3.zero;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.GlowSprite();
            sr.color = new Color(1f, 0.82f, 0.55f, intensity);
            sr.sortingOrder = 30;

            var light = go.AddComponent<WarmLight>();
            light._glow = go.transform;
            // 柔光贴图 64px @ PPU32 = 直径 2 单位（半径 1），所以缩放系数 = 半径
            light._baseScale = radius;
            light._amp = 0.09f;
            light._speed = Mathf.PI * 2f / Mathf.Max(0.5f, period);
            light._phase = Random.value * Mathf.PI * 2f;
            go.transform.localScale = new Vector3(light._baseScale, light._baseScale, 1f);
            return light;
        }

        private void Update()
        {
            if (_glow == null) return;
            // 缓慢的正弦缩放：只有范围在变，alpha（亮度）不变
            float k = 1f + _amp * Mathf.Sin(Time.time * _speed + _phase);
            _glow.localScale = new Vector3(_baseScale * k, _baseScale * k, 1f);
        }
    }

    /// <summary>篝火逐帧动画（4 帧循环）。</summary>
    public class CampfireAnim : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private float _t;
        private float _fps = 8f;

        public void Init(SpriteRenderer sr, float fps = 8f)
        {
            _sr = sr;
            _fps = fps;
            Apply(0);
        }

        private void Update()
        {
            _t += Time.deltaTime * _fps;
            Apply(Mathf.FloorToInt(_t));
        }

        private void Apply(int frame)
        {
            if (_sr != null) _sr.sprite = PixelArt.CampfireFrame(frame);
        }
    }
}
