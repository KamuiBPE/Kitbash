// PixelArt.cs
// 作用：用代码生成占位像素美术（地板、墙、玩家四向贴图），保证 M1 阶段不依赖外部素材也能跑通像素完美渲染。
// 技巧：Texture2D + Sprite.Create，固定 PPU 32、Point 过滤、FullRect 网格，与全局像素密度保持一致。
using UnityEngine;

namespace Kitbash
{
    /// <summary>
    /// 程序化像素贴图工厂：所有占位图都在这里生成，后续替换为真实素材时只需改这里。
    /// </summary>
    public static class PixelArt
    {
        // 全局像素密度：1 个世界单位 = 32 像素
        public const float PPU = 32f;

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

        /// <summary>32×32 地板砖：深蓝灰底 + 1px 格线，方便观察相机滚动时是否出现像素抖动。</summary>
        public static Sprite FloorTile()
        {
            Color32 baseColor = new Color32(0x23, 0x27, 0x31, 0xFF);
            Color32 lineColor = new Color32(0x2D, 0x33, 0x3F, 0xFF);
            Color32 speckColor = new Color32(0x28, 0x2D, 0x38, 0xFF);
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

        /// <summary>16×16 玩家占位图。front=true 画正脸（有眼睛），false 画背面（后脑勺）。</summary>
        public static Sprite PlayerSprite(bool front)
        {
            Color32 skin = new Color32(0xE8, 0xC3, 0x9E, 0xFF);
            Color32 hair = new Color32(0x5A, 0x3C, 0x28, 0xFF);
            Color32 tunic = new Color32(0x3B, 0x6E, 0xA5, 0xFF);
            Color32 belt = new Color32(0x2A, 0x2A, 0x33, 0xFF);
            Color32 pants = new Color32(0x2F, 0x2F, 0x3A, 0xFF);
            Color32 boot = new Color32(0x1C, 0x1C, 0x22, 0xFF);
            Color32 eye = new Color32(0x1A, 0x1A, 0x1A, 0xFF);
            Color32 clear = new Color32(0, 0, 0, 0);

            return MakeSprite(16, 16, (x, y) =>
            {
                bool legColumn = (x >= 5 && x <= 6) || (x >= 9 && x <= 10);
                // 靴子只画在两条腿上，不能整行填充（否则会变成一条黑条）
                if (y <= 1 && legColumn) return boot;
                // 腿
                if (y <= 4 && legColumn) return pants;
                // 躯干（5..10 列，5..9 行）
                if (y >= 5 && y <= 9 && x >= 5 && x <= 10) return tunic;
                // 腰带
                if (y == 5 && x >= 5 && x <= 10) return belt;
                // 手臂
                if (y >= 6 && y <= 8 && (x == 3 || x == 4 || x == 11 || x == 12)) return skin;
                // 头部（5..10 列，10..14 行）
                if (y >= 10 && y <= 14 && x >= 5 && x <= 10)
                {
                    if (y >= 13) return hair;                 // 头发顶
                    if (x == 5 || x == 10) return hair;       // 两侧鬓角
                    if (front && y == 12 && (x == 6 || x == 9)) return eye; // 正面眼睛
                    return skin;
                }
                return clear;
            }, new Vector2(0.5f, 0.5f));
        }
    }
}
