// HudDebug.cs
// 作用：M2–M4 的调试 HUD——层数/种子、武器面板、血条、技力、回血充能、蓄力条与操作提示。
// 技巧：IMGUI 直接画，不依赖 UI 资源；正式 HUD 在 M7 按第九章替换。
using UnityEngine;
using Kitbash.Map;
using Kitbash.Weapons;
using Kitbash.Combat;

namespace Kitbash
{
    /// <summary>临时 HUD，仅用于开发阶段验证。</summary>
    public class HudDebug : MonoBehaviour
    {
        private PlayerController _player;
        private PlayerCombat _combat;
        private GUIStyle _style;
        private string _info = "M4";
        private bool _inLobby;
        private string _weaponInfo = "Weapon: Sword | ATK 5 | HP 20 | DEF 0% | ASPD 100%";
        private int _gold;
        private string _prompt = string.Empty;
        private Health _bossHealth;
        private bool _dying;
        /// <summary>背包等全屏界面打开时隐藏 HUD，避免文字叠在一起。</summary>
        public bool Visible = true;

        public void Bind(PlayerController player)
        {
            _player = player;
        }

        public void BindCombat(PlayerCombat combat)
        {
            _combat = combat;
        }

        public void SetInfo(int layer, int seed, RoomGraph graph)
        {
            _info = string.Format("M4 | L{0} seed={1} rooms={2}", layer, seed, graph != null ? graph.Rooms.Count : 0);
        }

        public void SetLobby(bool inLobby)
        {
            _inLobby = inLobby;
        }

        public void SetGold(int gold)
        {
            _gold = gold;
        }

        public void SetPrompt(string prompt)
        {
            _prompt = prompt;
        }

        public void SetBoss(Health boss)
        {
            _bossHealth = boss;
        }

        public void SetDying(bool dying)
        {
            _dying = dying;
        }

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
            if (!Visible || _player == null) return;

            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 14 };
                _style.normal.textColor = Color.white;
            }

            string text;
            if (_inLobby)
            {
                text = "LOBBY | WASD move | F near rack = pick weapon | F at entrance = enter dungeon | F11";
            }
            else
            {
                text = string.Format(
                    "{0} | WASD | LMB attack | RMB heavy(hold) | Q/E skills | R heal | B bag | M map | F portal | F11",
                    _info);
            }

            GUI.Label(new Rect(10f, 8f, 1700f, 24f), text, _style);
            GUI.Label(new Rect(10f, 28f, 1700f, 24f), _weaponInfo, _style);
            GUI.Label(new Rect(620f, 28f, 400f, 24f), "GOLD " + _gold, _style);

            if (!string.IsNullOrEmpty(_prompt))
            {
                var promptStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 18,
                    alignment = TextAnchor.MiddleCenter
                };
                promptStyle.normal.textColor = new Color(1f, 0.9f, 0.4f);
                GUI.Label(new Rect(Screen.width * 0.5f - 300f, Screen.height - 96f, 600f, 30f), _prompt, promptStyle);
            }

            if (_combat != null && _combat.Health != null && !_inLobby)
            {
                DrawBar(new Rect(10f, 54f, 300f, 16f),
                    _combat.Health.Current / (float)_combat.Health.Max,
                    new Color(0.80f, 0.25f, 0.25f),
                    string.Format("HP {0}/{1}", _combat.Health.Current, _combat.Health.Max));

                DrawBar(new Rect(10f, 74f, 300f, 12f),
                    _combat.Tech / (float)_combat.MaxTech,
                    new Color(0.30f, 0.60f, 1f),
                    string.Format("TECH {0}/{1}", _combat.Tech, _combat.MaxTech));

                GUI.Label(new Rect(320f, 50f, 700f, 24f),
                    string.Format("Heal charges {0}  |  charge {1}/10  |  INV {2}  |  Holy {3}",
                        _combat.HealCharges, _combat.HealEnergy,
                        _combat.IsInvulnerable ? "YES" : "no",
                        _combat.HolyStance ? "YES" : "no"),
                    _style);

                // 蓄力条：跟随角色头顶（10.3 的简化版）
                if (_combat.IsCharging && Camera.main != null)
                {
                    Vector3 sp = Camera.main.WorldToScreenPoint(_player.transform.position + Vector3.up * 1.5f);
                    var bar = new Rect(sp.x - 32f, Screen.height - sp.y, 64f, 10f);
                    DrawBar(bar, _combat.ChargeRatio, new Color(1f, 0.85f, 0.3f), "");
                }

                // Boss 血条（9.3）：只在 Boss 战出现
                if (_bossHealth != null && !_bossHealth.IsDead)
                {
                    var bossBar = new Rect(Screen.width * 0.5f - 300f, 24f, 600f, 22f);
                    DrawBar(bossBar, _bossHealth.Current / (float)_bossHealth.Max,
                        new Color(0.85f, 0.15f, 0.15f),
                        string.Format("BOSS {0} / {1}", _bossHealth.Current, _bossHealth.Max));
                }
            }

            if (_dying)
            {
                var style = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 44,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleCenter
                };
                style.normal.textColor = new Color(1f, 0.25f, 0.25f);
                GUI.Label(new Rect(0f, Screen.height * 0.5f - 40f, Screen.width, 80f), "YOU DIED", style);
            }
        }

        private static void DrawBar(Rect rect, float fill, Color color, string label)
        {
            GUI.color = new Color(0f, 0f, 0f, 0.7f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 1f, rect.y + 1f, (rect.width - 2f) * Mathf.Clamp01(fill), rect.height - 2f),
                Texture2D.whiteTexture);

            GUI.color = Color.white;
            if (!string.IsNullOrEmpty(label))
            {
                GUI.Label(rect, label, new GUIStyle(GUI.skin.label) { fontSize = 11, alignment = TextAnchor.MiddleCenter });
            }
        }
    }
}

