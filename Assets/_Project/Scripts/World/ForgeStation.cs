// ForgeStation.cs
// 锻造房交互：中央圆形魔法阵 + 上方精致铁砧；玩家走近按F打开神器锻造界面。
using UnityEngine;

namespace Kitbash.World
{
    public static class ForgeVisuals
    {
        private static Sprite _circle, _anvil;

        public static Sprite MagicCircle()
        {
            if (_circle != null) return _circle;
            Color32 clear = new Color32(0, 0, 0, 0);
            _circle = PixelArt.MakeSprite(96, 96, (x, y) =>
            {
                float dx = x - 47.5f, dy = y - 47.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Atan2(dy, dx);
                if (d > 46f) return clear;
                // 外圈与内圈金橙色符环，半透明蓝紫底光；偶数段符纹用角度分布，像素硬边。
                if (d > 42.5f && d <= 46f) return new Color32(255, 174, 68, (byte)(d > 44.8f ? 180 : 235));
                if (d > 39f && d <= 40.5f) return new Color32(157, 119, 255, 205);
                int rune = Mathf.FloorToInt((a + Mathf.PI) / (Mathf.PI * 2f) * 48f);
                if (d > 35f && d < 38.5f && (rune % 3 != 0)) return new Color32(255, 212, 124, 220);
                if (d > 24f && d <= 28f)
                {
                    // 六芒星：两条反向等边三角形边界
                    float tri = Mathf.Abs(Mathf.Sin(a * 3f + Mathf.PI * 0.5f));
                    if (Mathf.Abs(d - (25.5f + (tri > 0.48f ? 1.8f : -1.8f))) < 1.0f)
                        return new Color32(255, 224, 142, 190);
                }
                if (d < 22f && d > 20f) return new Color32(128, 185, 255, 145);
                if (d < 31f) return new Color32(74, 57, 148, 30);
                return new Color32(96, 68, 173, 18);
            }, new Vector2(0.5f, 0.5f));
            return _circle;
        }

        public static Sprite Anvil()
        {
            if (_anvil != null) return _anvil;
            Color32 clear = new Color32(0, 0, 0, 0);
            _anvil = PixelArt.MakeSprite(36, 26, (x, y) =>
            {
                Color32 dark = new Color32(42, 55, 83, 255);
                Color32 body = new Color32(104, 133, 172, 255);
                Color32 light = new Color32(180, 215, 244, 255);
                Color32 gold = new Color32(236, 170, 73, 255);
                // 顶部宽砧面（左侧延成尖角，右侧小方尾）
                if (y == 20 && x >= 1 && x <= 31) return light;
                if (y >= 17 && y <= 19 && x >= 2 && x <= 32) return body;
                if (y >= 13 && y <= 16 && x >= 9 && x <= 24) return (x < 13 ? light : body);
                if (y >= 9 && y <= 12 && x >= 14 && x <= 19) return body;
                if (y >= 6 && y <= 8 && x >= 10 && x <= 23) return dark;
                if (y >= 3 && y <= 8 && x >= 16 && x <= 19) return gold;
                if (y >= 1 && y <= 4 && x >= 11 && x <= 24) return dark;
                if (y == 2 && x >= 12 && x <= 23) return body;
                if (y == 0 && x >= 12 && x <= 23) return dark;
                return clear;
            }, new Vector2(0.5f, 0.45f));
            return _anvil;
        }
    }

    public class ForgeStation : InteractableBase
    {
        public override Vector2 Position => transform.position;
        public override string Prompt => "F: 神器锻造";
        public override void Interact()
        {
            if (GameBootstrap.Instance != null) GameBootstrap.Instance.OpenForge();
        }
    }
}
