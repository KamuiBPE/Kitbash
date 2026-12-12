// UIFont.cs
// 作用：统一加载像素中文字体（Ark Pixel 12px）并生成 IMGUI 样式，保证全 UI 字体一致。
// 技巧：字体放在 Resources/Fonts/ark12.ttf；找不到时回退系统字体，不至于整屏方框。
using TMPro;
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>UI 字体与基础样式。</summary>
    public static class UIFont
    {
        private static Font _font;
        private static bool _loaded;

        private static TMP_FontAsset _tmp;
        private static bool _tmpLoaded;

        /// <summary>
        /// uGUI + TMP 用的像素字体资产（由 Editor/UiAssetBuilder 从 ark12.ttf 烘焙，12px RASTER）。
        /// 字号取 12 或整数倍时与字体原生像素 1:1，最锐利。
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

        /// <summary>
        /// 预热动态字体图集：把 UI 会用到的汉字在各档字号下先请求一遍，
        /// 避免运行中 IMGUI 绘制时字体图集重建导致文字花屏。
        /// </summary>
        public static void Warmup()
        {
            var font = Get();
            if (font == null) return;

            const string chars =
                "生命技力回血充能攻击防御攻速吸血第层金币初始房暂停设置角色面板开始新游戏继续退出" +
                "背包部件宝石装备首中后末商店购买取消销毁出售价格你的已满不足击败返回主菜单" +
                "若选择继续游玩将在初始房重生本局加载中检测到存档从上次手动保存处无新游戏" +
                "移动闪避普通重击蓄力技能一二交互确定全屏切换声音暂不支持改键关闭地图" +
                "杀戮拼装像素动作自机角色面板生命攻击攻速防御吸血";

            int[] sizes = { 12, 24, 36, 48, 72 };
            for (int i = 0; i < sizes.Length; i++)
            {
                font.RequestCharactersInTexture(chars, sizes[i]);
            }

            // 动态字体在居中排版时会出现半像素偏移，用双线性采样避免 Point 采样造成的笔画错位
            if (font.material != null && font.material.mainTexture != null)
            {
                font.material.mainTexture.filterMode = FilterMode.Bilinear;
            }
        }
    }
}
