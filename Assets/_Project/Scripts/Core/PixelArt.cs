// PixelArt.cs
// 作用：像素素材的统一出口。地面/墙体/四种小怪优先加载 Resources/Art 下的 CC0 真实素材（见 Art/DCSS_TILESET_LICENSE.md），
//       其余（主角、Boss、宝石、锁、特效等）仍由代码生成占位图，保证缺素材时也能跑。
// 技巧：Texture2D + Sprite.Create，固定 PPU 32、Point 过滤、FullRect 网格，与全局像素密度保持一致。
using UnityEngine;

namespace Kitbash
{
    /// <summary>
    /// 像素贴图工厂：先走 Resources/Art 真实素材，缺失时回退程序化生成。
    /// 换美术只需替换 Resources/Art 下的 PNG，不用改调用点。
    /// </summary>
    public static class PixelArt
    {
        // 全局像素密度：1 个世界单位 = 32 像素
        public const float PPU = 32f;

        // 生成图缓存：避免每帧创建新贴图导致宝石/锁图标被 GC 丢失
        private static readonly System.Collections.Generic.Dictionary<int, Sprite> GemCache = new System.Collections.Generic.Dictionary<int, Sprite>();
        private static readonly System.Collections.Generic.Dictionary<int, Sprite> LockCache = new System.Collections.Generic.Dictionary<int, Sprite>();

        // 外部素材缓存：Resources/Art 下的 CC0 真实像素素材（出处见 Art/DCSS_TILESET_LICENSE.md）
        private static readonly System.Collections.Generic.Dictionary<string, Sprite> ArtCache = new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>地面/墙体的素材变体数量（对应 Resources/Art/Tiles/floor_0..3、wall_0..3）。</summary>
        public const int TileVariants = 4;

        /// <summary>把任意整数收敛到 0..TileVariants-1，用于稳定地为房间/墙段挑选变体。</summary>
        public static int VariantIndex(int seed)
        {
            int v = seed % TileVariants;
            return v < 0 ? v + TileVariants : v;
        }

        /// <summary>由名字派生一个稳定的变体序号（字符串哈希在 .NET 里不稳定，这里自己按字符累加）。</summary>
        public static int VariantIndex(string seed)
        {
            if (string.IsNullOrEmpty(seed)) return 0;
            int sum = 0;
            for (int i = 0; i < seed.Length; i++) sum = unchecked(sum * 31 + seed[i]);
            return VariantIndex(sum);
        }

        /// <summary>
        /// 从 Resources 加载真实像素素材；找不到时返回 null，调用方回退到程序化占位图。
        /// 结果（含 null）会被缓存，避免每帧重复查找。
        /// </summary>
        public static Sprite LoadArt(string resourcePath)
        {
            if (ArtCache.TryGetValue(resourcePath, out Sprite cached)) return cached;
            Sprite sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                Debug.LogWarning("[PixelArt] 缺少素材 Resources/" + resourcePath + "，回退程序化占位图");
            }
            ArtCache[resourcePath] = sprite;
            return sprite;
        }

        /// <summary>用绘制委托生成一张 Sprite（pivot 为 0~1 的归一化坐标）。</summary>
        public static Sprite MakeSprite(int width, int height, System.Func<int, int, Color32> painter, Vector2 pivot)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "gen_" + width + "x" + height
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    pixels[y * width + x] = painter(x, y);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, width, height), pivot, PPU, 0, SpriteMeshType.FullRect);
        }

        /// <summary>32×32 地板砖：优先用 Resources/Art/Tiles/floor_N 真实素材，缺失时回退程序化格线地板。</summary>
        public static Sprite FloorTile(int variant = 0)
        {
            var art = LoadArt("Art/Tiles/floor_" + VariantIndex(variant));
            if (art != null) return art;

            Color32 baseColor = new Color32(0x32, 0x38, 0x46, 0xFF);
            Color32 lineColor = new Color32(0x3E, 0x46, 0x56, 0xFF);
            Color32 speckColor = new Color32(0x38, 0x3F, 0x4E, 0xFF);
            return MakeSprite(32, 32, (x, y) =>
            {
                if (x == 0 || y == 0) return lineColor;
                // 固定位置的少量噪点，让地板不至于纯色一块；用坐标计算保证可复现
                if (((x * 7 + y * 13) % 97) == 0) return speckColor;
                return baseColor;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>32×32 柱子/障碍贴图：比地板亮一档，用于验证碰撞与遮挡顺序。</summary>
        public static Sprite PillarTile()
        {
            Color32 body = new Color32(0x4A, 0x42, 0x3A, 0xFF);
            Color32 top = new Color32(0x5C, 0x52, 0x47, 0xFF);
            Color32 shadow = new Color32(0x33, 0x2D, 0x28, 0xFF);
            return MakeSprite(32, 32, (x, y) =>
            {
                if (x < 2 || y < 2) return shadow;
                if (y > 26) return top;
                if (x > 29) return shadow;
                return body;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>32×32 玩家占位图（1 单位高）。front=true 画正脸（有眼睛），false 画背面。</summary>
        public static Sprite PlayerSprite(bool front)
        {
            Color32 skin = new Color32(0xE8, 0xC3, 0x9E, 0xFF);
            Color32 hair = new Color32(0x5A, 0x3C, 0x28, 0xFF);
            Color32 tunic = new Color32(0x3B, 0x6E, 0xA5, 0xFF);
            Color32 tunicDark = new Color32(0x2F, 0x59, 0x85, 0xFF);
            Color32 belt = new Color32(0x2A, 0x2A, 0x33, 0xFF);
            Color32 pants = new Color32(0x2F, 0x2F, 0x3A, 0xFF);
            Color32 boot = new Color32(0x1C, 0x1C, 0x22, 0xFF);
            Color32 eye = new Color32(0x1A, 0x1A, 0x1A, 0xFF);
            Color32 clear = new Color32(0, 0, 0, 0);

            return MakeSprite(32, 32, (x, y) =>
            {
                bool leftLeg = x >= 11 && x <= 14;
                bool rightLeg = x >= 17 && x <= 20;

                // 靴子与腿
                if (y <= 2 && (leftLeg || rightLeg)) return boot;
                if (y >= 3 && y <= 9 && (leftLeg || rightLeg)) return pants;

                // 手臂
                if (y >= 11 && y <= 19 && ((x >= 7 && x <= 9) || (x >= 22 && x <= 24))) return skin;

                // 躯干
                if (y >= 10 && y <= 20 && x >= 10 && x <= 21) return y == 10 ? belt : tunic;

                // 头
                if (y >= 21 && y <= 28 && x >= 11 && x <= 20)
                {
                    if (y >= 26) return skin;
                    if (y >= 24 && (x == 10 || x == 21)) return hair;
                    if (front && y == 24 && (x == 13 || x == 18)) return eye;
                    return skin;
                }

                // 头发与肩部
                if (y >= 29 && y <= 31 && x >= 10 && x <= 21) return hair;
                if (y >= 18 && y <= 20 && (x == 9 || x == 22)) return tunicDark;

                return clear;
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>32×32 墙体砖：优先用 Resources/Art/Tiles/wall_N 真实素材，缺失时回退程序化石墙。</summary>
        public static Sprite WallTile(int variant = 0)
        {
            var art = LoadArt("Art/Tiles/wall_" + VariantIndex(variant));
            if (art != null) return art;

            Color32 body = new Color32(0x4E, 0x55, 0x64, 0xFF);
            Color32 top = new Color32(0x60, 0x68, 0x78, 0xFF);
            Color32 mortar = new Color32(0x3A, 0x3F, 0x4C, 0xFF);
            return MakeSprite(32, 32, (x, y) =>
            {
                if (y >= 30) return top;
                if (y == 0 || x == 0) return mortar;
                if (y == 16 && (x % 16) != 0) return mortar;
                if ((y < 16 && x == 16) || (y > 16 && x == 8)) return mortar;
                return body;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>
        /// 32×32 墙角块：房间四角的结构柱，让两面墙的交界有明确收口。
        /// 注意：DCSS 图块是整块墙贴图、没有墙角自动拼接图块，这里的 corner.png 是以 wall_2 派生（描边+倒角）而来。
        /// </summary>
        public static Sprite CornerTile()
        {
            var art = LoadArt("Art/Tiles/corner");
            if (art != null) return art;

            // 回退：用较重的一档墙砖顶替，至少保证角落有实体
            return WallTile(2);
        }

        /// <summary>16×16 出口传送门：青色菱形，中间一点亮光。</summary>
        public static Sprite PortalSprite()
        {
            var art = LoadArt("Art/Props/portal");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 edge = new Color32(0x2A, 0xC8, 0xD8, 0xFF);
            Color32 core = new Color32(0xB8, 0xF4, 0xFA, 0xFF);
            return MakeSprite(16, 16, (x, y) =>
            {
                int dx = Mathf.Abs(x - 7);
                int dy = Mathf.Abs(y - 7);
                if (dx + dy <= 6 && dx + dy >= 4) return edge;
                if (dx + dy <= 2) return core;
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>32×32 Boss 占位：红色恶魔轮廓，仅用于 M2 验证房间类型。</summary>
        public static Sprite BossSprite()
        {
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 body = new Color32(0xB0, 0x30, 0x2F, 0xFF);
            Color32 dark = new Color32(0x6E, 0x1C, 0x1C, 0xFF);
            Color32 eye = new Color32(0xFF, 0xE0, 0x60, 0xFF);
            return MakeSprite(32, 32, (x, y) =>
            {
                int dx = Mathf.Abs(x - 15);
                int dy = Mathf.Abs(y - 14);
                if (dx + dy > 13) return clear;
                if (dx + dy > 10) return dark;
                if (y >= 20 && dx <= 6) return body;
                if (y >= 17 && y <= 19 && (dx == 8 || dx == 9)) return body; // 角
                if (y >= 16 && y <= 18 && (x == 12 || x == 19)) return eye;
                return body;
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>32×32 武器架图标：0 骑士剑、1 长枪、2 巨斧，M2 仅用于初始房展示。</summary>
        public static Sprite WeaponIcon(int type)
        {
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 steel = new Color32(0xC8, 0xCD, 0xD6, 0xFF);
            Color32 darkSteel = new Color32(0x87, 0x8E, 0x9B, 0xFF);
            Color32 handle = new Color32(0x6B, 0x4A, 0x2F, 0xFF);
            Color32 gold = new Color32(0xD9, 0xB3, 0x4A, 0xFF);

            return MakeSprite(32, 32, (x, y) =>
            {
                switch (type)
                {
                    case 0: // 骑士剑
                        if (y >= 10 && y <= 28 && x >= 15 && x <= 16) return steel;
                        if (y >= 26 && y <= 29 && (x == 14 || x == 17)) return darkSteel;
                        if (y >= 8 && y <= 9 && x >= 11 && x <= 20) return gold;
                        if (y >= 3 && y <= 7 && x >= 14 && x <= 17) return handle;
                        return clear;
                    case 1: // 长枪
                        if (y >= 2 && y <= 28 && x >= 15 && x <= 16) return handle;
                        if (y >= 26 && y <= 31 && x >= 14 && x <= 17) return steel;
                        if (y >= 24 && y <= 25 && x >= 13 && x <= 18) return darkSteel;
                        return clear;
                    default: // 巨斧
                        if (y >= 2 && y <= 28 && x >= 15 && x <= 16) return handle;
                        if (y >= 17 && y <= 27 && x >= 7 && x <= 14) return steel;
                        if (y >= 17 && y <= 18 && x >= 7 && x <= 14) return darkSteel;
                        return clear;
                }
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>16×16 宝石图标（策划案 5.8 的外观：菱形/八边形/正方形/六边形/三角形）。</summary>
        public static Sprite GemSprite(Weapons.GemType type)
        {
            // 自绘素材接入点：Resources/Art/Gems/gem_0..7（与 GemType 的整数值对应）
            var art = LoadArt("Art/Gems/gem_" + (int)type);
            if (art != null) return art;

            if (GemCache.TryGetValue((int)type, out Sprite cachedGem)) return cachedGem;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 fill;
            Color32 edge;
            switch (type)
            {
                case Weapons.GemType.Attack: fill = new Color32(0xE0, 0x8A, 0x2E, 0xFF); edge = new Color32(0x9A, 0x55, 0x12, 0xFF); break;
                case Weapons.GemType.Defense: fill = new Color32(0x9A, 0x9A, 0x9A, 0xFF); edge = new Color32(0x5E, 0x5E, 0x5E, 0xFF); break;
                case Weapons.GemType.Health: fill = new Color32(0xE8, 0x6A, 0xA0, 0xFF); edge = new Color32(0x9E, 0x36, 0x66, 0xFF); break;
                case Weapons.GemType.AttackSpeed: fill = new Color32(0xB0, 0xB0, 0xB0, 0xFF); edge = new Color32(0x6E, 0x6E, 0x6E, 0xFF); break;
                case Weapons.GemType.Lifesteal: fill = new Color32(0xC8, 0x3C, 0x3C, 0xFF); edge = new Color32(0x7E, 0x1E, 0x1E, 0xFF); break;
                case Weapons.GemType.Alchemy: fill = new Color32(0xE0, 0xC0, 0x40, 0xFF); edge = new Color32(0x96, 0x7E, 0x1E, 0xFF); break;
                case Weapons.GemType.Chaos: fill = new Color32(0x8A, 0x4F, 0xD0, 0xFF); edge = new Color32(0x53, 0x2A, 0x86, 0xFF); break;
                default: fill = new Color32(0x6A, 0xC8, 0xE8, 0xFF); edge = new Color32(0x33, 0x84, 0x9E, 0xFF); break;
            }

            Sprite sprite = MakeSprite(16, 16, (x, y) =>
            {
                int dx = Mathf.Abs(x - 7);
                int dy = Mathf.Abs(y - 7);
                bool inside;
                switch (type)
                {
                    case Weapons.GemType.Attack: inside = dx + dy <= 6; break;                 // 菱形
                    case Weapons.GemType.Health: inside = dx <= 5 && dy <= 5; break;           // 正方形
                    case Weapons.GemType.Lifesteal: inside = dy <= 6 && dx <= (6 - dy); break; // 三角形
                    case Weapons.GemType.AttackSpeed: inside = dx <= 5 && dy <= 6 && dx + dy <= 9; break;  // 六边形
                    case Weapons.GemType.Alchemy: inside = dx <= 5 && dy <= 6 && dx + dy <= 9; break;     // 六边形
                    default: inside = dx <= 5 && dy <= 5 && dx + dy <= 8; break;               // 八边形
                }
                if (!inside) return clear;
                if (dx + dy >= 8 || dx == 5 || dy == 6) return edge;
                return fill;
            }, new Vector2(0.5f, 0.5f));
            GemCache[(int)type] = sprite;
            return sprite;
        }

        /// <summary>12×12 锁图标，用于未解锁的宝石槽。</summary>
        public static Sprite LockSprite()
        {
            var art = LoadArt("Art/UI/lock");
            if (art != null) return art;

            if (LockCache.TryGetValue(0, out Sprite cachedLock)) return cachedLock;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 body = new Color32(0x9A, 0x9A, 0x9A, 0xFF);
            Color32 dark = new Color32(0x5A, 0x5A, 0x5A, 0xFF);
            Sprite lockSprite = MakeSprite(12, 12, (x, y) =>
            {
                if (y >= 7 && y <= 9 && (x == 3 || x == 8)) return body;   // 锁梁
                if (y == 10 && x >= 3 && x <= 8) return body;
                if (y >= 1 && y <= 6 && x >= 2 && x <= 9) return y <= 2 ? dark : body;
                return clear;
            }, new Vector2(0.5f, 0.5f));
            LockCache[0] = lockSprite;
            return lockSprite;
        }
        /// <summary>8×8 白色横条，用作剑气/裂痕的拉伸贴图。</summary>
        public static Sprite LineSprite()
        {
            return MakeSprite(8, 8, (x, y) =>
            {
                if (y < 2 || y > 5) return new Color32(0, 0, 0, 0);
                byte a = (byte)(y == 2 || y == 5 ? 150 : 255);
                return new Color32(255, 255, 255, a);
            }, new Vector2(0.5f, 0.5f));
        }

        private static Sprite _whiteSquare;

        /// <summary>32×32 纯白方块（= 1 世界单位），给远程矩形预警的线条/填充按比例拉伸用。</summary>
        public static Sprite WhiteSquareSprite()
        {
            if (_whiteSquare != null) return _whiteSquare;
            _whiteSquare = MakeSprite(32, 32, (x, y) => new Color32(255, 255, 255, 255), new Vector2(0.5f, 0.5f));
            return _whiteSquare;
        }

        private static Sprite _crescent;

        /// <summary>
        /// 64×64 月牙剑气（骑士剑蓄力重击的飞行道具）。
        /// 第五轮反馈 #1：整体放大到原来的两倍、改成实色（全不透明），并且凸面朝 +X，
        /// 旋转对齐飞行方向后就是「半圆凸出的一面对着鼠标指针」。做法仍是外圆减内圆，但内圆往左偏，掏掉左边。
        /// </summary>
        public static Sprite CrescentSprite()
        {
            if (_crescent != null) return _crescent;

            Color32 rim = new Color32(0x7E, 0xBC, 0xFF, 0xFF);
            Color32 body = new Color32(0xB6, 0xDC, 0xFF, 0xFF);
            Color32 core = new Color32(0xF4, 0xFB, 0xFF, 0xFF);
            Color32 clear = new Color32(0, 0, 0, 0);

            _crescent = MakeSprite(64, 64, (x, y) =>
            {
                float cx = x - 31.5f;
                float cy = y - 31.5f;
                float dOuter = Mathf.Sqrt(cx * cx + cy * cy);
                // 内圆整体左移 → 外圆减内圆后凸面朝 +X（= 飞行方向）
                float ix = cx + 10f;
                float dInner = Mathf.Sqrt(ix * ix + cy * cy);

                if (dOuter > 30f) return clear;
                if (dInner < 25f) return clear;

                float edge = 30f - dOuter;   // 到外缘的距离（像素）
                if (edge > 6f) return body;
                if (edge > 2f) return rim;
                return core;
            }, new Vector2(0.5f, 0.5f));

            return _crescent;
        }

        private static Sprite _goldCross;

        /// <summary>
        /// 64×64 金色十字（圣剑下落的落点特效）。两条光刃从中心向外收窄、四端收成尖。
        /// 世界尺寸由 CombatVisuals 按「伤害圆直径」缩放，中心点对齐剑尖落点。
        /// </summary>
        public static Sprite GoldCrossSprite()
        {
            if (_goldCross != null) return _goldCross;

            Color32 edge = new Color32(0xC8, 0x96, 0x2A, 0xFF);
            Color32 body = new Color32(0xFF, 0xD2, 0x4A, 0xFF);
            Color32 core = new Color32(0xFF, 0xFF, 0xE6, 0xFF);
            Color32 clear = new Color32(0, 0, 0, 0);

            _goldCross = MakeSprite(64, 64, (x, y) =>
            {
                int adx = Mathf.Abs(x - 31);
                int ady = Mathf.Abs(y - 31);
                // 中心 25 像素等宽（8px 宽的光刃），最后 6 像素收成尖
                int halfV = ady <= 25 ? 4 : Mathf.Max(1, 4 - (ady - 25));
                int halfH = adx <= 25 ? 4 : Mathf.Max(1, 4 - (adx - 25));

                bool inVertical = adx <= halfV;
                bool inHorizontal = ady <= halfH;
                if (!inVertical && !inHorizontal) return clear;

                bool onEdge = (inVertical && adx >= halfV) || (inHorizontal && ady >= halfH);
                if (adx <= 2 && ady <= 2) return core;
                return onEdge ? edge : body;
            }, new Vector2(0.5f, 0.5f));

            return _goldCross;
        }

        private static readonly System.Collections.Generic.Dictionary<int, Sprite> CrackCache =
            new System.Collections.Generic.Dictionary<int, Sprite>();

        /// <summary>
        /// 64×64 地面裂痕。第五轮反馈 #3：换成 OpenGameArt CC0 素材（Art/FX/crack_0..1，
        /// 出处与改动见 Art/DCSS_TILESET_LICENSE.md）；素材缺失时退化成白条，保证不崩。
        /// </summary>
        public static Sprite CrackSprite(int variant)
        {
            // 第六轮反馈 #20：换成了作者自绘的 80×32 裂痕（一条裂纹链），不再区分变体
            if (CrackCache.TryGetValue(0, out Sprite cached)) return cached;

            var art = LoadArt("Art/FX/crack_0");
            if (art == null) art = LineSprite();
            CrackCache[0] = art;
            return art;
        }

        /// <summary>16×32 圣剑图标（技能二坠落用）。</summary>
        public static Sprite SwordSprite()
        {
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 steel = new Color32(0xD8, 0xE4, 0xFF, 0xFF);
            Color32 gold = new Color32(0xF0, 0xD0, 0x60, 0xFF);
            return MakeSprite(16, 32, (x, y) =>
            {
                if (x >= 7 && x <= 8 && y >= 8) return steel;
                if (y >= 6 && y <= 7 && x >= 4 && x <= 11) return gold;
                if (x >= 7 && x <= 8 && y >= 1 && y <= 5) return gold;
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>32×32 白色圆环（技能开启提示）。</summary>
        public static Sprite RingSprite()
        {
            return MakeSprite(32, 32, (x, y) =>
            {
                float dx = x - 15.5f;
                float dy = y - 15.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d < 11f || d > 15f) return new Color32(0, 0, 0, 0);
                return new Color32(255, 255, 255, 200);
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>32×32 练习木桩：木柱 + 草靶。</summary>
        public static Sprite DummySprite()
        {
            var art = LoadArt("Art/Props/dummy");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 wood = new Color32(0x8A, 0x62, 0x3C, 0xFF);
            Color32 woodDark = new Color32(0x5E, 0x40, 0x26, 0xFF);
            Color32 straw = new Color32(0xD8, 0xB8, 0x58, 0xFF);
            Color32 strawDark = new Color32(0xA8, 0x88, 0x38, 0xFF);
            Color32 red = new Color32(0xB0, 0x30, 0x2F, 0xFF);

            return MakeSprite(32, 32, (x, y) =>
            {
                if (x >= 14 && x <= 17 && y <= 12) return wood;              // 立柱
                if (y >= 13 && y <= 26 && x >= 7 && x <= 24)                  // 靶心
                {
                    int cx = Mathf.Abs(x - 15);
                    int cy = Mathf.Abs(y - 19);
                    if (cx + cy <= 2) return red;
                    if (cx + cy <= 5) return straw;
                    return strawDark;
                }
                if (y >= 27 && y <= 29 && x >= 6 && x <= 25) return woodDark; // 横梁
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>32×32 宝箱：closed=false 时箱盖打开、内部发光。</summary>
        public static Sprite ChestSprite(bool open)
        {
            var art = LoadArt(open ? "Art/Props/chest_open" : "Art/Props/chest");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 wood = new Color32(0x8A, 0x5A, 0x2E, 0xFF);
            Color32 woodDark = new Color32(0x5E, 0x3C, 0x1E, 0xFF);
            Color32 gold = new Color32(0xE0, 0xC0, 0x50, 0xFF);
            Color32 glow = new Color32(0xFF, 0xF0, 0xA0, 0xCC);

            return MakeSprite(32, 32, (x, y) =>
            {
                if (x < 4 || x > 27) return clear;

                if (open)
                {
                    if (y >= 22 && y <= 27) return gold;                     // 掀开的盖
                    if (y >= 12 && y <= 20 && x >= 8 && x <= 23) return glow; // 内部光
                    if (y >= 5 && y <= 12 && x >= 4 && x <= 27) return wood;  // 箱体
                    if (y == 5 || y == 12) return gold;
                    return clear;
                }

                if (y >= 18 && y <= 26 && x >= 4 && x <= 27)               // 盖
                {
                    if (y == 18 || y == 26) return gold;
                    return wood;
                }
                if (y >= 5 && y <= 18 && x >= 4 && x <= 27) return wood;   // 箱体
                if (y == 5) return gold;
                if (x == 15 && y >= 8 && y <= 17) return gold;             // 锁扣
                if (y == 18) return woodDark;
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>32×32 商人火堆与商品台占位。</summary>
        public static Sprite CampfireSprite()
        {
            var art = LoadArt("Art/Props/campfire");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 log = new Color32(0x6E, 0x4A, 0x2A, 0xFF);
            Color32 fire = new Color32(0xE8, 0x7A, 0x2E, 0xFF);
            Color32 flame = new Color32(0xFF, 0xD0, 0x50, 0xFF);

            return MakeSprite(32, 32, (x, y) =>
            {
                if (y >= 3 && y <= 6 && (x >= 6 && x <= 14 || x >= 18 && x <= 26)) return log;
                int cx = Mathf.Abs(x - 15);
                if (y >= 7 && y <= 20 && cx <= (20 - y) / 1) return y > 15 ? flame : fire;
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>16×16 商店展示台。</summary>
        public static Sprite PedestalSprite()
        {
            var art = LoadArt("Art/Props/pedestal");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 stone = new Color32(0x6A, 0x6E, 0x78, 0xFF);
            Color32 top = new Color32(0x8A, 0x8E, 0x98, 0xFF);
            return MakeSprite(16, 16, (x, y) =>
            {
                if (y >= 12 && y <= 14 && x >= 2 && x <= 13) return top;
                if (y >= 3 && y <= 11 && x >= 4 && x <= 11) return stone;
                if (y <= 2 && x >= 3 && x <= 12) return stone;
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>32×32 小怪：0 近战、1 持盾、2 投弹、3 弓箭。优先真实素材，缺失时回退程序化占位。</summary>
        public static Sprite EnemySprite(int kind)
        {
            int index = kind < 0 ? 0 : (kind > 3 ? 3 : kind);
            var art = LoadArt("Art/Enemies/enemy_" + index);
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 body;
            switch (kind)
            {
                case 1: body = new Color32(0x5A, 0x62, 0x78, 0xFF); break;
                case 2: body = new Color32(0x6E, 0x48, 0x9A, 0xFF); break;
                case 3: body = new Color32(0x3E, 0x7A, 0x4E, 0xFF); break;
                default: body = new Color32(0x8E, 0x32, 0x32, 0xFF); break;
            }
            Color32 dark = new Color32(0x2A, 0x2A, 0x33, 0xFF);
            Color32 eye = new Color32(0xFF, 0xD0, 0x50, 0xFF);
            Color32 steel = new Color32(0xB8, 0xBE, 0xC8, 0xFF);
            Color32 wood = new Color32(0x6B, 0x4A, 0x2F, 0xFF);

            return MakeSprite(32, 32, (x, y) =>
            {
                // 腿
                if (y <= 5 && (x >= 10 && x <= 13 || x >= 18 && x <= 21)) return dark;
                // 躯干
                if (y >= 6 && y <= 19 && x >= 9 && x <= 22) return body;
                // 头
                if (y >= 20 && y <= 27 && x >= 11 && x <= 20)
                {
                    if (y == 24 && (x == 13 || x == 18)) return eye;
                    return body;
                }
                // 持盾：左手大盾
                if (kind == 1 && x >= 3 && x <= 9 && y >= 8 && y <= 22) return steel;
                // 弓箭：右手弓
                if (kind == 3 && x >= 24 && x <= 26 && y >= 10 && y <= 22) return wood;
                // 投弹：右手炸弹
                if (kind == 2 && x >= 23 && x <= 27 && y >= 12 && y <= 16)
                {
                    int cx = Mathf.Abs(x - 25);
                    int cy = Mathf.Abs(y - 14);
                    return cx + cy <= 2 ? dark : clear;
                }
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }

        /// <summary>Boss：优先用 Resources/Art/Boss/boss（DCSS CC0 的 cerebov 2× 放大），缺失回退程序化红黑恶魔。</summary>
        public static Sprite BossSpriteBig()
        {
            var art = LoadArt("Art/Boss/boss");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 body = new Color32(0x9A, 0x24, 0x24, 0xFF);
            Color32 dark = new Color32(0x5A, 0x14, 0x14, 0xFF);
            Color32 horn = new Color32(0x2A, 0x1A, 0x1A, 0xFF);
            Color32 eye = new Color32(0xFF, 0xD0, 0x40, 0xFF);

            return MakeSprite(64, 64, (x, y) =>
            {
                int cx = Mathf.Abs(x - 31);
                int cy = Mathf.Abs(y - 30);
                if (cx + cy > 30) return clear;
                if (cx + cy > 26) return dark;

                // 角
                if (y >= 48 && y <= 60 && (cx >= 18 && cx <= 22)) return horn;
                // 眼睛
                if (y >= 38 && y <= 41 && cx >= 6 && cx <= 12) return eye;
                // 嘴
                if (y >= 22 && y <= 24 && cx <= 10) return dark;
                return body;
            }, new Vector2(0.5f, 0.5f));
        }
        /// <summary>
        /// 32×32 正面角色：优先用 Resources/Art/Player/player_0..3 真实素材（DCSS CC0 的 human 派生 4 帧踏步），
        /// 缺失时回退程序化方块人。
        /// </summary>
        public static Sprite PlayerFront(int frame)
        {
            int f = ((frame % 4) + 4) % 4;
            var art = LoadArt("Art/Player/player_" + f);
            if (art != null) return art;

            Color32 skin = new Color32(0xE8, 0xC3, 0x9E, 0xFF);
            Color32 hair = new Color32(0x5A, 0x3C, 0x28, 0xFF);
            Color32 tunic = new Color32(0x3B, 0x6E, 0xA5, 0xFF);
            Color32 tunicDark = new Color32(0x2F, 0x59, 0x85, 0xFF);
            Color32 belt = new Color32(0x2A, 0x2A, 0x33, 0xFF);
            Color32 pants = new Color32(0x2F, 0x2F, 0x3A, 0xFF);
            Color32 boot = new Color32(0x1C, 0x1C, 0x22, 0xFF);
            Color32 eye = new Color32(0x1A, 0x1A, 0x1A, 0xFF);
            Color32 clear = new Color32(0, 0, 0, 0);

            int step = frame % 4;
            int leftLift = step == 1 ? 2 : 0;
            int rightLift = step == 3 ? 2 : 0;
            int leftArm = step == 1 ? -1 : (step == 3 ? 1 : 0);
            int rightArm = -leftArm;

            return MakeSprite(32, 32, (x, y) =>
            {
                // 左腿（x 11-14）与右腿（x 17-20），带踏步抬脚
                if (x >= 11 && x <= 14)
                {
                    int ly = y - leftLift;
                    if (ly <= 2 && ly >= 0) return boot;
                    if (ly >= 3 && ly <= 9) return pants;
                }
                if (x >= 17 && x <= 20)
                {
                    int ry = y - rightLift;
                    if (ry <= 2 && ry >= 0) return boot;
                    if (ry >= 3 && ry <= 9) return pants;
                }

                // 手臂（随踏步前后摆动）
                if (y >= 11 + leftArm && y <= 19 + leftArm && x >= 7 && x <= 9) return skin;
                if (y >= 11 + rightArm && y <= 19 + rightArm && x >= 22 && x <= 24) return skin;

                // 躯干
                if (y >= 10 && y <= 20 && x >= 10 && x <= 21) return y == 10 ? belt : tunic;

                // 头
                if (y >= 21 && y <= 28 && x >= 11 && x <= 20)
                {
                    if (y >= 26) return skin;
                    if (y >= 24 && (x == 10 || x == 21)) return hair;
                    if (y == 24 && (x == 13 || x == 18)) return eye;
                    return skin;
                }

                if (y >= 29 && y <= 31 && x >= 10 && x <= 21) return hair;
                if (y >= 18 && y <= 20 && (x == 9 || x == 22)) return tunicDark;
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }

        // ===================== 第六轮（v1.13）自绘素材 =====================

        private static readonly System.Collections.Generic.Dictionary<string, Sprite> DynCache =
            new System.Collections.Generic.Dictionary<string, Sprite>();

        /// <summary>32×32 火把（自绘），缺失回退到程序化火把。</summary>
        public static Sprite TorchSprite()
        {
            var art = LoadArt("Art/Props/torch");
            if (art != null) return art;

            Color32 clear = new Color32(0, 0, 0, 0);
            return MakeSprite(32, 32, (x, y) =>
            {
                if (x >= 14 && x <= 17 && y >= 2 && y <= 20) return new Color32(0x6B, 0x4A, 0x2F, 0xFF);
                if (y >= 21 && y <= 29 && Mathf.Abs(x - 15.5f) <= (y - 20) * 0.4f) return new Color32(0xFF, 0x7A, 0x2A, 0xFF);
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }

        public static Sprite TentSprite()
        {
            var art = LoadArt("Art/Props/tent");
            if (art != null) return art;
            return MakeSprite(64, 64, (x, y) => y < 40 && Mathf.Abs(x - 31.5f) <= (y - 8) * 0.5f
                ? new Color32(0x7A, 0x5A, 0xC0, 0xFF) : new Color32(0, 0, 0, 0), new Vector2(0.5f, 0.5f));
        }

        public static Sprite MerchantSprite()
        {
            var art = LoadArt("Art/Props/merchant");
            if (art != null) return art;
            return PlayerSprite(true);
        }

        /// <summary>篝火动画帧 32×32（4 帧），缺失回退到旧静态图/程序化。</summary>
        public static Sprite CampfireFrame(int frame)
        {
            int f = ((frame % 4) + 4) % 4;
            var art = LoadArt("Art/Props/campfire_" + f);
            if (art != null) return art;
            return CampfireSprite();
        }

        /// <summary>32×32 箭矢（自绘），缺失回退到白色短线。</summary>
        public static Sprite ArrowSprite()
        {
            var art = LoadArt("Art/FX/arrow");
            if (art != null) return art;
            return LineSprite();
        }

        /// <summary>64×64 圆形柔光（火把/篝火的暖光滤镜）：中心最亮、边缘归零，Bilinear。</summary>
        public static Sprite GlowSprite()
        {
            if (DynCache.TryGetValue("glow", out Sprite cached)) return cached;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "glow"
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - (size - 1) * 0.5f;
                    float dy = y - (size - 1) * 0.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / (size * 0.5f);
                    float a = Mathf.Clamp01(1f - d);
                    a *= a;
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), PPU, 0,
                SpriteMeshType.FullRect);
            DynCache["glow"] = sp;
            return sp;
        }

        /// <summary>扇形预警贴图：64×64、半径 30px、朝 +X。outline=true 只画外弧 + 两条半径边。</summary>
        public static Sprite SectorSprite(float arcDeg, bool outline)
        {
            string key = "sector_" + Mathf.RoundToInt(arcDeg) + (outline ? "_o" : "_f");
            if (DynCache.TryGetValue(key, out Sprite cached)) return cached;

            float half = arcDeg * 0.5f;
            float rad = half * Mathf.Deg2Rad;
            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 white = new Color32(255, 255, 255, 255);

            Sprite sp = MakeSprite(64, 64, (x, y) =>
            {
                float dx = x - 31.5f;
                float dy = y - 31.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 30.5f) return clear;
                if (Mathf.Abs(Mathf.Atan2(dy, dx)) * Mathf.Rad2Deg > half) return clear;
                if (!outline) return white;
                if (d >= 28.5f) return white;   // 外弧
                float perpA = Mathf.Abs(-dx * Mathf.Sin(rad) + dy * Mathf.Cos(rad));
                float perpB = Mathf.Abs(dx * Mathf.Sin(rad) + dy * Mathf.Cos(rad));
                return perpA <= 1.2f || perpB <= 1.2f ? white : clear;
            }, new Vector2(0.5f, 0.5f));

            DynCache[key] = sp;
            return sp;
        }

        /// <summary>圆形预警贴图：64×64、半径 30px。outline=true 只画圆环。</summary>
        public static Sprite CircleSprite(bool outline)
        {
            string key = outline ? "circle_o" : "circle_f";
            if (DynCache.TryGetValue(key, out Sprite cached)) return cached;

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 white = new Color32(255, 255, 255, 255);
            Sprite sp = MakeSprite(64, 64, (x, y) =>
            {
                float dx = x - 31.5f;
                float dy = y - 31.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                if (d > 30.5f) return clear;
                if (!outline) return white;
                return d >= 28.5f ? white : clear;
            }, new Vector2(0.5f, 0.5f));

            DynCache[key] = sp;
            return sp;
        }

        // ---- 角色四向动画（v1.13）：dir = 0 左 / 1 右 / 2 上 / 3 下 ----
        private static readonly string[] PlayerDirKeys = { "left", "right", "up", "down" };

        public static Sprite PlayerRunFrame(int dir, int frame)
        {
            int d = ((dir % 4) + 4) % 4;
            int f = ((frame % 8) + 8) % 8;
            var art = LoadArt("Art/Player/run_" + PlayerDirKeys[d] + "_" + f);
            if (art != null) return art;
            return PlayerFront(f);
        }

        public static Sprite PlayerIdleFrame(int dir, int frame)
        {
            int d = ((dir % 4) + 4) % 4;
            int f = ((frame % 8) + 8) % 8;
            var art = LoadArt("Art/Player/idle_" + PlayerDirKeys[d] + "_" + f);
            if (art != null) return art;
            return PlayerFront(f);
        }

        public static Sprite PlayerDashSprite(int dir)
        {
            int d = ((dir % 4) + 4) % 4;
            var art = LoadArt("Art/Player/dash_" + PlayerDirKeys[d]);
            if (art != null) return art;
            return PlayerRunFrame(d, 0);
        }
    }
}


