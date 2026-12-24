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

        // ---------------- 长枪：戳刺空气V浪 ----------------

        private static Sprite _spearAirWaveSprite;

        /// <summary>
        /// 长枪快速前刺时枪尖前方的小型 V 形气浪：尖端朝外（+X 对齐鼠标方向），白芯、浅冰蓝外缘、淡灰蓝投影。
        /// 精灵 pivot 放在最靠后的边缘；调用方把 transform 放在「枪尖 + 方向×16px」。
        /// 传入 currentTipWorld 时气浪在存活期间每帧跟随枪尖（枪身前刺/收回都保持 16px），不再被收回的枪甩在远处。
        /// </summary>
        public static GameObject SpearAirWave(Vector2 spearTipWorld, Vector2 direction, float duration = SpearRules.AirWaveDuration,
            System.Func<Vector2> currentTipWorld = null)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            if (_spearAirWaveSprite == null) _spearAirWaveSprite = BuildSpearAirWaveSprite();
            var go = new GameObject("SpearAirWave");
            go.transform.position = spearTipWorld + dir * SpearRules.AirWaveGapWorld;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = _spearAirWaveSprite;
            sr.color = Color.white;
            sr.sortingOrder = 21;
            var info = go.AddComponent<SpearAirWaveInfo>();
            info.SpearTipWorld = spearTipWorld;
            info.AnchorWorld = go.transform.position;
            info.Direction = dir;
            info.CurrentTipWorld = spearTipWorld;
            info.CurrentAnchorWorld = go.transform.position;
            info.CurrentTipProvider = currentTipWorld;
            FadeAndDestroy(go, sr, Mathf.Max(0.05f, duration));
            return go;
        }

        private static Sprite BuildSpearAirWaveSprite()
        {
            const int w = 32, h = 24;
            const float bx = 2.5f, topY = 21.0f, bottomY = 3.0f, ax = 29.0f, ay = 12.0f;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 shadow = new Color32(117, 158, 190, 205);
            Color32 steelBlue = new Color32(173, 217, 242, 245);
            Color32 nearWhite = new Color32(224, 242, 253, 255);
            Color32 white = new Color32(255, 255, 255, 255);
            return PixelArt.MakeSprite(w, h, (x, y) =>
            {
                float px = x + 0.5f, py = y + 0.5f;
                float dt = DistanceToSegment(px, py, bx, bottomY, ax, ay);
                float db = DistanceToSegment(px, py, bx, topY, ax, ay);
                float d = Mathf.Min(dt, db);
                // 先画最上层主笔画，再在它之外铺稍向左下错开的灰蓝投影；顺序不能反，否则投影会盖住白芯。
                if (d > 2.55f)
                {
                    float ds = Mathf.Min(DistanceToSegment(px, py, bx - 1f, bottomY - 1f, ax - 1f, ay - 1f),
                                         DistanceToSegment(px, py, bx - 1f, topY - 1f, ax - 1f, ay - 1f));
                    return ds <= 3.15f ? shadow : clear;
                }
                if (d > 1.75f) return steelBlue;
                // 下半笔画（屏幕 y 小）用很浅的冰蓝作暗面，上半笔画保持洁白：白为主、浅蓝灰为辅。
                if (dt < db) return d > 1.25f ? steelBlue : nearWhite;
                return d > 1.25f ? nearWhite : white;
            }, new Vector2(0.5f / w, 0.5f));
        }

        private static float DistanceToSegment(float px, float py, float ax, float ay, float bx, float by)
        {
            float vx = bx - ax, vy = by - ay;
            float wx = px - ax, wy = py - ay;
            float t = Mathf.Clamp01((wx * vx + wy * vy) / Mathf.Max(0.0001f, vx * vx + vy * vy));
            float dx = px - (ax + vx * t), dy = py - (ay + vy * t);
            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // ---------------- 太刀：顺序刀光 ----------------

        private static readonly Sprite[] KatanaSlashCache = new Sprite[4];
        private static readonly float[] KatanaSlashArcs = { 132f, 142f, 120f, 160f };
        private static readonly float[] KatanaSlashAngles = { 55f, -55f, 32f, -8f };

        /// <summary>
        /// 太刀的一道月牙刀光。variant 0..3 对应四连斩由快到慢、逐渐收束到正前方的四刀；
        /// 每次调用只生成一道，由太刀 E 的每一段在刀身伸到最前时依次调用，而不是按键时一次全出。
        /// 刀光贴图是运行时生成的冷蓝高光，100% 像素硬边，最后和同一条 FadeRunner 一起淡出。
        /// </summary>
        public static void KatanaSlash(Vector2 origin, Vector2 direction, int variant, float radius, float duration)
        {
            variant = ((variant % KatanaSlashCache.Length) + KatanaSlashCache.Length) % KatanaSlashCache.Length;
            SpawnKatanaSlash("KatanaSlash_" + variant, origin, direction, variant, radius, duration);
        }

        private static void SpawnKatanaSlash(string objectName, Vector2 origin, Vector2 direction, int variant, float radius, float duration)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            if (KatanaSlashCache[variant] == null) KatanaSlashCache[variant] = BuildKatanaSlashSprite(variant);

            var go = new GameObject(objectName);
            go.transform.position = origin;
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + KatanaSlashAngles[variant]);
            // 贴图中弧线中段半径约 27px；换算后世界半径就是调用方给的 radius。
            go.transform.localScale = Vector3.one * (radius * 32f / 27f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = KatanaSlashCache[variant];
            sr.color = Color.white;
            sr.sortingOrder = 20;
            FadeAndDestroy(go, sr, Mathf.Max(0.05f, duration));
        }

        private static Sprite BuildKatanaSlashSprite(int variant)
        {
            bool finisher = variant == 3;
            float sweep = KatanaSlashArcs[variant];
            Color32 clear = new Color32(0, 0, 0, 0);
            return PixelArt.MakeSprite(64, 64, (x, y) =>
            {
                float dx = x - 31.5f;
                float dy = y - 31.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;   // 以本地 +X 为弧线中线
                float half = sweep * 0.5f;
                if (Mathf.Abs(angle) > half) return clear;

                float t = Mathf.Abs(angle) / half;                   // 0=弧线中段，1=两端刀尖
                float curve = 27f - (finisher ? 2.4f : 3.4f) * t * t; // 中段外凸、两端回钩
                float halfWidth = Mathf.Lerp(finisher ? 3.1f : 2.5f, 0.65f, t * t);
                float edge = Mathf.Abs(dist - curve) / halfWidth;
                if (edge > 1f) return clear;
                if (edge < 0.38f) return new Color32(245, 252, 255, 255);   // 白芯
                if (edge < 0.72f) return new Color32(157, 224, 255, 235);   // 冰蓝
                return new Color32(85, 180, 255, 185);                      // 外缘
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>一闪的横向残像：沿整段突进路径拉出一条冷白细线，只做表现，不参与位移或判定。</summary>
        public static void KatanaIaiTrail(Vector2 start, Vector2 end, Vector2 direction, float duration)
        {
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            float length = Mathf.Max(1.2f, Vector2.Distance(start, end) + 1.1f);
            var go = new GameObject("KatanaIaiTrail");
            go.transform.position = start + dir * (length * 0.5f);
            go.transform.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
            go.transform.localScale = new Vector3(length, 0.42f, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.LineSprite();
            sr.color = new Color(0.58f, 0.88f, 1f, 0.82f);
            sr.sortingOrder = 18;
            FadeAndDestroy(go, sr, Mathf.Max(0.08f, duration));
            // 收势的月牙比普通 E 刀光更窄、更亮，让一闪和四连斩看得出区别。
            SpawnKatanaSlash("KatanaIaiSlash", end, dir, 3, 2.05f, Mathf.Max(0.1f, duration));
        }

        // ---------------- 太刀E：从刀尖飞出的收束扇形剑气 ----------------

        private static readonly Sprite[] KatanaEWaveCache = new Sprite[4];

        /// <summary>
        /// 第四轮太刀 E 剑气：在每一拍开始时从静止刀尖生成，沿锁定朝向前飞，同时从最终大小的1/2连续长大到正常大小。
        /// 终点时外凸顶点恰好到达角色为中心的 ERadius(=6世界单位) 处；四道各自只占朝向±(yaw+sweep/2)≤44.5°，
        /// 合起来是一把整体朝鼠标的90°扇。到达后短暂淡出，在同一拍结束前消失，下一道再从刀尖出发。
        /// </summary>
        public static KatanaEWaveProjectile KatanaEWave(Vector2 bladeTipRest, Vector2 actorOrigin, Vector2 direction,
            int variant, float finalRadius)
        {
            variant = ((variant % 4) + 4) % 4;
            Vector2 dir = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector2.right;
            if (KatanaEWaveCache[variant] == null) KatanaEWaveCache[variant] = BuildKatanaEWaveSprite(variant);

            var go = new GameObject("KatanaSlash_" + variant);
            // 新月是向前凸的形状：把它的中心放在刀尖后方“半尺寸×后缘系数”的位置，让两翼回钩端从刀尖起步，而不是在刀前方凭空出现。
            Vector2 startCenter = bladeTipRest - dir * (finalRadius * KatanaRules.EProjectileStartScale * KatanaRules.EProjectileRearExtentFactor);
            go.transform.position = startCenter;
            go.transform.rotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg + KatanaRules.EWaveYawOffsets[variant]);
            go.transform.localScale = Vector3.one * (finalRadius * KatanaRules.EProjectileStartScale * 32f / 27f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = KatanaEWaveCache[variant];
            sr.color = Color.white;
            sr.sortingOrder = 20;

            Vector2 endCenter = actorOrigin + dir * (KatanaRules.ERadius - finalRadius);
            var wave = go.AddComponent<KatanaEWaveProjectile>();
            wave.Init(sr, dir, startCenter, endCenter, finalRadius, KatanaRules.EProjectileFlightTime, KatanaRules.EProjectileLifetime);
            return wave;
        }

        private static Sprite BuildKatanaEWaveSprite(int variant)
        {
            bool finisher = variant == 3;
            float sweep = KatanaRules.EWaveSweepDegrees[variant];
            Color32 clear = new Color32(0, 0, 0, 0);
            return PixelArt.MakeSprite(64, 64, (x, y) =>
            {
                float dx = x - 31.5f;
                float dy = y - 31.5f;
                float dist = Mathf.Sqrt(dx * dx + dy * dy);
                float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;   // 本地+X为每道剑气的朝向中心
                float half = sweep * 0.5f;
                if (Mathf.Abs(angle) > half) return clear;

                float t = Mathf.Abs(angle) / half;                   // 0=中段，1=两端刀尖
                float curve = 27f - (finisher ? 2.4f : 3.4f) * t * t;
                float halfWidth = Mathf.Lerp(finisher ? 3.1f : 2.5f, 0.65f, t * t);
                float edge = Mathf.Abs(dist - curve) / halfWidth;
                if (edge > 1f) return clear;
                if (edge < 0.38f) return new Color32(248, 253, 255, 255);
                if (edge < 0.72f) return new Color32(164, 228, 255, 238);
                return new Color32(86, 181, 255, 190);
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Q 释放光环相对原尺寸的倍率。</summary>
        public const float QBuffRingScale = 1.3f;

        /// <summary>环形提示（技能开启）。sizeScale 只由 Q 传入1.3；治疗、格挡等其他提示保持原大小。</summary>
        public static void Ring(Vector2 position, Color color, float sizeScale = 1f)
        {
            var go = new GameObject("Ring");
            go.transform.position = position;
            go.transform.localScale = Vector3.one * Mathf.Max(0.01f, sizeScale);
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

    /// <summary>太刀E单道剑气的飞行/成长/淡出表现；公开只读状态供自动化验收飞行轨迹与大小变化。</summary>
    public class KatanaEWaveProjectile : MonoBehaviour
    {
        private SpriteRenderer _sr;
        private Vector2 _direction;
        private Vector2 _startCenter;
        private Vector2 _endCenter;
        private float _finalRadius;
        private float _flightTime;
        private float _lifetime;
        private float _elapsed;

        public Vector2 Direction => _direction;
        public Vector2 StartCenter => _startCenter;
        public Vector2 EndCenter => _endCenter;
        public Vector2 CurrentCenter => transform.position;
        public Vector2 ApexWorld => (Vector2)transform.position + _direction * CurrentRadius;
        public float FinalRadius => _finalRadius;
        public float StartRadius => _finalRadius * KatanaRules.EProjectileStartScale;
        public float CurrentRadius { get; private set; }
        public float SizeFactor => CurrentRadius / Mathf.Max(0.0001f, _finalRadius);
        public float FlightTime => _flightTime;
        public float Lifetime => _lifetime;
        public float Elapsed => _elapsed;
        public float FlightProgress => Mathf.Clamp01(_elapsed / _flightTime);
        public float LifeProgress => Mathf.Clamp01(_elapsed / _lifetime);
        public float Alpha => _sr != null ? _sr.color.a : 0f;
        public bool HasArrived => _elapsed >= _flightTime;
        public bool IsFading => _elapsed > _flightTime;

        public void Init(SpriteRenderer sr, Vector2 direction, Vector2 startCenter, Vector2 endCenter,
            float finalRadius, float flightTime, float lifetime)
        {
            _sr = sr;
            _direction = direction;
            _startCenter = startCenter;
            _endCenter = endCenter;
            _finalRadius = finalRadius;
            _flightTime = Mathf.Max(0.001f, flightTime);
            _lifetime = Mathf.Max(_flightTime + 0.001f, lifetime);
            _elapsed = 0f;
            CurrentRadius = StartRadius;
            transform.position = startCenter;
            ApplyScale();
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float flight = Mathf.Clamp01(_elapsed / _flightTime);
            // 位置保持匀速前飞；大小用平滑加速从50%长到100%，使到达末端的那一瞬刚好正常大小。
            transform.position = Vector2.Lerp(_startCenter, _endCenter, flight);
            float growth = Mathf.SmoothStep(0f, 1f, flight);
            CurrentRadius = _finalRadius * Mathf.Lerp(KatanaRules.EProjectileStartScale, 1f, growth);
            ApplyScale();
            if (_elapsed > _flightTime && _sr != null)
            {
                float fade = Mathf.Clamp01((_elapsed - _flightTime) / Mathf.Max(0.001f, _lifetime - _flightTime));
                Color c = _sr.color;
                c.a = 1f - fade;
                _sr.color = c;
            }
            if (_elapsed >= _lifetime) Destroy(gameObject);
        }

        private void ApplyScale()
        {
            transform.localScale = Vector3.one * (CurrentRadius * 32f / 27f);
        }
    }

    /// <summary>
    /// 长枪V形气浪的生成参数（自动化验收：生成时在枪尖前方16px、+X对齐瞄准方向）。
    /// SpearTipWorld/AnchorWorld/GapPixels 记录生成瞬间的值；CurrentTipWorld/CurrentAnchorWorld/CurrentGapPixels 是每帧跟随后的实时值。
    /// </summary>
    public class SpearAirWaveInfo : MonoBehaviour
    {
        public Vector2 SpearTipWorld { get; set; }
        public Vector2 AnchorWorld { get; set; }
        public Vector2 Direction { get; set; }
        public float GapPixels => Vector2.Dot(AnchorWorld - SpearTipWorld, Direction) * PixelArt.PPU;

        public System.Func<Vector2> CurrentTipProvider { get; set; }
        public Vector2 CurrentTipWorld { get; set; }
        public Vector2 CurrentAnchorWorld { get; set; }
        /// <summary>当前帧气浪后缘锚点与枪尖的实际距离（游戏像素）。</summary>
        public float CurrentGapPixels => Vector2.Dot(CurrentAnchorWorld - CurrentTipWorld, Direction) * PixelArt.PPU;

        // LateUpdate：等 WeaponView.Update 把枪身本帧的前刺/收回位移写完后再贴合枪尖。
        private void LateUpdate()
        {
            if (CurrentTipProvider == null) return;
            Vector2 tip = CurrentTipProvider();
            Vector2 anchor = tip + Direction * SpearRules.AirWaveGapWorld;
            transform.position = new Vector3(anchor.x, anchor.y, transform.position.z);
            CurrentTipWorld = tip;
            CurrentAnchorWorld = anchor;
        }
    }
}
