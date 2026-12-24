// UIBuilder.cs
// 作用：uGUI 组件的统一构建入口——把“建 RectTransform / 贴皮肤 / 建文字 / 建按钮 / 建进度条”这些重复活收敛到一处，
//       保证迁移后的各界面尺寸、颜色、字体、九宫格样式完全一致。
// 技巧：所有尺寸都用 640×360 的 Canvas 单位；文字一律用像素字体资产，字号取整数（12 的倍数或半格）。
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kitbash.UI
{
    /// <summary>uGUI 构建工具。方法命名保持“建什么返回什么”，方便链式摆放。</summary>
    public static class UIBuilder
    {
        /// <summary>建一个纯 RectTransform 节点（不带任何图形）。</summary>
        public static RectTransform Node(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.localScale = Vector3.one;
            return rt;
        }

        /// <summary>把节点摆成“以父节点左上角为原点”的像素坐标（等同 IMGUI 的 Rect 用法）。</summary>
        public static RectTransform PlaceTopLeft(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>贴右上角，宽度固定。</summary>
        public static RectTransform PlaceTopRight(RectTransform rt, float x, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>贴底居中。</summary>
        public static RectTransform PlaceBottomCenter(RectTransform rt, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 0f);
            rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>顶部居中。</summary>
        public static RectTransform PlaceTopCenter(RectTransform rt, float y, float w, float h)
        {
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        /// <summary>九宫格面板/格子背景。</summary>
        public static Image Box(Transform parent, string name, Sprite sprite)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>纯色块（进度条填充、遮罩、分隔线）。</summary>
        public static Image Solid(Transform parent, string name, Color color)
        {
            var rt = Node(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UISprites.White;
            img.type = Image.Type.Simple;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        /// <summary>
        /// 像素字体文字。outline=true 时加 1 像素近黑描边（第十轮反馈 #6：用于直接压在明亮地图上的 HUD 文字，
        /// 位图字体着色器不支持 SDF 描边，这里由 UITextOutline 用 8 方向黑色副本垫底实现）。
        /// </summary>
        public static TMP_Text Label(Transform parent, string name, string text, float size, Color color,
            TextAlignmentOptions align = TextAlignmentOptions.TopLeft, bool outline = false)
        {
            var rt = Node(parent, name);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();

            var font = UIFont.Tmp;
            if (font != null) tmp.font = font;

            tmp.text = text;
            tmp.fontSize = size;
            tmp.color = color;
            tmp.alignment = align;
            tmp.enableWordWrapping = false;
            tmp.overflowMode = TextOverflowModes.Overflow;
            // 注意：不要开 extraPadding。位图字体（RASTER_HINTED）开了之后字形会被横向切片，
            // 实测还不如不开（反馈 #5 排障记录）。
            tmp.raycastTarget = false;
            // 像素字体不要额外加粗/斜体，也不要额外的字距
            tmp.fontStyle = FontStyles.Normal;
            tmp.richText = false;
            if (outline) rt.gameObject.AddComponent<UITextOutline>().Build();
            return tmp;
        }

        /// <summary>
        /// 进度条：外框 + 内填充，返回填充 Image（用 fillAmount 控制比例）。
        /// 填充用 Image.type = Filled，横向推进。
        /// </summary>
        public static Image Bar(Transform parent, string name, Color fillColor, out RectTransform root)
        {
            root = Node(parent, name);

            var back = Solid(root, "Back", new Color(0f, 0f, 0f, 0.72f));
            UIRoot.Stretch(back.rectTransform);

            var fill = Solid(root, "Fill", fillColor);
            var frt = fill.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.pivot = new Vector2(0f, 0.5f);
            frt.offsetMin = new Vector2(2f, 2f);
            frt.offsetMax = new Vector2(-2f, -2f);

            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 1f;

            return fill;
        }

        /// <summary>文本按钮：正常/悬停/按下的像素皮肤 + 文字。返回 Button 与文字组件。</summary>
        public static Button TextButton(Transform parent, string name, string label, float fontSize,
            out TMP_Text text, float width = 120f, float height = 20f)
        {
            var rt = Node(parent, name);
            rt.sizeDelta = new Vector2(width, height);

            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = UISprites.Button;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1f;

            var button = rt.gameObject.AddComponent<Button>();
            button.targetGraphic = img;
            // 全游戏所有 uGUI 按钮（主菜单/暂停/设置/角色面板/背包右键/商店/胜利弹窗）共用鼠标点击音效。
            button.onClick.AddListener(Sfx.PlayUiClick);

            var colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(1.12f, 1.12f, 1.15f, 1f);
            colors.pressedColor = new Color(0.78f, 0.78f, 0.82f, 1f);
            colors.selectedColor = Color.white;
            colors.disabledColor = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;

            // 按下/悬停换不同皮肤的观感：靠 ColorBlock 已经能区分，这里不再额外换 sprite

            text = Label(rt, "Text", label, fontSize, UISprites.TextMain, TextAlignmentOptions.Center);
            var trt = text.rectTransform;
            UIRoot.Stretch(trt);
            return button;
        }
    }
}
