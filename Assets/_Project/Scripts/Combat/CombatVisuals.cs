// CombatVisuals.cs
// 作用：M4 的临时攻击表现——扇形斩击、剑气、裂痕、圣剑坠落，全部用程序化贴图 + 淡出。
// 技巧：不引入动画资源，先让攻击“看得见”，M7 再换正式特效。
using System.Collections;
using UnityEngine;

namespace Kitbash.Combat
{
    /// <summary>程序化战斗特效。</summary>
    public static class CombatVisuals
    {
        /// <summary>扇形斩击：生成一个按朝向旋转的弧片并淡出。</summary>
        public static void Slash(Vector2 origin, Vector2 direction, float arcDeg, float radius, Color color)
        {
            var sprite = BuildArcSprite(arcDeg);
            var go = new GameObject("Slash");
            go.transform.position = origin;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            go.transform.localScale = Vector3.one * radius;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = 20;

            FadeAndDestroy(go, sr, 0.18f);
        }

        /// <summary>剑气：一条向前延伸的亮线，短暂存在。</summary>
        public static void Wave(Vector2 origin, Vector2 direction, float length, Color color)
        {
            var go = new GameObject("Wave");
            go.transform.position = origin + direction.normalized * (length * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(length, 0.6f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.LineSprite();
            sr.color = color;
            sr.sortingOrder = 20;

            FadeAndDestroy(go, sr, 0.35f);
        }

        /// <summary>攻击预警：两条红线 + 中间红色滤镜，持续 duration 后自行销毁。</summary>
        public static void Telegraph(Vector2 origin, Vector2 direction, float length, float width, float duration, Color color)
        {
            var go = new GameObject("Telegraph");
            go.transform.position = origin + direction.normalized * (length * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);

            var fill = new GameObject("Fill");
            fill.transform.SetParent(go.transform, false);
            fill.transform.localScale = new Vector3(length, width * 0.85f, 1f);
            var fillSr = fill.AddComponent<SpriteRenderer>();
            fillSr.sprite = PixelArt.LineSprite();
            fillSr.color = new Color(color.r, color.g, color.b, 0.25f);
            fillSr.sortingOrder = 1;

            for (int i = -1; i <= 1; i += 2)
            {
                var edge = new GameObject("Edge" + i);
                edge.transform.SetParent(go.transform, false);
                edge.transform.localPosition = new Vector3(0f, i * width * 0.5f, 0f);
                edge.transform.localScale = new Vector3(length, 0.12f, 1f);
                var edgeSr = edge.AddComponent<SpriteRenderer>();
                edgeSr.sprite = PixelArt.LineSprite();
                edgeSr.color = new Color(color.r, color.g, color.b, 0.9f);
                edgeSr.sortingOrder = 1;
            }

            var runner = go.AddComponent<TelegraphRunner>();
            runner.Init(fillSr, duration);
        }

        /// <summary>地面裂痕：细长条，3 秒后消失。</summary>
        public static void Crack(Vector2 origin, Vector2 direction, float length, Color color)
        {
            var go = new GameObject("Crack");
            go.transform.position = origin + direction.normalized * (length * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(length, 0.5f, 1f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.LineSprite();
            sr.color = color;
            sr.sortingOrder = -20;

            Object.Destroy(go, 3f);
        }

        /// <summary>圣剑坠落：落点处一个下落的剑影。反馈 #6：整体放大 5 倍，让小地图/战斗里都看得清。</summary>
        public static void HolySword(Vector2 position, Color color)
        {
            var go = new GameObject("HolySword");
            go.transform.position = position + new Vector2(0f, 3f);
            go.transform.localScale = Vector3.one * 5f;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.SwordSprite();
            sr.color = color;
            sr.sortingOrder = 25;
            GoDown(go.transform, 0.18f);
        }

        /// <summary>环形提示（技能开启）。</summary>
        public static void Ring(Vector2 position, Color color)
        {
            var go = new GameObject("Ring");
            go.transform.position = position;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.RingSprite();
            sr.color = color;
            sr.sortingOrder = 20;
            FadeAndDestroy(go, sr, 0.35f);
        }

        private static void FadeAndDestroy(GameObject go, SpriteRenderer sr, float duration)
        {
            var runner = go.AddComponent<FadeRunner>();
            runner.Init(sr, duration);
        }

        private static void GoDown(Transform t, float duration)
        {
            var runner = t.gameObject.AddComponent<MoveRunner>();
            runner.Init(t, duration);
        }

        private static Sprite BuildArcSprite(float arcDeg)
        {
            return PixelArt.MakeSprite(64, 64, (x, y) =>
            {
                float dx = x - 32f;
                float dy = y - 32f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                if (dist < 8f || dist > 30f) return new Color32(0, 0, 0, 0);

                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                if (Mathf.Abs(angle) > arcDeg * 0.5f) return new Color32(0, 0, 0, 0);

                byte alpha = (byte)(dist > 26f ? 120 : 220);
                return new Color32(255, 255, 255, alpha);
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>预警条：红色逐渐变亮，到时销毁。</summary>
        private class TelegraphRunner : MonoBehaviour
        {
            private SpriteRenderer _fill;
            private float _duration;
            private float _elapsed;

            public void Init(SpriteRenderer fill, float duration)
            {
                _fill = fill;
                _duration = duration;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _duration);
                if (_fill != null)
                {
                    var c = _fill.color;
                    c.a = Mathf.Lerp(0.15f, 0.6f, t);
                    _fill.color = c;
                }
                if (t >= 1f) Destroy(gameObject);
            }
        }

        /// <summary>淡出并销毁。</summary>
        private class FadeRunner : MonoBehaviour
        {
            private SpriteRenderer _sr;
            private float _duration;
            private float _elapsed;

            public void Init(SpriteRenderer sr, float duration)
            {
                _sr = sr;
                _duration = duration;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _duration);
                var c = _sr.color;
                c.a = 1f - t;
                _sr.color = c;
                if (t >= 1f) Destroy(gameObject);
            }
        }

        /// <summary>下落并淡出。</summary>
        private class MoveRunner : MonoBehaviour
        {
            private Transform _t;
            private float _duration;
            private float _elapsed;
            private Vector3 _start;

            public void Init(Transform t, float duration)
            {
                _t = t;
                _duration = duration;
                _start = t.position;
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / _duration);
                _t.position = _start - new Vector3(0f, 3f * t, 0f);
                if (t >= 1f) Destroy(gameObject);
            }
        }
    }
}

