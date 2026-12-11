// HudDebug.cs
// 作用：M2/M3 的临时调试 HUD，显示层数/种子/角色面板数值/武器类型与操作提示。
// 技巧：OnGUI 不依赖 UI 层级和字体资源，正式 HUD 在 M7 按第九章替换。
using UnityEngine;
using Kitbash.Map;
using Kitbash.Weapons;

namespace Kitbash
{
    /// <summary>临时 HUD，仅用于开发阶段验证，不参与正式 UI 布局。</summary>
    public class HudDebug : MonoBehaviour
    {
        private PlayerController _player;
        private GUIStyle _style;
        private string _info = "M2";
        private bool _inLobby;
        private string _weaponInfo = "Weapon: Sword | ATK 5 | HP 20 | DEF 0% | ASPD 100%";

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

        /// <summary>按当前武器与宝石汇总出面板（基础值来自 4.2）。</summary>
        public void SetWeapon(WeaponRuntime weapon, WeaponType type)
        {
            if (weapon == null) return;
            _weaponInfo = string.Format(
                "Weapon: {0} | ATK {1} | HP {2} | DEF {3}% | ASPD {4}% | LS {5}%",
                type,
                5 + weapon.BonusAttack,
                20 + weapon.BonusHealth,
                weapon.BonusDefensePercent,
                100 + weapon.BonusAttackSpeedPercent,
                weapon.BonusLifestealPercent);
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
                text = "LOBBY | WASD move | F near rack = pick weapon | F at entrance = enter dungeon | F11 fullscreen";
            }
            else
            {
                text = string.Format(
                    "{0} | WASD move | Shift dodge ({1}/2) | M map | F portal | 1/2/3 weapon | F11",
                    _info,
                    _player.DodgeCharges);
            }

            GUI.Label(new Rect(10f, 8f, 1600f, 24f), text, _style);
            GUI.Label(new Rect(10f, 28f, 1600f, 24f), _weaponInfo, _style);
        }
    }
}
