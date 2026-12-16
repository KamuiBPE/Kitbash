// UISprites.cs
// 作用：uGUI 的像素皮肤——程式化生成 9-slice 面板/按钮/格子/进度条底图，保证全套 UI 颗粒一致，
//       且不依赖外部 UI 素材。纹理全部 Point 过滤、PPU=1（1 贴图像素 = 1 Canvas 单位），与 640×360 的 UI 网格对齐。
// 第六轮（v1.13）反馈 #14：#22：整体换成浅蓝灰配色（与作者的背包 UI 同一套色），并新增圆角高亮框。
// 技巧：用 Sprite.Create 的 border 参数做九宫格，Image 设 type=Sliced 即可任意拉伸而边框不糊。
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>像素 UI 皮肤工厂。所有图只生成一次并缓存。</summary>
    public static class UISprites
    {
        // 统一调色板（第六轮反馈 #14）：浅蓝灰，足够明亮、冷色调不刺眼
        public static readonly Color PanelFill = new Color32(0x91, 0xA9, 0xDA, 0xFF);
        public static readonly Color PanelBorderLight = new Color32(0xE4, 0xEE, 0xFF, 0xFF);
        public static readonly Color PanelBorderDark = new Color32(0x3F, 0x56, 0x8A, 0xFF);
        public static readonly Color SlotFill = new Color32(0x10, 0x14, 0x1C, 0xFF);
        public static readonly Color SlotBorder = new Color32(0x4A, 0x54, 0x68, 0xFF);
        public static readonly Color ButtonFill = new Color32(0x4E, 0x67, 0x9A, 0xFF);
        public static readonly Color ButtonHoverFill = new Color32(0x6E, 0x8F, 0xCB, 0xFF);
        public static readonly Color ButtonPressedFill = new Color32(0x3F, 0x56, 0x8A, 0xFF);
        public static readonly Color Accent = new Color32(0xFF, 0xE0, 0x8A, 0xFF);
        public static readonly Color TextMain = new Color32(0xF4, 0xF7, 0xFF, 0xFF);
        public static readonly Color TextDim = new Color32(0x9A, 0xA3, 0xB5, 0xFF);
        // 浅色面板上的深色文字（反馈 #14）
        public static readonly Color TextDark = new Color32(0x17, 0x24, 0x40, 0xFF);
        public static readonly Color TextMutedDark = new Color32(0x33, 0x45, 0x6B, 0xFF);
        // 直接盖在游戏画面上的说明文字（背包标题等）
        public static readonly Color TextLight = new Color32(0xDC, 0xE8, 0xFF, 0xFF);

        // 九宫格边框宽度（贴图像素 = Canvas 单位）
        public const int Border = 4;

        private static Sprite _panel;
        private static Sprite _slot;
        private static Sprite _button;
        private static Sprite _buttonHover;
        private static Sprite _buttonPressed;
        private static Sprite _white;
        private static Sprite _selectFrame;
        private static readonly System.Collections.Generic.Dictionary<int, Sprite> RoundedCache =
            new System.Collections.Generic.Dictionary<int, Sprite>();

        /// <summary>通用面板：浅蓝灰底 + 亮边 + 深蓝暗边。</summary>
        public static Sprite Panel => _panel ??= BuildFramed(PanelFill, PanelBorderLight, PanelBorderDark, 16);

        /// <summary>物品/装备格子：HUD 血条底等仍用深色。</summary>
        public static Sprite Slot => _slot ??= BuildFramed(SlotFill, SlotBorder, PanelBorderDark, 16);

        public static Sprite Button => _button ??= BuildFramed(ButtonFill, PanelBorderLight, PanelBorderDark, 16);
        public static Sprite ButtonHover => _buttonHover ??= BuildFramed(ButtonHoverFill, PanelBorderLight, PanelBorderDark, 16);
        public static Sprite ButtonPressed => _buttonPressed ??= BuildFramed(ButtonPressedFill, PanelBorderLight, PanelBorderDark, 16);

        /// <summary>纯白小块：做进度条填充、遮罩、分隔线用，配合 Image.type=Filled 使用。</summary>
        public static Sprite White => _white ??= BuildSolid(Color.white, 4);

        /// <summary>选中框：只有 2px 边框、中间全透明，用作格子的选中高亮（不会挡住图标）。</summary>
        public static Sprite SelectFrame => _selectFrame ??= BuildFrameOnly(Accent, 16, 2);

        /// <summary>
        /// 第六轮反馈 #22：圆角高亮框（固定尺寸，如 20 / 22 / 42）。白色 + 半透明内填充，
        /// 由 Image.color 上色：悬停 = 白色，选中 = 金色。
        /// </summary>
        public static Sprite RoundedHighlight(int size)
        {
            if (RoundedCache.TryGetValue(size, out Sprite cached)) return cached;

            int radius = Mathf.Max(3, Mathf.RoundToInt(size * 0.22f));
            int border = size >= 40 ? 3 : 2;
            float half = size * 0.5f;

            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ui_rounded_" + size
            };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float cx = Mathf.Abs(x + 0.5f - half);
                    float cy = Mathf.Abs(y + 0.5f - half);
                    float qx = Mathf.Max(cx - (half - radius), 0f);
                    float qy = Mathf.Max(cy - (half - radius), 0f);
                    float d = Mathf.Sqrt(qx * qx + qy * qy) - radius;   // <0 在内部
                    if (d > 0f) px[y * size + x] = new Color32(0, 0, 0, 0);
                    else if (d > -border) px[y * size + x] = new Color32(255, 255, 255, 255);
                    else px[y * size + x] = new Color32(255, 255, 255, 70);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            Sprite sp = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0,
                SpriteMeshType.FullRect);
            RoundedCache[size] = sp;
            return sp;
        }

        /// <summary>生成一张带 1px 内外描边的 9-slice 框。</summary>
        private static Sprite BuildFramed(Color fill, Color borderLight, Color borderDark, int size)
        {
            int b = Border;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ui_frame_" + size
            };

            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool outer = x == 0 || y == 0 || x == size - 1 || y == size - 1;
                    bool innerLine = x == 1 || y == 1;

                    Color c;
                    if (outer)
                    {
                        // 上/左为受光边，下/右为背光边，做出一点点凸起感
                        bool lit = x == 0 || y == size - 1;
                        c = lit ? borderLight : borderDark;
                    }
                    else if (innerLine)
                    {
                        c = borderDark;
                    }
                    else
                    {
                        c = fill;
                    }

                    px[y * size + x] = c;
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);

            var border = new Vector4(b, b, b, b);   // left, bottom, right, top
            // PPU = 1：1 贴图像素 = 1 Canvas 单位，和 640×360 的 UI 网格对齐
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0,
                SpriteMeshType.FullRect, border);
        }

        private static Sprite BuildSolid(Color color, int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ui_solid"
            };
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = color;
            tex.SetPixels32(px);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0,
                SpriteMeshType.FullRect);
        }

        /// <summary>只有边框、中间透明的 9-slice，用于选中高亮。</summary>
        private static Sprite BuildFrameOnly(Color color, int size, int thickness)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "ui_sel_frame"
            };
            var px = new Color32[size * size];
            var clear = new Color32(0, 0, 0, 0);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    bool onBorder = x < thickness || y < thickness || x >= size - thickness || y >= size - thickness;
                    px[y * size + x] = onBorder ? color : clear;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            var border = new Vector4(thickness, thickness, thickness, thickness);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 1f, 0,
                SpriteMeshType.FullRect, border);
        }
    }
}
