// VictoryDialogUI.cs
// 作用：击败 Boss 后的结算弹窗——继续游玩（初始房重生）或返回主菜单（回大厅重开）。
// 技巧：uGUI 版放在 DialogLayer；打开时 timeScale=0 暂停。根节点显隐由 IsOpen 控制。
using TMPro;
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>Boss 击败弹窗（uGUI 版）。</summary>
    public class VictoryDialogUI : MonoBehaviour
    {
        public bool IsOpen { get; private set; }

        private GameBootstrap _boot;
        private bool _built;
        private GameObject _root;

        public void Open(GameBootstrap boot)
        {
            _boot = boot;
            IsOpen = true;
            Time.timeScale = 0f;
        }

        public void ContinueGame()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            if (_boot != null) _boot.ContinueAfterBoss();
        }

        public void MainMenu()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            if (_boot != null) _boot.RestartToLobby();
        }

        private void Update()
        {
            if (!IsOpen)
            {
                // 关闭后必须显式隐藏：uGUI 节点不会像 IMGUI 那样“不画就没了”
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }

            EnsureBuilt();
            if (_root != null && !_root.activeSelf) _root.SetActive(true);
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var uiRoot = UIRoot.Ensure(transform);
            var rt = UIBuilder.Node(uiRoot.DialogLayer, "VictoryDialog");
            UIRoot.Stretch(rt);
            _root = rt.gameObject;

            // 遮罩
            var dim = UIBuilder.Solid(rt, "Dim", new Color(0f, 0f, 0f, 0.7f));
            UIRoot.Stretch(dim.rectTransform);

            // 面板
            var panelRt = UIBuilder.Node(rt, "Panel");
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(240f, 132f);
            var panel = panelRt.gameObject.AddComponent<UnityEngine.UI.Image>();
            panel.sprite = UISprites.Panel;
            panel.type = UnityEngine.UI.Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1f;
            panel.raycastTarget = false;

            // 标题
            var titleRoot = UIBuilder.Node(panelRt, "Title");
            UIBuilder.PlaceTopCenter(titleRoot, 12f, 220f, 28f);
            var title = UIBuilder.Label(titleRoot, "Text", "击败 Boss！", 24f, UISprites.TextDark,
                TextAlignmentOptions.Center);
            UIRoot.Stretch(title.rectTransform);

            // 正文
            var bodyRoot = UIBuilder.Node(panelRt, "Body");
            UIBuilder.PlaceTopCenter(bodyRoot, 48f, 220f, 34f);
            var body = UIBuilder.Label(bodyRoot, "Text",
                "若选择继续游玩，将在初始房重生。\n返回主菜单将结束本局。",
                12f, UISprites.TextMutedDark, TextAlignmentOptions.Center);
            body.enableWordWrapping = true;
            UIRoot.Stretch(body.rectTransform);

            // 按钮
            var btnContinue = UIBuilder.TextButton(panelRt, "Continue", "继续游玩", 12f, out _, 104f, 26f);
            UIBuilder.PlaceTopLeft((UnityEngine.RectTransform)btnContinue.transform, 12f, 94f, 104f, 26f);
            btnContinue.onClick.AddListener(ContinueGame);

            var btnMenu = UIBuilder.TextButton(panelRt, "MainMenu", "返回主菜单", 12f, out _, 104f, 26f);
            UIBuilder.PlaceTopLeft((UnityEngine.RectTransform)btnMenu.transform, 124f, 94f, 104f, 26f);
            btnMenu.onClick.AddListener(MainMenu);

            _root.SetActive(IsOpen);
        }
    }
}
