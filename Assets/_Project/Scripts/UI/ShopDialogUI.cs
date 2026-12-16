// ShopDialogUI.cs
// 作用：购买确认对话框——F 打开，显示商品名称/词条/价格/金币，购买成交、取消关闭。
// 技巧：uGUI 版放在 DialogLayer；打开时 timeScale=0 暂停游戏（10.5）。
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.World;

namespace Kitbash.UI
{
    /// <summary>购买确认对话框（uGUI 版）。</summary>
    public class ShopDialogUI : MonoBehaviour
    {
        public ShopItem Current { get; private set; }
        public bool IsOpen { get; private set; }

        private string _message = string.Empty;
        private bool _built;
        private GameObject _root;
        private TMP_Text _nameText;
        private TMP_Text _detailText;
        private TMP_Text _priceText;
        private TMP_Text _messageText;

        public void Open(ShopItem item)
        {
            Current = item;
            IsOpen = true;
            _message = string.Empty;
            Time.timeScale = 0f;
        }

        public void Close()
        {
            IsOpen = false;
            Current = null;
            Time.timeScale = 1f;
        }

        /// <summary>点击购买：成交后自动关闭；失败保留并显示原因。</summary>
        public bool Buy()
        {
            if (Current == null) return false;
            bool ok = Current.TryBuy(out _message);
            if (ok) Close();
            return ok;
        }

        private void Update()
        {
            if (!IsOpen)
            {
                // 关闭后必须显式隐藏：uGUI 的节点不会像 IMGUI 那样“不画就没了”
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }

            if (Input.GetKeyDown(KeyCode.Escape)) { Close(); return; }

            EnsureBuilt();
            if (_root != null) { if (!_root.activeSelf) _root.SetActive(true); Refresh(); }
        }

        private void Refresh()
        {
            if (Current == null) return;

            _nameText.text = Current.Label;
            _detailText.text = Current.Detail;

            int gold = GameBootstrap.Instance != null ? GameBootstrap.Instance.Gold : 0;
            _priceText.text = string.Format("价格 {0} 金币    你的金币 {1}", Current.Price, gold);

            _messageText.text = _message;
            _messageText.gameObject.SetActive(!string.IsNullOrEmpty(_message));
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var uiRoot = UIRoot.Ensure(transform);
            var rt = UIBuilder.Node(uiRoot.DialogLayer, "ShopDialog");
            UIRoot.Stretch(rt);
            _root = rt.gameObject;

            var dim = UIBuilder.Solid(rt, "Dim", new Color(0f, 0f, 0f, 0.6f));
            UIRoot.Stretch(dim.rectTransform);

            var panelRt = UIBuilder.Node(rt, "Panel");
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(280f, 164f);
            var panel = panelRt.gameObject.AddComponent<Image>();
            panel.sprite = UISprites.Panel;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1f;
            panel.raycastTarget = false;

            var titleRoot = UIBuilder.Node(panelRt, "Title");
            UIBuilder.PlaceTopLeft(titleRoot, 14f, 10f, 120f, 28f);
            var title = UIBuilder.Label(titleRoot, "Text", "商店", 24f, UISprites.TextDark, TextAlignmentOptions.Left);
            UIRoot.Stretch(title.rectTransform);

            var nameRoot = UIBuilder.Node(panelRt, "ItemName");
            UIBuilder.PlaceTopLeft(nameRoot, 14f, 42f, 252f, 16f);
            _nameText = UIBuilder.Label(nameRoot, "Text", string.Empty, 12f, UISprites.TextDark,
                TextAlignmentOptions.Left);
            UIRoot.Stretch(_nameText.rectTransform);

            var detailRoot = UIBuilder.Node(panelRt, "ItemDetail");
            UIBuilder.PlaceTopLeft(detailRoot, 14f, 60f, 252f, 16f);
            _detailText = UIBuilder.Label(detailRoot, "Text", string.Empty, 12f, UISprites.TextMutedDark,
                TextAlignmentOptions.Left);
            UIRoot.Stretch(_detailText.rectTransform);

            var priceRoot = UIBuilder.Node(panelRt, "Price");
            UIBuilder.PlaceTopLeft(priceRoot, 14f, 82f, 252f, 16f);
            _priceText = UIBuilder.Label(priceRoot, "Text", string.Empty, 12f, UISprites.TextDark,
                TextAlignmentOptions.Left);
            UIRoot.Stretch(_priceText.rectTransform);

            var msgRoot = UIBuilder.Node(panelRt, "Message");
            UIBuilder.PlaceTopLeft(msgRoot, 14f, 100f, 252f, 16f);
            _messageText = UIBuilder.Label(msgRoot, "Text", string.Empty, 12f, new Color(0.62f, 0.12f, 0.10f),
                TextAlignmentOptions.Left);
            UIRoot.Stretch(_messageText.rectTransform);

            var btnBuy = UIBuilder.TextButton(panelRt, "Buy", "购买", 12f, out _, 110f, 26f);
            UIBuilder.PlaceTopLeft((RectTransform)btnBuy.transform, 14f, 126f, 110f, 26f);
            btnBuy.onClick.AddListener(() => Buy());

            var btnCancel = UIBuilder.TextButton(panelRt, "Cancel", "取消", 12f, out _, 110f, 26f);
            UIBuilder.PlaceTopLeft((RectTransform)btnCancel.transform, 156f, 126f, 110f, 26f);
            btnCancel.onClick.AddListener(Close);

            _root.SetActive(IsOpen);
        }
    }
}
