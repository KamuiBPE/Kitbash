// HudDebug.cs
// 作用：M1 的临时调试 HUD，用 IMGUI 显示移动/闪避/无敌状态与 F11 提示。
// 技巧：OnGUI 不依赖 UI 层级和字体资源，适合骨架阶段快速验证；M7 会整体替换成策划案第九章的正式 UI。
using UnityEngine;

namespace Kitbash
{
    /// <summary>临时 HUD，仅用于 M1 验证，不参与正式 UI 布局。</summary>
    public class HudDebug : MonoBehaviour
    {
        private PlayerController _player;
        private GUIStyle _style;

        public void Bind(PlayerController player)
        {
            _player = player;
        }

        private void OnGUI()
        {
            if (_player == null) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                _style.normal.textColor = Color.white;
            }

            string text = string.Format(
                "M1 | WASD move | Shift dodge ({0}/{1}) | INV: {2} | F11 fullscreen",
                _player.DodgeCharges,
                2,
                _player.IsInvulnerable ? "YES" : "no");

            GUI.Label(new Rect(10f, 8f, 900f, 24f), text, _style);
        }
    }
}
