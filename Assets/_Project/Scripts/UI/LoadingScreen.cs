// LoadingScreen.cs
// 作用：加载动画——白屏 + 屏幕中央偏下的进度条 + “加载中…”，进入地牢/下一层/读档时短暂显示。
// 技巧：全部用 unscaledTime，即使 timeScale=0 也能推进；uGUI 版放在 OverlayLayer，保证盖在 HUD 之上。
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Kitbash.UI
{
    /// <summary>白屏加载条（uGUI 版）。</summary>
    [DefaultExecutionOrder(1000)]
    public class LoadingScreen : MonoBehaviour
    {
        public bool IsShowing { get; private set; }

        private float _duration = 0.7f;
        private float _elapsed;
        private bool _built;
        private GameObject _root;
        private Image _fill;

        public void Show(float duration = 0.7f)
        {
            _duration = Mathf.Max(0.2f, duration);
            _elapsed = 0f;
            IsShowing = true;
        }

        private void Update()
        {
            if (!IsShowing) return;

            _elapsed += Time.unscaledDeltaTime;
            if (_elapsed >= _duration) IsShowing = false;

            EnsureBuilt();
            if (_root != null && _root.activeSelf != IsShowing) _root.SetActive(IsShowing);
            if (_fill != null && _root != null && _root.activeSelf)
            {
                _fill.fillAmount = Mathf.Clamp01(_elapsed / _duration);
            }
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var uiRoot = UIRoot.Ensure(transform);
            var rt = UIBuilder.Node(uiRoot.OverlayLayer, "LoadingScreen");
            UIRoot.Stretch(rt);
            _root = rt.gameObject;

            // 纯白底：原版就是白屏
            var bg = UIBuilder.Solid(rt, "White", Color.white);
            UIRoot.Stretch(bg.rectTransform);

            // 提示文字（白底上用深灰，保证可读）
            var textRoot = UIBuilder.Node(rt, "Text");
            textRoot.anchorMin = textRoot.anchorMax = new Vector2(0.5f, 0.5f);
            textRoot.pivot = new Vector2(0.5f, 0.5f);
            textRoot.anchoredPosition = new Vector2(0f, 14f);
            textRoot.sizeDelta = new Vector2(200f, 16f);
            var label = UIBuilder.Label(textRoot, "Label", "加载中…", 12f,
                new Color(0.35f, 0.4f, 0.5f), TextAlignmentOptions.Center);
            UIRoot.Stretch(label.rectTransform);

            // 进度条：居中偏下
            var barRoot = UIBuilder.Node(rt, "Bar");
            barRoot.anchorMin = barRoot.anchorMax = new Vector2(0.5f, 0.5f);
            barRoot.pivot = new Vector2(0.5f, 0.5f);
            barRoot.anchoredPosition = new Vector2(0f, -16f);
            barRoot.sizeDelta = new Vector2(200f, 8f);

            var back = UIBuilder.Solid(barRoot, "Back", new Color(0.85f, 0.85f, 0.87f));
            UIRoot.Stretch(back.rectTransform);

            _fill = UIBuilder.Solid(barRoot, "Fill", new Color(0.25f, 0.45f, 0.75f));
            var frt = _fill.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.offsetMin = new Vector2(1f, 1f);
            frt.offsetMax = new Vector2(-1f, -1f);
            _fill.type = Image.Type.Filled;
            _fill.fillMethod = Image.FillMethod.Horizontal;
            _fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _fill.fillAmount = 0f;

            _root.SetActive(IsShowing);
        }
    }
}
