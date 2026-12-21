// UIFont.cs
// 作用：uGUI + TMP 的像素字体入口。
// 技巧：字体资产由 Editor/UiAssetBuilder 从 Ark Pixel 12px 的 ark12.ttf 烘焙（12px、RASTER_HINTED、动态图集），
//       放在 Resources/UI/ArkPixel12。IMGUI 时代的 GUIStyle 辅助方法已随 OnGUI 一起移除。
// 字形注意：ark12.ttf（Ark Pixel 12px Prop zh-Hans 2026.11.10）不含 U+6BC1「毁」（及「毀/燬/譭」），
//       界面文案不要用「销毁」，统一写「丢弃」；新增中文文案前先确认字库有对应字形，否则 TMP 会画成 □ 方框。
using TMPro;
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>UI 字体与颜色常量。</summary>
    public static class UIFont
    {
        private static TMP_FontAsset _tmp;
        private static bool _tmpLoaded;

        /// <summary>
        /// uGUI + TMP 用的像素字体资产。
        /// 字号取 12 或 12 的整数倍时与字体原生像素 1:1，最锐利；非整数倍会发虚。
        /// </summary>
        public static TMP_FontAsset Tmp
        {
            get
            {
                if (_tmpLoaded) return _tmp;
                _tmpLoaded = true;
                _tmp = Resources.Load<TMP_FontAsset>("UI/ArkPixel12");
                if (_tmp == null)
                {
                    Debug.LogWarning("[UI] 未找到 Resources/UI/ArkPixel12.asset，TMP 文字会退化成默认字体");
                }
                return _tmp;
            }
        }
    }
}
