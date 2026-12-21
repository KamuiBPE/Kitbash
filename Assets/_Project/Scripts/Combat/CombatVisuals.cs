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
        /// <summary>
        /// 扇形斩击：生成一个按朝向旋转的弧片并淡出。
        /// duration 由出招方传入（通常 = 本次挥砍动作时长），让特效和刀光同时结束；
        /// 第九轮反馈 #1：调用时机改为武器挥到一半时（见 PlayerCombat），不再和起手同时出现。
        /// </summary>
        public static void Slash(Vector2 origin, Vector2 direction, float arcDeg, float radius, Color color, float duration = 0.18f)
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

            FadeAndDestroy(go, sr, Mathf.Max(0.05f, duration));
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

        /// <summary>
        /// 地面裂痕（第五轮反馈 #3）：用 CC0 裂痕贴图（Art/FX/crack_0..1）沿攻击方向叠 5 块，
        /// 每块随机旋转/缩放/横向偏移，做出「巨斧砸地、地面被劈开一条裂缝」的效果；停 2.4 秒后淡出。
        /// </summary>
        public static void Crack(Vector2 origin, Vector2 direction, float length, Color color)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            Vector2 side = new Vector2(-dir.y, dir.x);
            float baseAngle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;

            var root = new GameObject("Crack");
            root.transform.position = origin;

            // 第六轮反馈 #20：裂痕贴图换成自绘的 80×32（2.5 单位长的一条裂纹链），
            // 沿攻击方向每 2.1 单位搭接一块即可连成一道
            const float step = 2.1f;
            int count = Mathf.Max(1, Mathf.CeilToInt(length / step));
            var renderers = new SpriteRenderer[count];
            for (int i = 0; i < count; i++)
            {
                float t = count == 1 ? 0.5f : Mathf.Lerp(0.12f, 0.92f, i / (count - 1f));
                Vector2 p = origin + dir * (length * t) + side * Random.Range(-0.08f, 0.08f);

                var seg = new GameObject("Seg" + i);
                seg.transform.SetParent(root.transform, false);
                seg.transform.position = p;
                seg.transform.rotation = Quaternion.Euler(0f, 0f, baseAngle + Random.Range(-4f, 4f));
                seg.transform.localScale = new Vector3(1f, Random.Range(0.9f, 1.1f), 1f);

                var sr = seg.AddComponent<SpriteRenderer>();
                sr.sprite = PixelArt.CrackSprite(i & 1);
                sr.color = color;
                sr.sortingOrder = -21 + (i & 1);
                renderers[i] = sr;
            }

            var fade = root.AddComponent<CrackFadeRunner>();
            fade.Init(renderers, 2.4f, 0.5f);
        }

        /// <summary>
        /// 圣剑拼剑的显示倍率（相对 34px 原图）：第六轮 2 → 1.6；第九轮反馈 #4 再放大到 1.2 倍 = 1.92。
        /// </summary>
        public const float HolySwordDisplayScale = 1.92f;

        /// <summary>
        /// 金色十字的边长（世界单位）。第九轮反馈 #4：变为原本的两倍——原 3.2 → 6.4。
        /// 64px 贴图在 PPU 32 下是 2 单位，所以最终缩放 = 6.4 / 2 = 3.2。
        /// </summary>
        public const float HolySwordCrossSize = 6.4f;

        /// <summary>
        /// 圣剑下落攻击的伤害半径（世界单位）：第九轮反馈 #4 明确为「以圣剑落点为圆心的圆形」，
        /// 直径 = 金色十字的长和宽 = HolySwordCrossSize，所以半径 = 6.4 / 2 = 3.2。
        /// </summary>
        public const float HolySwordDamageRadius = HolySwordCrossSize * 0.5f;

        /// <summary>
        /// 圣剑下落攻击（第五轮反馈 #2）：不再用程序化剑影，改成把作者自绘的 34×34 骑士剑「首/中/后/末」
        /// 拼成一把完整的剑、整把倒转（剑尖朝下）、放大到贴图原大小的 1.92 倍，从上方落到鼠标指针所指的位置。
        /// 剑尖落点 = 鼠标点 = 伤害圆心；落地瞬间在落点画一个金色十字（中心 = 剑尖落点，边长 6.4 = 伤害圆直径 6.4）。
        /// </summary>
        public static void HolySword(Vector2 position, Color color, System.Action onImpact)
        {
            var go = new GameObject("HolySword");
            go.transform.position = position;
            var strike = go.AddComponent<HolySwordStrike>();
            strike.Init(position, color, onImpact);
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

        /// <summary>圣剑下落：拼剑 → 下落 → 落地（结算伤害 + 金十字）→ 插在地上淡出。</summary>
        private class HolySwordStrike : MonoBehaviour
        {
            /// <summary>自绘素材是 34×34 像素。</summary>
            private const float PartSizePx = 34f;

            /// <summary>放大到贴图原大小的 1.92 倍（第六轮 2 → 1.6；第九轮反馈 #4 再 ×1.2）。</summary>
            private const float DisplayScale = HolySwordDisplayScale;

            /// <summary>拼图里剑尖离底边 8 像素（素材留白），扣掉它落点才正好在剑尖上。</summary>
            private const float TipInset = 8f / PixelArt.PPU * DisplayScale;

            /// <summary>
            /// 剑柄底边从落点上方多高开始落（世界单位）。四段全长 4.25×1.92≈8.16，
            /// 底边从 +8 起落时剑尖在 +8.48，始终从屏幕上方画外进场。
            /// </summary>
            private const float FallStart = 8f;
            private const float FallDuration = 0.24f;
            private const float PlantedHold = 0.32f;
            private const float FadeDuration = 0.24f;

            /// <summary>金十字缩放：把 64px（2 单位）的贴图拉到「伤害圆直径」6.4 单位那么大。</summary>
            private const float CrossScale = HolySwordCrossSize / (64f / PixelArt.PPU);

            private Transform _holder;
            private SpriteRenderer[] _parts;
            private Vector2 _target;
            private Color _color;
            private System.Action _onImpact;
            private SpriteRenderer _cross;
            private float _elapsed;
            private bool _landed;

            public void Init(Vector2 target, Color color, System.Action onImpact)
            {
                _target = target;
                _color = color;
                _onImpact = onImpact;
                BuildSword();
            }

            private void BuildSword()
            {
                var holder = new GameObject("Sword").transform;
                holder.SetParent(transform, false);
                holder.localScale = Vector3.one * DisplayScale;
                holder.localPosition = new Vector3(0f, FallStart, 0f);

                // 素材顺序：首(剑尖) / 中 / 后 / 末(柄尾)。整把倒转后剑尖朝下，
                // 所以从下往上摆「首 → 中 → 后 → 末」，每片再 flipY 竖翻。
                string[] keys = { "head", "mid", "rear", "tip" };
                float step = PartSizePx / PixelArt.PPU;
                var list = new System.Collections.Generic.List<SpriteRenderer>();

                for (int i = 0; i < keys.Length; i++)
                {
                    var sprite = PixelArt.LoadArt("Art/Weapons/sword_" + keys[i] + "_34");
                    if (sprite == null) continue;

                    var go = new GameObject("Part_" + keys[i]);
                    go.transform.SetParent(holder, false);
                    go.transform.localPosition = new Vector3(0f, step * (i + 0.5f), 0f);

                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = sprite;
                    sr.flipY = true;
                    sr.color = _color;
                    sr.sortingOrder = 25;
                    list.Add(sr);
                }

                if (list.Count == 0)
                {
                    // 素材缺失兜底：至少有个剑影，不影响判定
                    var go = new GameObject("FallbackSword");
                    go.transform.SetParent(holder, false);
                    go.transform.localPosition = new Vector3(0f, 1f, 0f);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = PixelArt.SwordSprite();
                    sr.color = _color;
                    sr.sortingOrder = 25;
                    list.Add(sr);
                }

                _holder = holder;
                _parts = list.ToArray();
            }

            private void Update()
            {
                if (!_landed)
                {
                    _elapsed += Time.deltaTime;
                    float t = Mathf.Clamp01(_elapsed / FallDuration);
                    // 越落越快，像自由落体
                    _holder.localPosition = new Vector3(0f, Mathf.Lerp(FallStart, -TipInset, t * t), 0f);
                    if (t < 1f) return;
                    Land();
                    return;
                }

                _elapsed += Time.deltaTime;

                if (_cross != null)
                {
                    float pop = Mathf.Clamp01(_elapsed / 0.09f);
                    float scale = Mathf.Lerp(0.55f, 1f, pop) * CrossScale;
                    _cross.transform.localScale = Vector3.one * scale;
                    float alpha = 1f - Mathf.Clamp01((_elapsed - 0.16f) / 0.34f);
                    _cross.color = new Color(1f, 1f, 1f, alpha);
                    if (alpha <= 0f)
                    {
                        Destroy(_cross.gameObject);
                        _cross = null;
                    }
                }

                if (_elapsed < PlantedHold) return;
                float k = Mathf.Clamp01((_elapsed - PlantedHold) / FadeDuration);
                for (int i = 0; i < _parts.Length; i++)
                {
                    var c = _parts[i].color;
                    c.a = 1f - k;
                    _parts[i].color = c;
                }
                if (k >= 1f) Destroy(gameObject);
            }

            private void Land()
            {
                _landed = true;
                _elapsed = 0f;
                _holder.localPosition = new Vector3(0f, -TipInset, 0f);

                var go = new GameObject("GoldCross");
                go.transform.SetParent(transform, false);
                go.transform.position = _target;
                go.transform.localScale = Vector3.one * (CrossScale * 0.55f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelArt.GoldCrossSprite();
                sr.color = Color.white;
                sr.sortingOrder = 26;
                _cross = sr;

                // 自检：拼图里剑尖在底边上方 8px（素材留白），加完 TipInset 后应正好落在 _target 上
                Vector3 tip = _holder.TransformPoint(new Vector3(0f, 8f / PixelArt.PPU, 0f));
                Debug.Log(string.Format("[HolySword] target=({0:F2},{1:F2}) tip=({2:F2},{3:F2})",
                    _target.x, _target.y, tip.x, tip.y));

                if (_onImpact != null) _onImpact();
            }
        }

        /// <summary>裂痕：先停 hold 秒，再用 fade 秒淡出。</summary>
        private class CrackFadeRunner : MonoBehaviour
        {
            private SpriteRenderer[] _parts;
            private float _hold;
            private float _fade;
            private float _elapsed;

            public void Init(SpriteRenderer[] parts, float hold, float fade)
            {
                _parts = parts;
                _hold = hold;
                _fade = Mathf.Max(0.01f, fade);
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                if (_elapsed <= _hold) return;
                float k = Mathf.Clamp01((_elapsed - _hold) / _fade);
                for (int i = 0; i < _parts.Length; i++)
                {
                    if (_parts[i] == null) continue;
                    var c = _parts[i].color;
                    c.a = 1f - k;
                    _parts[i].color = c;
                }
                if (k >= 1f) Destroy(gameObject);
            }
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
