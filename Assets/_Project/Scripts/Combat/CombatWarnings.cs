// CombatWarnings.cs
// 作用：小怪攻击预警——扇形（近战）、圆形（炸弹/范围）、矩形（远程弹道，第七轮 #7）。
// 技巧：预警形状的半径/长度与真正结算伤害用的数值完全一致；内填充按前摇时长从无到最深。
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>小怪攻击预警的工厂。</summary>
    public static class CombatWarnings
    {
        /// <summary>预警贴图半径对应的世界单位（64px 贴图里圆半径 30.5px，PPU 32）。</summary>
        public const float SpriteRadius = 30.5f / 32f;

        /// <summary>扇形预警：外框 + 从内向外长的红色扇形。节点到 duration 自动销毁。</summary>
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

        /// <summary>
        /// 固定方向矩形预警（Boss 弹幕用）：两条红色平行线夹住 length × width 的攻击道，
        /// 中间红色滤镜由浅到最深，到最深时射出弹道。
        /// </summary>
        public static RectWarning RectDirection(Vector2 origin, Vector2 direction, float length, float width,
            float duration, Color color)
        {
            var go = new GameObject("RectWarning");
            var warning = go.AddComponent<RectWarning>();
            warning.Init(origin, direction, null, null, length, width, duration, color);
            return warning;
        }

        /// <summary>
        /// 跟踪型矩形预警（弓箭手用）：方向每帧指向 target，长度/宽度不变。
        /// </summary>
        public static RectWarning RectTrack(Transform source, Transform target, float length, float width,
            float duration, Color color)
        {
            var go = new GameObject("RectWarning");
            var warning = go.AddComponent<RectWarning>();
            warning.Init(Vector2.zero, Vector2.right, source, target, length, width, duration, color);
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

    /// <summary>
    /// 矩形远程预警（第七轮 #7）：两条红色平行线夹住攻击道，中间红色滤镜逐渐变深。
    /// 长度默认 10 单位（320px）、宽度 1 单位（32px），和作者给的 320×32 一致。
    /// </summary>
    public class RectWarning : MonoBehaviour
    {
        private const float LineThickness = 0.12f;

        private Transform _source;
        private Transform _target;
        private Vector2 _origin;
        private Vector2 _direction;
        private SpriteRenderer _fill;
        private float _length;
        private float _duration;
        private float _elapsed;
        private Color _color;

        public void Init(Vector2 origin, Vector2 direction, Transform source, Transform target,
            float length, float width, float duration, Color color)
        {
            _origin = origin;
            _direction = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            _source = source;
            _target = target;
            _length = Mathf.Max(0.5f, length);
            _duration = Mathf.Max(0.05f, duration);
            _color = color;

            var square = PixelArt.WhiteSquareSprite();

            // 中间红色滤镜（填充）：从起点向前铺 length，宽度 = width
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(transform, false);
            fillGo.transform.localPosition = new Vector3(_length * 0.5f, 0f, 0f);
            fillGo.transform.localScale = new Vector3(_length, width, 1f);
            _fill = fillGo.AddComponent<SpriteRenderer>();
            _fill.sprite = square;
            _fill.color = new Color(color.r, color.g, color.b, 0.04f);
            _fill.sortingOrder = 20;

            // 上下两条红色平行线
            for (int i = -1; i <= 1; i += 2)
            {
                var lineGo = new GameObject("Line" + i);
                lineGo.transform.SetParent(transform, false);
                lineGo.transform.localPosition = new Vector3(_length * 0.5f, i * (width * 0.5f - LineThickness * 0.5f), 0f);
                lineGo.transform.localScale = new Vector3(_length, LineThickness, 1f);
                var lineSr = lineGo.AddComponent<SpriteRenderer>();
                lineSr.sprite = square;
                lineSr.color = new Color(color.r, color.g, color.b, 0.9f);
                lineSr.sortingOrder = 21;
            }

            transform.position = origin;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;

            // 跟踪型：每帧更新起点和朝向
            if (_source != null && _target != null)
            {
                Vector2 d = (Vector2)_target.position - (Vector2)_source.position;
                if (d.sqrMagnitude > 0.0001f) _direction = d.normalized;
                _origin = _source.position;
            }
            transform.position = _origin;
            transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(_direction.y, _direction.x) * Mathf.Rad2Deg);

            float t = Mathf.Clamp01(_elapsed / _duration);
            if (_fill != null)
            {
                // 红色滤镜由浅到最深；到最深的同一帧射手出箭
                _fill.color = new Color(_color.r, _color.g, _color.b, Mathf.Lerp(0.04f, 0.55f, t));
            }

            if (_elapsed >= _duration) Destroy(gameObject);
        }
    }
}
