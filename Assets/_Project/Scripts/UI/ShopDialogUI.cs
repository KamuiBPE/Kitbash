// ShopDialogUI.cs
// 作用：M5 的购买确认对话框——F 打开，显示商品信息/价格/金币，BUY 成交、CANCEL 关闭。
// 技巧：打开时 timeScale=0 暂停游戏（10.5）；对话框本身用 IMGUI，不依赖正式 UI 资源。
using UnityEngine;
using Kitbash.World;

namespace Kitbash.UI
{
    /// <summary>购买确认对话框。</summary>
    public class ShopDialogUI : MonoBehaviour
    {
        public ShopItem Current { get; private set; }
        public bool IsOpen { get; private set; }

        private string _message = string.Empty;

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

        /// <summary>点击 BUY：成交后自动关闭；失败保留并显示原因。</summary>
        public bool Buy()
        {
            if (Current == null) return false;
            bool ok = Current.TryBuy(out _message);
            if (ok) Close();
            return ok;
        }

        private void Update()
        {
            if (IsOpen && Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private void OnGUI()
        {
            if (!IsOpen || Current == null) return;

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.6f));

            var box = new Rect(Screen.width * 0.5f - 260f, Screen.height * 0.5f - 120f, 520f, 240f);
            Fill(box, new Color(0.09f, 0.1f, 0.13f, 0.98f));
            Outline(box, new Color(0.45f, 0.48f, 0.56f, 1f));

            var title = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
            title.normal.textColor = new Color(0.95f, 0.92f, 0.8f);
            GUI.Label(new Rect(box.x + 20f, box.y + 16f, 480f, 30f), "SHOP", title);

            GUI.Label(new Rect(box.x + 20f, box.y + 60f, 480f, 24f), Current.Label, Style(16));
            GUI.Label(new Rect(box.x + 20f, box.y + 86f, 480f, 24f), Current.Detail, Style(14));
            GUI.Label(new Rect(box.x + 20f, box.y + 116f, 480f, 24f),
                string.Format("PRICE {0}G    YOUR GOLD {1}", Current.Price, GameBootstrap.Instance != null ? GameBootstrap.Instance.Gold : 0),
                Style(14));

            if (!string.IsNullOrEmpty(_message))
            {
                var msg = Style(14);
                msg.normal.textColor = new Color(1f, 0.6f, 0.4f);
                GUI.Label(new Rect(box.x + 20f, box.y + 142f, 480f, 24f), _message, msg);
            }

            if (GUI.Button(new Rect(box.x + 20f, box.y + 180f, 220f, 40f), "BUY"))
            {
                Buy();
            }
            if (GUI.Button(new Rect(box.x + 280f, box.y + 180f, 220f, 40f), "CANCEL"))
            {
                Close();
            }
        }

        private static GUIStyle Style(int size)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size }; if (UIFont.Get() != null) style.font = UIFont.Get(); if (UIFont.Get() != null) style.font = UIFont.Get();
            style.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            return style;
        }

        private static void Fill(Rect r, Color c)
        {
            Color old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Outline(Rect r, Color c)
        {
            Fill(new Rect(r.x, r.y, r.width, 1), c);
            Fill(new Rect(r.x, r.yMax - 1, r.width, 1), c);
            Fill(new Rect(r.x, r.y, 1, r.height), c);
            Fill(new Rect(r.xMax - 1, r.y, 1, r.height), c);
        }
    }
}

