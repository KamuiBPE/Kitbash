// UITextOutline.cs
// 作用：给像素位图字体加黑色描边（第十轮反馈 #6：HUD 文字压在高饱和地图上可读性弱）。
// 技巧：项目用的是 TMP 的位图着色器（TMP_Bitmap-Mobile），不支持 SDF 的 _OutlineWidth，所以换思路：
//       在主文字后面按 8 个方向各放一份同样内容的纯黑副本（同一父节点、排在主文字前面），
//       LateUpdate 时把主文字的文本/字号/对齐/RectTransform 同步过去，视觉上就是 1 个 UI 像素的黑边。
using TMPro;
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>像素字体黑色描边：用 8 份同步的黑色文字副本垫底，不改字体烘焙方式、不需要 SDF。</summary>
    [RequireComponent(typeof(TMP_Text))]
    public class UITextOutline : MonoBehaviour
    {
        /// <summary>描边厚度：1 个 Canvas 单位 = 位图字体的 1 个原生像素（1080p 下 3 个屏幕像素）。</summary>
        public const float Thickness = 1f;

        /// <summary>描边颜色：近黑，避免纯黑过于生硬。</summary>
        public static readonly Color32 OutlineColor = new Color32(0x09, 0x0B, 0x12, 0xFF);

        /// <summary>八个邻接方向（上、下、左、右、四个斜角）。</summary>
        private static readonly Vector2[] Offsets =
        {
            new Vector2(-Thickness, 0f), new Vector2(Thickness, 0f),
            new Vector2(0f, -Thickness), new Vector2(0f, Thickness),
            new Vector2(-Thickness, -Thickness), new Vector2(-Thickness, Thickness),
            new Vector2(Thickness, -Thickness), new Vector2(Thickness, Thickness)
        };

        private readonly TMP_Text[] _copies = new TMP_Text[8];
        private TMP_Text _source;
        private RectTransform _sourceRt;
        private bool _built;

        /// <summary>由 UIBuilder.Label 在属性设置完后调用：在主文字的同级下创建 8 份黑色副本并排在它后面渲染。</summary>
        public void Build()
        {
            if (_built) return;
            _built = true;
            _source = GetComponent<TMP_Text>();
            _sourceRt = (RectTransform)transform;

            Transform parent = transform.parent;
            if (parent == null) return;

            for (int i = 0; i < Offsets.Length; i++)
            {
                var go = new GameObject(name + "_Outline" + i, typeof(RectTransform));
                var rt = (RectTransform)go.transform;
                rt.SetParent(parent, false);

                var copy = go.AddComponent<TextMeshProUGUI>();
                copy.font = _source.font;
                copy.fontSize = _source.fontSize;
                copy.alignment = _source.alignment;
                copy.fontStyle = FontStyles.Normal;
                copy.textWrappingMode = _source.textWrappingMode;
                copy.overflowMode = _source.overflowMode;
                copy.richText = false;
                copy.raycastTarget = false;
                copy.color = OutlineColor;
                copy.text = string.Empty;

                // 插到主文字前一位 → 先画黑色描边，再画主文字盖在上面
                rt.SetSiblingIndex(_sourceRt.GetSiblingIndex());
                _copies[i] = copy;
            }
            Sync();
        }

        private void OnEnable()
        {
            if (_built) Sync();
        }

        private void OnDisable()
        {
            // 主文字被单独 SetActive(false) 时 LateUpdate 不会再跑，必须在这里主动藏掉副本
            HideCopies();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _copies.Length; i++)
            {
                if (_copies[i] != null) Destroy(_copies[i].gameObject);
                _copies[i] = null;
            }
        }

        private void LateUpdate()
        {
            if (_built) Sync();
        }

        /// <summary>把主文字的当前状态同步到 8 份黑色副本。</summary>
        private void Sync()
        {
            if (_source == null) _source = GetComponent<TMP_Text>();
            bool visible = _source != null && _source.enabled && isActiveAndEnabled && !string.IsNullOrEmpty(_source.text);
            Color mainColor = _source != null ? _source.color : Color.white;
            Color outline = OutlineColor;
            outline.a = mainColor.a;

            for (int i = 0; i < _copies.Length; i++)
            {
                var copy = _copies[i];
                if (copy == null) continue;
                if (copy.gameObject.activeSelf != visible) copy.gameObject.SetActive(visible);
                if (!visible) continue;

                if (copy.text != _source.text) copy.text = _source.text;
                if (copy.font != _source.font) copy.font = _source.font;
                if (!Mathf.Approximately(copy.fontSize, _source.fontSize)) copy.fontSize = _source.fontSize;
                copy.alignment = _source.alignment;
                copy.fontStyle = _source.fontStyle;
                copy.textWrappingMode = _source.textWrappingMode;
                copy.overflowMode = _source.overflowMode;
                copy.richText = _source.richText;
                copy.characterSpacing = _source.characterSpacing;
                copy.wordSpacing = _source.wordSpacing;
                copy.lineSpacing = _source.lineSpacing;
                copy.paragraphSpacing = _source.paragraphSpacing;
                if (copy.color != outline) copy.color = outline;

                RectTransform src = _sourceRt;
                RectTransform dst = copy.rectTransform;
                dst.anchorMin = src.anchorMin;
                dst.anchorMax = src.anchorMax;
                dst.pivot = src.pivot;
                dst.sizeDelta = src.sizeDelta;
                dst.anchoredPosition = src.anchoredPosition + Offsets[i];
                dst.localRotation = src.localRotation;
                dst.localScale = src.localScale;
            }
        }

        private void HideCopies()
        {
            for (int i = 0; i < _copies.Length; i++)
            {
                var copy = _copies[i];
                if (copy != null && copy.gameObject.activeSelf) copy.gameObject.SetActive(false);
            }
        }
    }
}
