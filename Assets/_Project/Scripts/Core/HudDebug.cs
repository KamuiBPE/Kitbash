// HudDebug.cs
// 作用：M2 的临时调试 HUD，显示层数/种子/房间数/闪避次数，并在初始房提示操作方式。
// 技巧：OnGUI 不依赖 UI 层级和字体资源，正式 HUD 在 M7 按第九章替换。
using UnityEngine;
using Kitbash.Map;

namespace Kitbash
{
    /// <summary>临时 HUD，仅用于开发阶段验证，不参与正式 UI 布局。</summary>
    public class HudDebug : MonoBehaviour
    {
        private PlayerController _player;
        private GUIStyle _style;
        private string _info = "M2";
        private bool _inLobby;

        public void Bind(PlayerController player)
        {
            _player = player;
        }

        public void SetInfo(int layer, int seed, RoomGraph graph)
        {
            _info = string.Format("M2 | L{0} seed={1} rooms={2}", layer, seed, graph != null ? graph.Rooms.Count : 0);
        }

        public void SetLobby(bool inLobby)
        {
            _inLobby = inLobby;
        }

        private void OnGUI()
        {
            if (_player == null) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                _style.normal.textColor = Color.white;
            }

            string text;
            if (_inLobby)
            {
                text = "LOBBY | WASD move | walk to the right entrance and press F to enter the dungeon | F11 fullscreen";
            }
            else
            {
                text = string.Format(
                    "{0} | WASD move | Shift dodge ({1}/2) | INV: {2} | M map | F portal | F11 fullscreen",
                    _info,
                    _player.DodgeCharges,
                    _player.IsInvulnerable ? "YES" : "no");
            }

            GUI.Label(new Rect(10f, 8f, 1500f, 24f), text, _style);
        }
    }
}
