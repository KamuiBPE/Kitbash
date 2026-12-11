// MenuUI.cs
// 作用：M7 的主菜单、暂停、设置、角色面板——全部中文像素字体，统一 1920×1080 设计坐标缩放。
// 技巧：用 GameBootstrap.Phase 驱动界面切换；打开时游戏 timeScale=0，只有 UI 响应。
using UnityEngine;

namespace Kitbash.UI
{
    /// <summary>菜单类界面统一入口。</summary>
    public class MenuUI : MonoBehaviour
    {
        private GameBootstrap _boot;
        private float _scale = 1f;
        private string _toast = string.Empty;
        private float _toastUntil;

        public void Bind(GameBootstrap boot)
        {
            _boot = boot;
        }

        public void Toast(string message)
        {
            _toast = message;
            _toastUntil = Time.unscaledTime + 2f;
        }

        private void OnGUI()
        {
            if (_boot == null) return;
            _scale = Screen.height / 1080f;

            switch (_boot.Phase)
            {
                case GameBootstrap.GamePhase.MainMenu:
                    DrawMainMenu();
                    break;
                case GameBootstrap.GamePhase.Paused:
                    DrawPause();
                    break;
                case GameBootstrap.GamePhase.Settings:
                    DrawSettings();
                    break;
                case GameBootstrap.GamePhase.CharacterPanel:
                    DrawCharacterPanel();
                    break;
            }

            if (!string.IsNullOrEmpty(_toast) && Time.unscaledTime < _toastUntil)
            {
                var style = UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(1f, 0.9f, 0.5f), TextAnchor.MiddleCenter);
                GUI.Label(Rect(660f, 980f, 600f, 40f), _toast, style);
            }
        }

        // ---------------- 主菜单（9.2） ----------------

        private void DrawMainMenu()
        {
            FillScreen(new Color(0.04f, 0.05f, 0.08f, 1f));

            GUI.Label(Rect(460f, 140f, 1000f, 100f), "Kitbash", UIFont.Title(Mathf.RoundToInt(72f * _scale)));
            GUI.Label(Rect(460f, 230f, 1000f, 40f), "杀戮拼装 · 2D 像素动作 Roguelike",
                UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(0.7f, 0.75f, 0.85f), TextAnchor.MiddleCenter));

            bool hasSave = _boot.HasSave;

            if (Button(Rect(760f, 380f, 400f, 64f), "开始", 24))
            {
                if (hasSave) _boot.ContinueGame();
                else _boot.StartNewGame();
            }

            if (Button(Rect(760f, 460f, 400f, 64f), hasSave ? "继续" : "新游戏", 24))
            {
                if (hasSave) _boot.ContinueGame();
                else _boot.StartNewGame();
            }

            if (Button(Rect(760f, 540f, 400f, 64f), "设置", 24))
            {
                _boot.OpenSettings();
            }

            if (Button(Rect(760f, 620f, 400f, 64f), "退出", 24))
            {
                _boot.QuitGame();
            }

            GUI.Label(Rect(0f, 1010f, 1920f, 40f),
                hasSave ? "检测到存档：继续将从上次手动保存处开始" : "无存档：开始新游戏",
                UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(0.55f, 0.6f, 0.7f), TextAnchor.MiddleCenter));

            // 字体自检：与 HUD 相同的字符串，用于排查花屏
            GUI.Label(Rect(200f, 880f, 1520f, 40f),
                "技力 20 / 20   回血充能 3 / 10   攻击 5   防御 0%   第 1 层   金币 0",
                UIFont.Label(Mathf.RoundToInt(24f * _scale), Color.white));
            GUI.Label(Rect(200f, 920f, 1520f, 40f),
                "部件背包 5 × 10   装备（首 / 中 / 后 / 末）   宝石背包 5 × 10   点击物品选中",
                UIFont.Label(Mathf.RoundToInt(24f * _scale), Color.white));
        }

        // ---------------- 暂停（9.4） ----------------

        private void DrawPause()
        {
            FillScreen(new Color(0f, 0f, 0f, 0.65f));
            Panel(Rect(660f, 200f, 600f, 680f));
            GUI.Label(Rect(660f, 220f, 600f, 60f), "暂停", UIFont.Title(Mathf.RoundToInt(48f * _scale)));

            if (Button(Rect(760f, 330f, 400f, 60f), "继续", 24)) _boot.Resume();
            if (Button(Rect(760f, 410f, 400f, 60f), "保存", 24)) _boot.SaveGame();
            if (Button(Rect(760f, 490f, 400f, 60f), "设置", 24)) _boot.OpenSettings();
            if (Button(Rect(760f, 570f, 400f, 60f), "主菜单", 24)) _boot.ReturnToMainMenu();
            if (Button(Rect(760f, 650f, 400f, 60f), "退出", 24)) _boot.QuitGame();
        }

        // ---------------- 设置（9.5） ----------------

        private void DrawSettings()
        {
            FillScreen(new Color(0.03f, 0.04f, 0.07f, 0.96f));
            Panel(Rect(360f, 140f, 1200f, 800f));
            GUI.Label(Rect(360f, 160f, 1200f, 60f), "设置 · 按键说明", UIFont.Title(Mathf.RoundToInt(36f * _scale)));

            string[,] keys =
            {
                { "移动", "W A S D / 方向键" },
                { "闪避", "Shift" },
                { "普通攻击", "鼠标左键" },
                { "重击 / 蓄力", "鼠标右键" },
                { "技能一", "Q" },
                { "技能二", "E" },
                { "回血", "R" },
                { "背包", "B" },
                { "大地图", "M" },
                { "角色面板", "C" },
                { "交互 / 确定", "F / 空格" },
                { "暂停 / 返回", "Esc" },
                { "全屏切换", "F11" }
            };

            for (int i = 0; i < keys.GetLength(0); i++)
            {
                int col = i / 7;
                int row = i % 7;
                float x = 480f + col * 520f;
                float y = 260f + row * 62f;
                GUI.Label(Rect(x, y, 220f, 40f), keys[i, 0],
                    UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(0.85f, 0.88f, 0.95f)));
                GUI.Label(Rect(x + 220f, y, 280f, 40f), keys[i, 1],
                    UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(0.6f, 0.85f, 1f)));
            }

            GUI.Label(Rect(480f, 760f, 960f, 40f), "本 Demo 无声音，暂不支持改键。",
                UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(0.6f, 0.65f, 0.75f)));

            if (Button(Rect(760f, 830f, 400f, 60f), "返回", 24)) _boot.CloseSettings();
        }

        // ---------------- 角色面板（9.7） ----------------

        private void DrawCharacterPanel()
        {
            FillScreen(new Color(0f, 0f, 0f, 0.6f));
            Panel(Rect(560f, 220f, 800f, 620f));
            GUI.Label(Rect(560f, 240f, 800f, 60f), "角色面板", UIFont.Title(Mathf.RoundToInt(36f * _scale)));

            var weapon = _boot.Weapon;
            var health = _boot.Combat != null ? _boot.Combat.Health : null;
            int maxHp = health != null ? health.Max : 20;
            int atk = 5 + (weapon != null ? weapon.BonusAttack : 0);
            int def = weapon != null ? weapon.BonusDefensePercent : 0;
            int aspd = 100 + (weapon != null ? weapon.BonusAttackSpeedPercent : 0);
            int ls = weapon != null ? weapon.BonusLifestealPercent : 0;

            string[] labels = { "生命", "攻击", "攻速", "防御", "吸血" };
            string[] values = { maxHp.ToString(), atk.ToString(), aspd + "%", def + "%", ls + "%" };
            Color[] colors =
            {
                new Color(0.85f, 0.3f, 0.3f),
                new Color(0.95f, 0.6f, 0.3f),
                new Color(0.5f, 0.85f, 0.4f),
                new Color(0.9f, 0.85f, 0.4f),
                new Color(0.4f, 0.7f, 0.95f)
            };

            for (int i = 0; i < 5; i++)
            {
                float y = 340f + i * 76f;
                Fill(Rect(700f, y, 24f, 24f), colors[i]);
                GUI.Label(Rect(750f, y - 8f, 200f, 40f), labels[i],
                    UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(0.85f, 0.88f, 0.95f)));
                GUI.Label(Rect(1000f, y - 8f, 240f, 40f), values[i],
                    UIFont.Label(Mathf.RoundToInt(24f * _scale), new Color(1f, 0.95f, 0.7f)));
            }

            if (Button(Rect(760f, 740f, 400f, 58f), "关闭 (C / Esc)", 22)) _boot.ToggleCharacterPanel();
        }

        // ---------------- 绘制工具 ----------------

        private Rect Rect(float x, float y, float w, float h)
        {
            return new Rect(x * _scale, y * _scale, w * _scale, h * _scale);
        }

        private bool Button(Rect r, string text, int size)
        {
            return GUI.Button(r, text, UIFont.Button(Mathf.RoundToInt(size * _scale)));
        }

        private void Panel(Rect r)
        {
            Fill(r, new Color(0.08f, 0.09f, 0.12f, 0.98f));
            Outline(r, new Color(0.42f, 0.45f, 0.55f));
        }

        private void FillScreen(Color c)
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), c);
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
            Fill(new Rect(r.x, r.y, r.width, 2f), c);
            Fill(new Rect(r.x, r.yMax - 2f, r.width, 2f), c);
            Fill(new Rect(r.x, r.y, 2f, r.height), c);
            Fill(new Rect(r.xMax - 2f, r.y, 2f, r.height), c);
        }
    }
}
