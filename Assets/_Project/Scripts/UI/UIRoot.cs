// UIRoot.cs
// 作用：uGUI 的根 Canvas 与分层容器。把 IMGUI 换成 Canvas 之后，Pipeline / 编辑器都能读到 UI 层级。
// 技巧：Canvas 用 Constant Pixel Size + 整数缩放因子（round(屏高/360)），这样 1 Canvas 单位恒等于
//       整数个屏幕像素，与 Pixel Perfect Camera 的 640×360 像素网格对齐，UI 不会被拉到半像素上而发虚。
using UnityEngine;
using UnityEngine.UI;

namespace Kitbash.UI
{
    /// <summary>UI 根：一个 Overlay Canvas + 三层容器（HUD / 对话 / 覆盖层）。</summary>
    [DefaultExecutionOrder(-500)]
    public class UIRoot : MonoBehaviour
    {
        /// <summary>设计分辨率：与游戏的 640×360 像素网格一致（UI 示例线框 320×180 的 2 倍）。</summary>
        public const float DesignWidth = 640f;
        public const float DesignHeight = 360f;

        private static UIRoot _instance;

        private Canvas _canvas;
        private CanvasScaler _scaler;

        /// <summary>局内 HUD 与常驻信息。</summary>
        public RectTransform HudLayer { get; private set; }

        /// <summary>背包/商店/胜利等模态对话框。</summary>
        public RectTransform DialogLayer { get; private set; }

        /// <summary>加载白屏、死亡提示等最上层。</summary>
        public RectTransform OverlayLayer { get; private set; }

        /// <summary>取（必要时创建）UI 根。parent 为空时挂在场景根上。</summary>
        public static UIRoot Ensure(Transform parent = null)
        {
            if (_instance != null) return _instance;

            var go = new GameObject("UI");
            if (parent != null) go.transform.SetParent(parent, false);

            _instance = go.AddComponent<UIRoot>();
            _instance.Build();
            return _instance;
        }

        /// <summary>切场景/重开时清掉静态引用，避免指向已销毁对象。</summary>
        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Build()
        {
            _canvas = gameObject.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // 覆盖层不参与排序，靠 sibling 顺序控制前后
            _canvas.sortingOrder = 100;

            _scaler = gameObject.AddComponent<CanvasScaler>();
            _scaler.uiScaleMode = CanvasScaler.ScaleMode.ConstantPixelSize;
            _scaler.referencePixelsPerUnit = 1f;   // 与 UISprites 的 PPU=1 对应

            gameObject.AddComponent<GraphicRaycaster>();

            // uGUI 的点击必须靠 EventSystem 派发；场景里原本只有 Bootstrap，这里补一个
            if (UnityEngine.EventSystems.EventSystem.current == null)
            {
                var es = new GameObject("EventSystem");
                es.transform.SetParent(transform, false);
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            HudLayer = CreateLayer("HudLayer");
            DialogLayer = CreateLayer("DialogLayer");
            OverlayLayer = CreateLayer("OverlayLayer");

            ApplyScale();
        }

        private RectTransform CreateLayer(string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(transform, false);
            Stretch(rt);
            return rt;
        }

        /// <summary>当前生效的整数缩放因子（1 Canvas 单位 = ScaleFactor 个屏幕像素）。</summary>
        public static float ScaleFactor =>
            _instance != null && _instance._scaler != null && _instance._scaler.scaleFactor > 0f
                ? _instance._scaler.scaleFactor
                : 1f;

        /// <summary>屏幕像素坐标（左下原点）→ Canvas 坐标（左上原点）。</summary>
        public static Vector2 ScreenToCanvas(Vector2 screenPos)
        {
            float k = ScaleFactor;
            return new Vector2(screenPos.x / k, (Screen.height - screenPos.y) / k);
        }

        /// <summary>把 RectTransform 拉满父容器。</summary>
        public static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = Vector2.zero;
        }

        private void Update()
        {
            ApplyScale();
        }

        /// <summary>按屏幕高度取整数缩放因子，保证 UI 像素永远落在整屏幕像素上。</summary>
        private void ApplyScale()
        {
            if (_scaler == null) return;

            float raw = Screen.height / DesignHeight;
            float snapped = Mathf.Max(1f, Mathf.Round(raw));
            if (!Mathf.Approximately(_scaler.scaleFactor, snapped))
            {
                _scaler.scaleFactor = snapped;
            }
        }
    }
}
