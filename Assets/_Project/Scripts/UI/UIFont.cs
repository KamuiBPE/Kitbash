// UIFont.cs
// 作用：统一加载像素中文字体（Ark Pixel 12px）并生成 IMGUI 样式，保证全 UI 字体一致。
// 技巧：字体放在 Resources/Fonts/ark12.ttf；找不到时回退系统字体，不至于整屏方框。
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>UI 字体与基础样式。</summary>
    public static class UIFont
    {
        private static Font _font;
        private static bool _loaded;

        public static Font Get()
        {
            if (_loaded) return _font;
            _loaded = true;
            _font = Resources.Load<Font>("Fonts/ark12");
            if (_font == null)
            {
                Debug.LogWarning("[UI] 未找到 Resources/Fonts/ark12.ttf，回退系统字体");
            }
            return _font;
        }

        public static GUIStyle Label(int size, Color? color = null, TextAnchor anchor = TextAnchor.UpperLeft)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                alignment = anchor,
                wordWrap = false
            };
            var font = Get();
            if (font != null) style.font = font;
            style.normal.textColor = color ?? new Color(0.92f, 0.93f, 0.96f);
            return style;
        }

        public static GUIStyle Button(int size)
        {
            var style = new GUIStyle(GUI.skin.button)
            {
                fontSize = size,
                alignment = TextAnchor.MiddleCenter
            };
            var font = Get();
            if (font != null) style.font = font;
            style.normal.textColor = new Color(0.95f, 0.95f, 0.98f);
            style.hover.textColor = new Color(1f, 0.95f, 0.6f);
            return style;
        }

        public static GUIStyle Title(int size)
        {
            var style = Label(size, new Color(1f, 0.9f, 0.55f));
            style.fontStyle = FontStyle.Bold;
            style.alignment = TextAnchor.MiddleCenter;
            return style;
        }
    }
}
