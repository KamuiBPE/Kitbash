// CombatWarnings.cs
// 作用：第六轮反馈 #8 / #16 的小怪攻击预警——扇形（近战）、圆形（炸弹/范围）、瞄准线（远程）。
// 技巧：预警形状的半径与真正结算伤害用的半径完全一致；内填充按前摇时长从内向外扩张到与边框重合。
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>小怪攻击预警的工厂。</summary>
    public static class CombatWarnings
    {
        /// <summary>预警贴图半径对应的世界单位（64px 贴图里圆半径 30.5px，PPU 32）。</summary>
        public const float SpriteRadius = 30.5f / 32f;

        /// <summary>扇形预警：外框 + 从内向外长的红色扇形。派生的节点到 duration 自动销毁。</summary>
        public static SectorWarning Sector(Vector2 origin, Vector2 direction, float radius, float arcDeg,
            float duration, Color color)
        {
            var go = new GameObject("SectorWarning");
            go.transform.position = origin;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            var warning = go.AddComponent<SectorWarning>();
            warning.Init(radius, arcDeg, duration, color);
            return warning;
        }

        /// <summary>圆形预警：外圈 = 实际爆炸半径，内部红色圆随倒计时长大。</summary>
        public static CircleWarning Circle(Vector2 position, float radius, float duration, Color color)
        {
            var go = new GameObject("CircleWarning");
            go.transform.position = position;
            var warning = go.AddComponent<CircleWarning>();
            warning.Init(radius, duration, color);
            return warning;
        }

        /// <summary>瞄准线：从怪物指向目标（每帧跟踪），持续到射击那一刻。</summary>
        public static AimLineWarning AimLine(Transform source, Transform target, float duration, Color color)
        {
            var go = new GameObject("AimLineWarning");
            var warning = go.AddComponent<AimLineWarning>();
            warning.Init(source, target, duration, color);
            return warning;
        }
    }

    /// <summary>扇形预警。</summary>
    public class SectorWarning : MonoBehaviour
    {
        private SpriteRenderer _outline;
        private SpriteRenderer _fill;
        private float _duration;
        private float _elapsed;
        private float _scale;

        public void Init(float radius, float arcDeg, float duration, Color color)
        {
            _duration = Mathf.Max(0.05f, duration);
            _scale = radius / CombatWarnings.SpriteRadius;

            var outlineGo = new GameObject("Outline");
            outlineGo.transform.SetParent(transform, false);
            _outline = outlineGo.AddComponent<SpriteRenderer>();
            _outline.sprite = PixelArt.SectorSprite(arcDeg, true);
            _outline.color = new Color(color.r, color.g, color.b, 0.85f);
            _outline.sortingOrder = 21;
            outlineGo.transform.localScale = new Vector3(_scale, _scale, 1f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(transform, false);
            _fill = fillGo.AddComponent<SpriteRenderer>();
            _fill.sprite = PixelArt.SectorSprite(arcDeg, false);
            _fill.color = new Color(color.r, color.g, color.b, 0.32f);
            _fill.sortingOrder = 20;
            fillGo.transform.localScale = new Vector3(_scale * 0.05f, _scale * 0.05f, 1f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            // 内扇形随前摇从内向外扩张，挥出的那一刻正好与边框重合
            float s = _scale * Mathf.Lerp(0.05f, 1f, t);
            if (_fill != null) _fill.transform.localScale = new Vector3(s, s, 1f);
            if (_elapsed >= _duration) Destroy(gameObject);
        }
    }

    /// <summary>圆形预警（炸弹、范围爆炸）。</summary>
    public class CircleWarning : MonoBehaviour
    {
        private SpriteRenderer _outline;
        private SpriteRenderer _fill;
        private float _duration;
        private float _elapsed;
        private float _scale;

        public void Init(float radius, float duration, Color color)
        {
            _duration = Mathf.Max(0.05f, duration);
            _scale = radius / CombatWarnings.SpriteRadius;

            var outlineGo = new GameObject("Outline");
            outlineGo.transform.SetParent(transform, false);
            _outline = outlineGo.AddComponent<SpriteRenderer>();
            _outline.sprite = PixelArt.CircleSprite(true);
            _outline.color = new Color(color.r, color.g, color.b, 0.9f);
            _outline.sortingOrder = 21;
            outlineGo.transform.localScale = new Vector3(_scale, _scale, 1f);

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(transform, false);
            _fill = fillGo.AddComponent<SpriteRenderer>();
            _fill.sprite = PixelArt.CircleSprite(false);
            _fill.color = new Color(color.r, color.g, color.b, 0.28f);
            _fill.sortingOrder = 20;
            fillGo.transform.localScale = new Vector3(_scale * 0.05f, _scale * 0.05f, 1f);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            float s = _scale * Mathf.Lerp(0.05f, 1f, t);
            if (_fill != null) _fill.transform.localScale = new Vector3(s, s, 1f);
            if (_elapsed >= _duration) Destroy(gameObject);
        }
    }

    /// <summary>远程瞄准线：每帧跟踪目标，射击时由射手销毁。</summary>
    public class AimLineWarning : MonoBehaviour
    {
        private Transform _source;
        private Transform _target;
        private SpriteRenderer _fill;
        private SpriteRenderer _marker;
        private float _duration;
        private float _elapsed;
        private Color _color;

        public void Init(Transform source, Transform target, float duration, Color color)
        {
            _source = source;
            _target = target;
            _duration = Mathf.Max(0.05f, duration);
            _color = color;

            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(transform, false);
            _fill = fillGo.AddComponent<SpriteRenderer>();
            _fill.sprite = PixelArt.LineSprite();
            _fill.sortingOrder = 20;

            var markerGo = new GameObject("Marker");
            markerGo.transform.position = target != null ? target.position : (Vector3)Vector2.zero;
            _marker = markerGo.AddComponent<SpriteRenderer>();
            _marker.sprite = PixelArt.RingSprite();
            _marker.color = new Color(color.r, color.g, color.b, 0.4f);
            _marker.sortingOrder = 20;
            markerGo.transform.localScale = Vector3.one * 0.9f;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / _duration);
            if (_source != null && _target != null)
            {
                Vector2 a = _source.position;
                Vector2 b = _target.position;
                Vector2 d = b - a;
                float len = Mathf.Max(0.01f, d.magnitude);
                transform.position = (a + b) * 0.5f;
                transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                transform.localScale = new Vector3(len, 0.55f, 1f);
                if (_marker != null) _marker.transform.position = b;
            }
            if (_fill != null)
            {
                _fill.color = new Color(_color.r, _color.g, _color.b, Mathf.Lerp(0.16f, 0.5f, t));
            }
            if (_marker != null)
            {
                _marker.color = new Color(_color.r, _color.g, _color.b, Mathf.Lerp(0.35f, 0.85f, t));
            }
            if (_elapsed >= _duration)
            {
                if (_marker != null) Destroy(_marker.gameObject);
                Destroy(gameObject);
            }
        }

        private void OnDestroy()
        {
            if (_marker != null) Destroy(_marker.gameObject);
        }
    }
}
