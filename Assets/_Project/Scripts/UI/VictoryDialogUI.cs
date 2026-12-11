// VictoryDialogUI.cs
// 作用：击败 Boss 后的结算弹窗——继续游玩（初始房重生）或返回主菜单（当前回大厅重开）。
// 技巧：IMGUI 调试皮肤，M7 换成正式像素 UI；打开时 timeScale=0 暂停。
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>Boss 击败弹窗。</summary>
    public class VictoryDialogUI : MonoBehaviour
    {
        public bool IsOpen { get; private set; }

        private GameBootstrap _boot;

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

        private void OnGUI()
        {
            if (!IsOpen) return;

            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.7f));

            var box = new Rect(Screen.width * 0.5f - 300f, Screen.height * 0.5f - 130f, 600f, 260f);
            Fill(box, new Color(0.09f, 0.1f, 0.13f, 0.98f));
            Outline(box, new Color(0.45f, 0.48f, 0.56f, 1f));

            var title = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            title.normal.textColor = new Color(1f, 0.9f, 0.5f);
            GUI.Label(new Rect(box.x + 20f, box.y + 24f, box.width - 40f, 34f), "BOSS DEFEATED", title);

            var body = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            body.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            GUI.Label(new Rect(box.x + 30f, box.y + 76f, box.width - 60f, 60f),
                "Continue: respawn at the lobby.\nMain Menu: restart the run.", body);

            if (GUI.Button(new Rect(box.x + 40f, box.y + 180f, 240f, 46f), "CONTINUE"))
            {
                ContinueGame();
            }
            if (GUI.Button(new Rect(box.x + 320f, box.y + 180f, 240f, 46f), "MAIN MENU"))
            {
                MainMenu();
            }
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

