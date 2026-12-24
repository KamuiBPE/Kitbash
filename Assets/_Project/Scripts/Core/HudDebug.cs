// HudDebug.cs
// 作用：局内 HUD——生命/技力/回血充能三条、面板数值、层数与金币、Boss 血条、蓄力条、交互提示、死亡提示。
// 技巧：v1.4 起从 IMGUI 迁到 uGUI（Canvas + TMP 像素字体）。Canvas 用 640×360 设计分辨率、整数像素缩放，
//       所以所有尺寸都按“游戏像素”书写，和 Pixel Perfect Camera 的网格对齐，不再是随屏幕高度浮动的 IMGUI 坐标。
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Combat;
using Kitbash.Map;
using Kitbash.UI;
using Kitbash.Weapons;

namespace Kitbash
{
    /// <summary>局内 HUD（uGUI 实现，对外 API 与 IMGUI 版一致）。</summary>
    public class HudDebug : MonoBehaviour
    {
        private PlayerController _player;
        private PlayerCombat _combat;
        private Health _bossHealth;
        private string _info = string.Empty;
        private bool _inLobby;
        private WeaponRuntime _weapon;
        private int _gold;
        private string _prompt = string.Empty;
        private bool _dying;

        public bool Visible = true;

        // ---- uGUI 部件 ----
        private bool _built;
        private RectTransform _hudRoot;
        private Image _hpFill, _techFill, _healFill, _chargeFill, _bossFill;
        private GameObject _chargeRoot, _bossRoot, _dyingRoot;
        private TMP_Text _hpText, _techText, _healText, _bossText;
        private TMP_Text _weaponLabel, _infoLabel, _goldLabel, _lobbyLabel, _promptLabel;
        private BuffHud _qBuffHud;
        public BuffHud QBuffHud => _qBuffHud;

        private const float BarsWidth = 90f;   // 反馈 #3：原来的 150 → 60%
        private const float BarHeight = 16f;   // 12 号数字的行高正好 16，再矮就会夹字
        private const float BarY2 = 23f;
        private const float BarY3 = 41f;
        // 本轮：蓄力条下移靠近角色。角色贴图32px高（中心上下各16px），条高6px；
        // 条底边距头顶12px ⇒ 条底边在角色中心上方28px，条顶边在34px（比原来48px下移14px）。
        public const float ChargeBarWidth = 34f;
        public const float ChargeBarHeight = 6f;
        public const float ActorHalfHeightPixels = 16f;
        public const float ChargeBarHeadGapPixels = 12f;
        public const float ChargeBarTopAboveActorPixels = ActorHalfHeightPixels + ChargeBarHeadGapPixels + ChargeBarHeight;
        public bool ChargeBarVisible => _chargeRoot != null && _chargeRoot.activeSelf;
        public Vector2 ChargeBarAnchoredPosition => _chargeRoot != null ? ((RectTransform)_chargeRoot.transform).anchoredPosition : Vector2.zero;

        public void Bind(PlayerController player) => _player = player;
        public void BindCombat(PlayerCombat combat) => _combat = combat;
        public void SetInfo(int layer, int seed, RoomGraph graph) => _info = "第 " + layer + " 层";
        public void SetLobby(bool inLobby) => _inLobby = inLobby;
        public void SetGold(int gold) => _gold = gold;
        public void SetPrompt(string prompt) => _prompt = prompt;
        public void SetBoss(Health boss) => _bossHealth = boss;
        public void SetDying(bool dying) => _dying = dying;

        /// <summary>测试用：右上角层数文本（-autotest 校验死亡后显示「初始房」）。</summary>
        public string LayerLabelText => _infoLabel != null ? _infoLabel.text : string.Empty;

        /// <summary>测试用：右上角金币文本。</summary>
        public string GoldLabelText => _goldLabel != null ? _goldLabel.text : string.Empty;

        public void SetWeapon(WeaponRuntime weapon, WeaponType type)
        {
            if (weapon == null) return;
            _weapon = weapon;
        }

        /// <summary>测试用：左上角血条下方显示的四个面板数值文本。</summary>
        public string WeaponStatsText => _weaponLabel != null ? _weaponLabel.text : string.Empty;

        /// <summary>
        /// 与背包界面 Stats 同一口径：攻击=5+加成攻击、防御与吸血为百分比加成、攻速=100%+加成攻速。
        /// HUD 每帧按实时 WeaponRuntime 重新格式化，装备/镶嵌/卸下宝石后立即同步，不再停留在旧缓存。
        /// </summary>
        public static string FormatWeaponStats(WeaponRuntime weapon)
        {
            if (weapon == null) return string.Empty;
            return string.Format("攻击 {0}   防御 {1}%   攻速 {2}%   吸血 {3}%",
                5 + weapon.BonusAttack,
                weapon.BonusDefensePercent,
                100 + weapon.BonusAttackSpeedPercent,
                weapon.BonusLifestealPercent);
        }

        private void Update()
        {
            // IMGUI 版靠“不绘制”隐藏，uGUI 必须显式关掉节点，否则背包/暂停时 HUD 会透在后面
            if (_hudRoot != null && _hudRoot.gameObject.activeSelf != Visible)
            {
                _hudRoot.gameObject.SetActive(Visible);
            }

            if (!Visible || _player == null) return;

            EnsureBuilt();
            RefreshDynamic();
        }

        /// <summary>首次需要时建出整棵 HUD 层级（挂在 UIRoot 的 HudLayer 下）。</summary>
        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var root = UIRoot.Ensure(transform);
            _hudRoot = UIBuilder.Node(root.HudLayer, "Hud");
            UIRoot.Stretch(_hudRoot);

            // 左上：生命 / 技力 / 回血充能
            // 反馈 #3：三条一样长、整体缩到原来的 60%，条内只显示数字不显示中文。
            // 像素字体的数字最小锐利字号是 12 Canvas 单位，所以条高取 14 刚好容得下数字。
            _hpFill = MakeBar("HpBar", 5f, 5f, BarsWidth, BarHeight, new Color(0.78f, 0.18f, 0.18f), out _hpText);
            _techFill = MakeBar("TechBar", 5f, BarY2, BarsWidth, BarHeight, new Color(0.28f, 0.55f, 0.95f), out _techText);
            _healFill = MakeBar("HealBar", 5f, BarY3, BarsWidth, BarHeight, new Color(0.95f, 0.6f, 0.2f), out _healText);

            // 面板数值
            var statsRoot = UIBuilder.Node(_hudRoot, "WeaponStats");
            UIBuilder.PlaceTopLeft(statsRoot, 5f, 63f, 320f, 16f);
            _weaponLabel = UIBuilder.Label(statsRoot, "Text", string.Empty, 12f, UISprites.TextMain,
                TextAlignmentOptions.Left, outline: true);
            UIRoot.Stretch(_weaponLabel.rectTransform);

            // 初始房操作提示
            var lobbyRoot = UIBuilder.Node(_hudRoot, "LobbyHint");
            UIBuilder.PlaceTopLeft(lobbyRoot, 5f, 81f, 500f, 16f);
            _lobbyLabel = UIBuilder.Label(lobbyRoot, "Text",
                "初始房：WASD 移动，F 选择武器 / 进入地牢", 12f, UISprites.TextMain, TextAlignmentOptions.Left, outline: true);
            UIRoot.Stretch(_lobbyLabel.rectTransform);

            // 右上：层数与金币（小地图下方）
            var infoRoot = UIBuilder.Node(_hudRoot, "LayerInfo");
            UIBuilder.PlaceTopRight(infoRoot, 96f, 62f, 110f, 16f);
            _infoLabel = UIBuilder.Label(infoRoot, "Text", string.Empty, 12f, UISprites.Accent,
                TextAlignmentOptions.Right, outline: true);
            UIRoot.Stretch(_infoLabel.rectTransform);

            var goldRoot = UIBuilder.Node(_hudRoot, "GoldInfo");
            UIBuilder.PlaceTopRight(goldRoot, 96f, 80f, 110f, 16f);
            _goldLabel = UIBuilder.Label(goldRoot, "Text", "金币 0", 12f, UISprites.Accent,
                TextAlignmentOptions.Right, outline: true);
            UIRoot.Stretch(_goldLabel.rectTransform);

            // 交互提示（底部居中）
            var promptRoot = UIBuilder.Node(_hudRoot, "Prompt");
            UIBuilder.PlaceBottomCenter(promptRoot, 34f, 470f, 28f);
            _promptLabel = UIBuilder.Label(promptRoot, "Text", string.Empty, 12f, new Color(1f, 0.9f, 0.4f),
                TextAlignmentOptions.Center, outline: true);
            UIRoot.Stretch(_promptLabel.rectTransform);

            // Boss 血条（顶部居中）
            var bossRoot = UIBuilder.Node(_hudRoot, "BossBar");
            UIBuilder.PlaceTopCenter(bossRoot, 5f, 267f, 17f);
            _bossRoot = bossRoot.gameObject;
            var bossBack = UIBuilder.Solid(bossRoot, "Back", new Color(0f, 0f, 0f, 0.72f));
            UIRoot.Stretch(bossBack.rectTransform);
            _bossFill = UIBuilder.Solid(bossRoot, "Fill", new Color(0.85f, 0.15f, 0.15f));
            var bfrt = _bossFill.rectTransform;
            bfrt.anchorMin = new Vector2(0f, 0f);
            bfrt.anchorMax = new Vector2(1f, 1f);
            bfrt.offsetMin = new Vector2(2f, 2f);
            bfrt.offsetMax = new Vector2(-2f, -2f);
            _bossFill.type = Image.Type.Filled;
            _bossFill.fillMethod = Image.FillMethod.Horizontal;
            _bossFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _bossText = UIBuilder.Label(bossRoot, "Text", string.Empty, 12f, Color.white,
                TextAlignmentOptions.Center, outline: true);
            UIRoot.Stretch(_bossText.rectTransform);
            _bossRoot.SetActive(false);

            // 蓄力条（跟随角色，世界坐标 → 屏幕坐标）
            var chargeRoot = UIBuilder.Node(_hudRoot, "ChargeBar");
            chargeRoot.anchorMin = chargeRoot.anchorMax = new Vector2(0f, 1f);
            chargeRoot.pivot = new Vector2(0f, 1f);
            chargeRoot.sizeDelta = new Vector2(ChargeBarWidth, ChargeBarHeight);
            _chargeRoot = chargeRoot.gameObject;
            var chargeBack = UIBuilder.Solid(chargeRoot, "Back", new Color(0f, 0f, 0f, 0.72f));
            UIRoot.Stretch(chargeBack.rectTransform);
            _chargeFill = UIBuilder.Solid(chargeRoot, "Fill", new Color(1f, 0.85f, 0.3f));
            var cfrt = _chargeFill.rectTransform;
            cfrt.anchorMin = new Vector2(0f, 0f);
            cfrt.anchorMax = new Vector2(1f, 1f);
            cfrt.offsetMin = new Vector2(1f, 1f);
            cfrt.offsetMax = new Vector2(-1f, -1f);
            _chargeFill.type = Image.Type.Filled;
            _chargeFill.fillMethod = Image.FillMethod.Horizontal;
            _chargeFill.fillOrigin = (int)Image.OriginHorizontal.Left;
            _chargeRoot.SetActive(false);

            // 死亡提示（不用 "你已倒下" 的描边，保持像素字体原样）
            var dyingRoot = UIBuilder.Node(_hudRoot, "Dying");
            dyingRoot.anchorMin = dyingRoot.anchorMax = new Vector2(0.5f, 0.5f);
            dyingRoot.pivot = new Vector2(0.5f, 0.5f);
            dyingRoot.anchoredPosition = new Vector2(0f, 34f);
            dyingRoot.sizeDelta = new Vector2(300f, 34f);
            _dyingRoot = dyingRoot.gameObject;
            var dyingText = UIBuilder.Label(dyingRoot, "Text", "你已倒下", 24f, new Color(0.95f, 0.2f, 0.2f),
                TextAlignmentOptions.Center, outline: true);
            UIRoot.Stretch(dyingText.rectTransform);
            _dyingRoot.SetActive(false);

            // 第四轮：Q 增益图标（底部居中、主题色液面、悬停说明）作为HUD子物体，跟HUD一同显隐/暂停。
            var buffGo = new GameObject("QBuffHud", typeof(RectTransform));
            buffGo.transform.SetParent(_hudRoot, false);
            _qBuffHud = buffGo.AddComponent<BuffHud>();
            _qBuffHud.Bind(_combat);
        }


        /// <summary>建一条带内嵌文字的条，返回填充 Image。</summary>
        private Image MakeBar(string name, float x, float y, float w, float h, Color color, out TMP_Text label)
        {
            var root = UIBuilder.Node(_hudRoot, name);
            UIBuilder.PlaceTopLeft(root, x, y, w, h);

            // 底框用格子图而不是纯黑：空条（比如回血 0/10）在暗色地板上也要看得见
            var back = UIBuilder.Box(root, "Back", UISprites.Slot);
            UIRoot.Stretch(back.rectTransform);

            var fill = UIBuilder.Solid(root, "Fill", color);
            var frt = fill.rectTransform;
            frt.anchorMin = new Vector2(0f, 0f);
            frt.anchorMax = new Vector2(1f, 1f);
            frt.offsetMin = new Vector2(1f, 1f);
            frt.offsetMax = new Vector2(-1f, -1f);
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;

            label = UIBuilder.Label(root, "Text", string.Empty, 12f, Color.white, TextAlignmentOptions.Center, outline: true);
            UIRoot.Stretch(label.rectTransform);
            return fill;
        }

        /// <summary>每帧刷新数值（IMGUI 版是每帧重画，这里改成改属性）。</summary>
        private void RefreshDynamic()
        {
            if (_hudRoot == null) return;
            if (_qBuffHud != null) _qBuffHud.Bind(_combat);

            if (_combat != null && _combat.Health != null)
            {
                _hpFill.fillAmount = Mathf.Clamp01(_combat.Health.Current / (float)_combat.Health.Max);
                // 反馈 #3：条内只要数字，不要中文
                _hpText.text = _combat.Health.Current + "/" + _combat.Health.Max;

                _techFill.fillAmount = Mathf.Clamp01(_combat.Tech / (float)_combat.MaxTech);
                _techText.text = _combat.Tech + "/" + _combat.MaxTech;

                _healFill.fillAmount = Mathf.Clamp01(_combat.HealEnergy / 10f);
                _healText.text = _combat.HealEnergy + "/10";

            }

            // 面板数值实时读取 WeaponRuntime（装备/宝石 Recalculate 后同一帧/下一帧就同步），与背包界面口径一致。
            var liveWeapon = _combat != null ? _combat.Weapon : null;
            if (liveWeapon == null) liveWeapon = _weapon;
            if (liveWeapon != null && _weaponLabel != null) _weaponLabel.text = FormatWeaponStats(liveWeapon);

            // 反馈 #4：初始房（含复活后）右上角不再残留「第 N 层」
            _infoLabel.text = _inLobby ? "初始房" : _info;
            _goldLabel.text = "金币 " + _gold;
            _lobbyLabel.gameObject.SetActive(_inLobby);
            _promptLabel.text = _prompt;
            _promptLabel.gameObject.SetActive(!string.IsNullOrEmpty(_prompt));

            // 蓄力条
            bool charging = _combat != null && _combat.IsCharging && Camera.main != null;
            _chargeRoot.SetActive(charging);
            if (charging)
            {
                _chargeFill.fillAmount = Mathf.Clamp01(_combat.ChargeRatio);
                Vector3 sp = Camera.main.WorldToScreenPoint(_player.transform.position
                    + Vector3.up * (ChargeBarTopAboveActorPixels / PixelArt.PPU));
                // 屏幕坐标（左下原点 / 像素）→ Canvas 坐标（左上原点 / 单位）
                float scale = Screen.height / UIRoot.DesignHeight;
                float cx = sp.x / scale;
                float cy = (Screen.height - sp.y) / scale;
                var rt = (RectTransform)_chargeRoot.transform;
                rt.anchoredPosition = new Vector2(cx - ChargeBarWidth * 0.5f, -cy);
            }

            // Boss 血条
            bool showBoss = _bossHealth != null && !_bossHealth.IsDead;
            if (_bossRoot.activeSelf != showBoss) _bossRoot.SetActive(showBoss);
            if (showBoss)
            {
                _bossFill.fillAmount = Mathf.Clamp01(_bossHealth.Current / (float)_bossHealth.Max);
                _bossText.text = string.Format("Boss {0} / {1}", _bossHealth.Current, _bossHealth.Max);
            }

            if (_dyingRoot.activeSelf != _dying) _dyingRoot.SetActive(_dying);
        }
    }
}
