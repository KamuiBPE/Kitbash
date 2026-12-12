// UISprites.cs
// 作用：uGUI 的像素皮肤——程式化生成 9-slice 面板/按钮/格子/进度条底图，保证全套 UI 颗粒一致，
//       且不依赖外部 UI 素材。纹理全部 Point 过滤、PPU=1（1 贴图像素 = 1 Canvas 单位），与 640×360 的 UI 网格对齐。
// 技巧：用 Sprite.Create 的 border 参数做九宫格，Image 设 type=Sliced 即可任意拉伸而边框不糊。
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>像素 UI 皮肤工厂。所有图只生成一次并缓存。</summary>
    public static class UISprites
    {
        // 统一调色板：沿用工程的暗蓝灰基调 + 金色强调色
        public static readonly Color PanelFill = new Color32(0x17, 0x1B, 0x26, 0xFF);
        public static readonly Color PanelBorderLight = new Color32(0x6B, 0x77, 0x89, 0xFF);
        public static readonly Color PanelBorderDark = new Color32(0x0C, 0x0E, 0x14, 0xFF);
        public static readonly Color SlotFill = new Color32(0x10, 0x14, 0x1C, 0xFF);
        public static readonly Color SlotBorder = new Color32(0x4A, 0x54, 0x68, 0xFF);
        public static readonly Color ButtonFill = new Color32(0x2A, 0x31, 0x42, 0xFF);
        public static readonly Color ButtonHoverFill = new Color32(0x3C, 0x46, 0x5C, 0xFF);
        public static readonly Color ButtonPressedFill = new Color32(0x1E, 0x24, 0x32, 0xFF);
        public static readonly Color Accent = new Color32(0xE8, 0xC0, 0x60, 0xFF);
        public static readonly Color TextMain = new Color32(0xEA, 0xEC, 0xF2, 0xFF);
        public static readonly Color TextDim = new Color32(0x9A, 0xA3, 0xB5, 0xFF);

        // 九宫格边框宽度（贴图像素 = Canvas 单位）
        public const int Border = 4;

        private static Sprite _panel;
        private static Sprite _slot;
        private static Sprite _button;
        private static Sprite _buttonHover;
        private static Sprite _buttonPressed;
        private static Sprite _white;
        private static Sprite _selectFrame;

        /// <summary>通用面板：深底 + 外亮边 + 内暗线。</summary>
        public static Sprite Panel => _panel ??= BuildFramed(PanelFill, PanelBorderLight, PanelBorderDark, 16);

        /// <summary>物品/装备格子：更暗的底 + 细边。</summary>
        public static Sprite Slot => _slot ??= BuildFramed(SlotFill, SlotBorder, PanelBorderDark, 16);

        public static Sprite Button => _button ??= BuildFramed(ButtonFill, PanelBorderLight, PanelBorderDark, 16);
        public static Sprite ButtonHover => _buttonHover ??= BuildFramed(ButtonHoverFill, Accent, PanelBorderDark, 16);
        public static Sprite ButtonPressed => _buttonPressed ??= BuildFramed(ButtonPressedFill, PanelBorderLight, PanelBorderDark, 16);

        /// <summary>纯白小块：做进度条填充、遮罩、分隔线用，配合 Image.type=Filled 使用。</summary>
        public static Sprite White => _white ??= BuildSolid(Color.white, 4);

        /// <summary>选中框：只有 2px 边框、中间全透明，用作格子的选中高亮（不会挡住图标）。</summary>
        public static Sprite SelectFrame => _selectFrame ??= BuildFrameOnly(Accent, 16, 2);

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
