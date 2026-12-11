// HudDebug.cs
// 作用：M7 的正式 HUD——血条/技力/回血充能、金币、层数、Boss 血条、蓄力条、交互提示，全中文像素字体。
// 技巧：IMGUI 直接绘制，尺寸按 1920×1080 设计后随屏幕高度缩放；数值居中显示，对应 9.3。
using UnityEngine;
using Kitbash.Weapons;
using Kitbash.Combat;
using Kitbash.Map;
using Kitbash.UI;

namespace Kitbash
{
    /// <summary>局内 HUD。</summary>
    public class HudDebug : MonoBehaviour
    {
        private PlayerController _player;
        private PlayerCombat _combat;
        private Health _bossHealth;
        private string _info = string.Empty;
        private bool _inLobby;
        private string _weaponInfo = string.Empty;
        private int _gold;
        private string _prompt = string.Empty;
        private bool _dying;

        public bool Visible = true;

        public void Bind(PlayerController player) => _player = player;
        public void BindCombat(PlayerCombat combat) => _combat = combat;
        public void SetInfo(int layer, int seed, RoomGraph graph) => _info = "第 " + layer + " 层";
        public void SetLobby(bool inLobby) => _inLobby = inLobby;
        public void SetGold(int gold) => _gold = gold;
        public void SetPrompt(string prompt) => _prompt = prompt;
        public void SetBoss(Health boss) => _bossHealth = boss;
        public void SetDying(bool dying) => _dying = dying;

        public void SetWeapon(WeaponRuntime weapon, WeaponType type)
        {
            if (weapon == null) return;
            _weaponInfo = string.Format("攻击 {0}  防御 {1}%  攻速 {2}%  吸血 {3}%",
                5 + weapon.BonusAttack,
                weapon.BonusDefensePercent,
                100 + weapon.BonusAttackSpeedPercent,
                weapon.BonusLifestealPercent);
        }

        private void OnGUI()
        {
            if (!Visible || _player == null) return;

            float scale = Screen.height / 1080f;
            var label = UIFont.Label(Mathf.RoundToInt(72f * scale));

            // 左上：生命 / 技力 / 回血充能
            if (_combat != null && _combat.Health != null)
            {
                Bar(new Rect(16f * scale, 20f * scale, 1040f * scale, 92f * scale),
                    _combat.Health.Current / (float)_combat.Health.Max,
                    new Color(0.78f, 0.18f, 0.18f),
                    string.Format("生命 {0} / {1}", _combat.Health.Current, _combat.Health.Max), scale);

                Bar(new Rect(16f * scale, 120f * scale, 1040f * scale, 78f * scale),
                    _combat.Tech / (float)_combat.MaxTech,
                    new Color(0.28f, 0.55f, 0.95f),
                    string.Format("技力 {0} / {1}", _combat.Tech, _combat.MaxTech), scale);

                Bar(new Rect(16f * scale, 206f * scale, 1240f * scale, 72f * scale),
                    _combat.HealEnergy / 10f,
                    new Color(0.95f, 0.6f, 0.2f),
                    string.Format("回血充能 {0} / 10  -  可回血 {1} 次", _combat.HealEnergy, _combat.HealCharges), scale);

                GUI.Label(new Rect(16f * scale, 288f * scale, 1600f * scale, 84f * scale), _weaponInfo, label);
            }

            // 小地图下方：层数 + 金币
            var infoStyle = UIFont.Label(Mathf.RoundToInt(72f * scale), new Color(0.95f, 0.9f, 0.6f));
            GUI.Label(new Rect(Screen.width - 330f * scale, 190f * scale, 320f * scale, 72f * scale), _info, infoStyle);
            GUI.Label(new Rect(Screen.width - 330f * scale, 266f * scale, 320f * scale, 72f * scale),
                "金币 " + _gold, infoStyle);

            if (_inLobby)
            {
                GUI.Label(new Rect(16f * scale, 380f * scale, 1600f * scale, 84f * scale),
                    "初始房：WASD 移动，F 选择武器 / 进入地牢", label);
            }

            // 交互提示
            if (!string.IsNullOrEmpty(_prompt))
            {
                var promptStyle = UIFont.Label(Mathf.RoundToInt(72f * scale), new Color(1f, 0.9f, 0.4f), TextAnchor.MiddleCenter);
                GUI.Label(new Rect(Screen.width * 0.5f - 700f * scale, Screen.height - 180f * scale,
                    1400f * scale, 96f * scale), _prompt, promptStyle);
            }

            // 蓄力条（跟随角色）
            if (_combat != null && _combat.IsCharging && Camera.main != null)
            {
                Vector3 sp = Camera.main.WorldToScreenPoint(_player.transform.position + Vector3.up * 1.5f);
                Bar(new Rect(sp.x - 80f * scale, Screen.height - sp.y, 160f * scale, 24f * scale),
                    _combat.ChargeRatio, new Color(1f, 0.85f, 0.3f), string.Empty, scale);
            }

            // Boss 血条
            if (_bossHealth != null && !_bossHealth.IsDead)
            {
                Bar(new Rect(Screen.width * 0.5f - 600f * scale, 12f * scale, 1200f * scale, 84f * scale),
                    _bossHealth.Current / (float)_bossHealth.Max,
                    new Color(0.85f, 0.15f, 0.15f),
                    string.Format("Boss {0} / {1}", _bossHealth.Current, _bossHealth.Max), scale);
            }

            if (_dying)
            {
                var style = UIFont.Label(Mathf.RoundToInt(144f * scale), new Color(0.95f, 0.2f, 0.2f), TextAnchor.MiddleCenter);
                style.fontStyle = FontStyle.Bold;
                GUI.Label(new Rect(0f, Screen.height * 0.36f, Screen.width, 180f * scale), "你已倒下", style);
            }
        }

        private static void Bar(Rect rect, float fill, Color color, string label, float scale)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.72f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);

            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x + 2f, rect.y + 2f,
                (rect.width - 4f) * Mathf.Clamp01(fill), rect.height - 4f), Texture2D.whiteTexture);
            GUI.color = old;

            if (string.IsNullOrEmpty(label)) return;
            var style = UIFont.Label(Mathf.RoundToInt(72f * scale), Color.white, TextAnchor.MiddleCenter);
            GUI.Label(rect, label, style);
        }
    }
}



