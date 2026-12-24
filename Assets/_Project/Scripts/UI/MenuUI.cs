// MenuUI.cs
// 作用：主菜单、暂停、设置、角色面板四屏，外加上屏 toast 提示。
// 第六轮（v1.13）：
//   #14 整体改成浅蓝灰配色（面板浅蓝、深色字），和背包 UI 同一套色；
//   #15 主菜单左右加点东西：左边一把随机的 34px 完整武器（白色柔光），右边三颗随机宝石（各自主题色柔光），
//       上下缓慢漂浮（正弦：两端慢、中间快）。
// 技巧：uGUI 版一次性把四屏都建好，按 GameBootstrap.Phase 切换根节点显隐；
//       坐标统一按 640×360 的 Canvas 单位书写（≈ 1080p 像素 ÷3），字号只用 12 的倍数以保持像素锐利。
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Weapons;

namespace Kitbash.UI
{
    /// <summary>菜单类界面统一入口（uGUI 版）。</summary>
    public class MenuUI : MonoBehaviour
    {
        private GameBootstrap _boot;
        private string _toast = string.Empty;
        private float _toastUntil;

        private bool _built;
        private GameObject _mainRoot, _pauseRoot, _settingsRoot, _characterRoot;
        private TMP_Text _toastLabel;
        private TMP_Text _saveHint;
        private TMP_Text _charHp, _charAtk, _charAspd, _charDef, _charLifesteal;
        private TMP_Text _startButtonText;
        private UnityEngine.UI.Slider _sfxSlider;
        private TMP_Text _sfxValueLabel;
        public UnityEngine.UI.Slider SfxSlider => _sfxSlider;
        public string SfxValueText => _sfxValueLabel != null ? _sfxValueLabel.text : string.Empty;

        public void Bind(GameBootstrap boot)
        {
            _boot = boot;
        }

        public void Toast(string message)
        {
            _toast = message;
            _toastUntil = Time.unscaledTime + 2f;
        }

        private void Update()
        {
            if (_boot == null) return;

            EnsureBuilt();

            var phase = _boot.Phase;
            SetActive(_mainRoot, phase == GameBootstrap.GamePhase.MainMenu);
            SetActive(_pauseRoot, phase == GameBootstrap.GamePhase.Paused);
            SetActive(_settingsRoot, phase == GameBootstrap.GamePhase.Settings);
            SetActive(_characterRoot, phase == GameBootstrap.GamePhase.CharacterPanel);

            if (phase == GameBootstrap.GamePhase.MainMenu) RefreshMainMenu();
            if (phase == GameBootstrap.GamePhase.CharacterPanel) RefreshCharacterPanel();

            bool showToast = !string.IsNullOrEmpty(_toast) && Time.unscaledTime < _toastUntil;
            if (_toastLabel != null)
            {
                if (_toastLabel.gameObject.activeSelf != showToast) _toastLabel.gameObject.SetActive(showToast);
                if (showToast) _toastLabel.text = _toast;
            }
        }

        private static void SetActive(GameObject go, bool active)
        {
            if (go != null && go.activeSelf != active) go.SetActive(active);
        }

        // ---------------- 主菜单（9.2） ----------------

        private void RefreshMainMenu()
        {
            // “开始 / 继续 / 新游戏” 的文案随存档状态变化
            bool hasSave = _boot.HasSave;
            if (_startButtonText != null) _startButtonText.text = hasSave ? "继续" : "新游戏";
            if (_saveHint != null)
            {
                _saveHint.text = hasSave ? "检测到存档：继续将从上次手动保存处开始" : "无存档：开始新游戏";
            }
        }

        private void BuildMainMenu(Transform parent)
        {
            var root = UIBuilder.Node(parent, "MainMenu");
            UIRoot.Stretch(root);
            _mainRoot = root.gameObject;

            // 第六轮反馈 #14：浅蓝灰底
            var bg = UIBuilder.Solid(root, "Bg", new Color(0.72f, 0.78f, 0.90f, 1f));
            UIRoot.Stretch(bg.rectTransform);

            // 第六轮反馈 #15：左右装饰（武器 / 宝石，带柔光与上下漂浮）
            BuildMainMenuDecor(root);

            var titleRoot = UIBuilder.Node(root, "Title");
            UIBuilder.PlaceTopCenter(titleRoot, 44f, 333f, 34f);
            var title = UIBuilder.Label(titleRoot, "Text", "Kitbash", 24f, UISprites.TextDark, TextAlignmentOptions.Center);
            UIRoot.Stretch(title.rectTransform);

            var subRoot = UIBuilder.Node(root, "Subtitle");
            UIBuilder.PlaceTopCenter(subRoot, 80f, 333f, 14f);
            var sub = UIBuilder.Label(subRoot, "Text", "杀戮拼装 · 2D 像素动作 Roguelike", 12f,
                UISprites.TextMutedDark, TextAlignmentOptions.Center);
            UIRoot.Stretch(sub.rectTransform);

            var start = UIBuilder.TextButton(root, "Start", "开始", 12f, out _, 134f, 21f);
            UIBuilder.PlaceTopCenter((RectTransform)start.transform, 127f, 134f, 21f);
            start.onClick.AddListener(() => { if (_boot.HasSave) _boot.ContinueGame(); else _boot.StartNewGame(); });

            var second = UIBuilder.TextButton(root, "NewOrContinue", "新游戏", 12f, out _startButtonText, 134f, 21f);
            UIBuilder.PlaceTopCenter((RectTransform)second.transform, 154f, 134f, 21f);
            second.onClick.AddListener(() => { if (_boot.HasSave) _boot.ContinueGame(); else _boot.StartNewGame(); });

            var settings = UIBuilder.TextButton(root, "Settings", "设置", 12f, out _, 134f, 21f);
            UIBuilder.PlaceTopCenter((RectTransform)settings.transform, 181f, 134f, 21f);
            settings.onClick.AddListener(() => _boot.OpenSettings());

            var quit = UIBuilder.TextButton(root, "Quit", "退出", 12f, out _, 134f, 21f);
            UIBuilder.PlaceTopCenter((RectTransform)quit.transform, 208f, 134f, 21f);
            quit.onClick.AddListener(() => _boot.QuitGame());

            var hintRoot = UIBuilder.Node(root, "SaveHint");
            UIBuilder.PlaceBottomCenter(hintRoot, 8f, 500f, 14f);
            _saveHint = UIBuilder.Label(hintRoot, "Text", string.Empty, 12f, UISprites.TextMutedDark,
                TextAlignmentOptions.Center);
            UIRoot.Stretch(_saveHint.rectTransform);
        }

        // ---------------- 主菜单装饰（反馈 #15） ----------------

        private void BuildMainMenuDecor(Transform root)
        {
            var rng = new System.Random(System.Environment.TickCount);

            // 左：随机一把完整的武器，按 34px 的 首 / 中 / 后 / 末 竖着拼成一把
            var weaponType = WeaponCatalog.AllWeaponTypes[rng.Next(WeaponCatalog.AllWeaponTypes.Length)];
            var weaponRoot = UIBuilder.Node(root, "DecorWeapon");
            weaponRoot.anchorMin = weaponRoot.anchorMax = new Vector2(0.5f, 0.5f);
            weaponRoot.pivot = new Vector2(0.5f, 0.5f);
            weaponRoot.anchoredPosition = new Vector2(-212f, 2f);
            weaponRoot.sizeDelta = new Vector2(40f, 142f);

            PartSlot[] order = { PartSlot.Head, PartSlot.Mid, PartSlot.Rear, PartSlot.Tip };
            for (int i = 0; i < 4; i++)
            {
                var sprite = WeaponCatalog.LoadSprite(weaponType, order[i], 34);
                if (sprite == null) continue;
                float y = 51f - i * 34f;   // 首在最上、末在最下
                // 白色柔光（边缘泛白）：两层放大半透明的同形状
                DecorImage(weaponRoot, sprite, new Vector2(0f, y), 34f * 1.55f, new Color(1f, 1f, 1f, 0.07f));
                DecorImage(weaponRoot, sprite, new Vector2(0f, y), 34f * 1.28f, new Color(1f, 1f, 1f, 0.15f));
                DecorImage(weaponRoot, sprite, new Vector2(0f, y), 34f, Color.white);
            }
            AddBobber(weaponRoot, 10f, 3.4f, 0f);

            // 右：随机三颗宝石竖排，发光用各自主题色
            float[] ys = { 70f, 0f, -70f };
            for (int i = 0; i < 3; i++)
            {
                var gem = (GemType)rng.Next(8);
                var sprite = PixelArt.GemSprite(gem);
                if (sprite == null) continue;
                Color theme = GemTheme(gem);

                var gemRoot = UIBuilder.Node(root, "DecorGem" + i);
                gemRoot.anchorMin = gemRoot.anchorMax = new Vector2(0.5f, 0.5f);
                gemRoot.pivot = new Vector2(0.5f, 0.5f);
                gemRoot.anchoredPosition = new Vector2(212f, ys[i]);
                gemRoot.sizeDelta = new Vector2(36f, 36f);

                DecorImage(gemRoot, sprite, Vector2.zero, 32f * 1.75f, new Color(theme.r, theme.g, theme.b, 0.22f));
                DecorImage(gemRoot, sprite, Vector2.zero, 32f * 1.35f, new Color(theme.r, theme.g, theme.b, 0.35f));
                DecorImage(gemRoot, sprite, Vector2.zero, 32f, Color.white);
                AddBobber(gemRoot, 8f, 2.9f, i * 1.2f);
            }
        }

        private static Image DecorImage(Transform parent, Sprite sprite, Vector2 pos, float size, Color color)
        {
            var rt = UIBuilder.Node(parent, "Img");
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            img.preserveAspect = true;
            img.transform.SetAsFirstSibling();   // 柔光层放到主图后面
            return img;
        }

        private static Color GemTheme(GemType gem)
        {
            switch (gem)
            {
                case GemType.Attack: return new Color(1f, 0.55f, 0.15f);
                case GemType.Defense: return new Color(0.75f, 0.80f, 0.90f);
                case GemType.Health: return new Color(1f, 0.25f, 0.30f);
                case GemType.AttackSpeed: return new Color(0.30f, 0.60f, 1f);
                case GemType.Lifesteal: return new Color(1f, 0.45f, 0.75f);
                case GemType.Alchemy: return new Color(1f, 0.85f, 0.25f);
                case GemType.Chaos: return new Color(0.65f, 0.35f, 1f);
                default: return new Color(0.35f, 0.90f, 1f);
            }
        }

        private static void AddBobber(RectTransform rt, float amplitude, float period, float phase)
        {
            var bobber = rt.gameObject.AddComponent<Bobber>();
            bobber.Init(rt, amplitude, period, phase);
        }

        /// <summary>上下漂浮：sin 位移，起点/终点慢、中间快；用 unscaledTime 让主菜单暂停时也在动。</summary>
        public class Bobber : MonoBehaviour
        {
            private RectTransform _rt;
            private float _baseY;
            private float _amplitude;
            private float _speed;
            private float _phase;

            public void Init(RectTransform rt, float amplitude, float period, float phase)
            {
                _rt = rt;
                _baseY = rt.anchoredPosition.y;
                _amplitude = amplitude;
                _speed = Mathf.PI * 2f / Mathf.Max(0.2f, period);
                _phase = phase;
            }

            private void Update()
            {
                if (_rt == null) return;
                Vector2 p = _rt.anchoredPosition;
                p.y = _baseY + _amplitude * Mathf.Sin(Time.unscaledTime * _speed + _phase);
                _rt.anchoredPosition = p;
            }
        }

        // ---------------- 暂停（9.4） ----------------

        private void BuildPause(Transform parent)
        {
            var root = UIBuilder.Node(parent, "Pause");
            UIRoot.Stretch(root);
            _pauseRoot = root.gameObject;

            var dim = UIBuilder.Solid(root, "Dim", new Color(0f, 0f, 0f, 0.5f));
            UIRoot.Stretch(dim.rectTransform);

            var panelRt = UIBuilder.Node(root, "Panel");
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(200f, 227f);
            var panel = panelRt.gameObject.AddComponent<Image>();
            panel.sprite = UISprites.Panel;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1f;
            panel.raycastTarget = false;

            var titleRoot = UIBuilder.Node(panelRt, "Title");
            UIBuilder.PlaceTopCenter(titleRoot, 10f, 180f, 28f);
            var title = UIBuilder.Label(titleRoot, "Text", "暂停", 24f, UISprites.TextDark, TextAlignmentOptions.Center);
            UIRoot.Stretch(title.rectTransform);

            AddPanelButton(panelRt, "Resume", "继续", 44f, () => _boot.Resume());
            AddPanelButton(panelRt, "Save", "保存", 72f, () => _boot.SaveGame());
            AddPanelButton(panelRt, "Settings", "设置", 100f, () => _boot.OpenSettings());
            AddPanelButton(panelRt, "MainMenu", "主菜单", 128f, () => _boot.ReturnToMainMenu());
            AddPanelButton(panelRt, "Quit", "退出", 156f, () => _boot.QuitGame());
        }

        private static void AddPanelButton(Transform panel, string name, string label, float y, UnityEngine.Events.UnityAction action)
        {
            var btn = UIBuilder.TextButton(panel, name, label, 12f, out _, 134f, 20f);
            UIBuilder.PlaceTopCenter((RectTransform)btn.transform, y, 134f, 20f);
            btn.onClick.AddListener(action);
        }

        // ---------------- 设置（9.5） ----------------

        private void BuildSettings(Transform parent)
        {
            var root = UIBuilder.Node(parent, "Settings");
            UIRoot.Stretch(root);
            _settingsRoot = root.gameObject;

            // 第六轮反馈 #14：设置页同样改成浅蓝灰底
            var bg = UIBuilder.Solid(root, "Bg", new Color(0.72f, 0.78f, 0.90f, 1f));
            UIRoot.Stretch(bg.rectTransform);

            var panelRt = UIBuilder.Node(root, "Panel");
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(400f, 267f);
            var panel = panelRt.gameObject.AddComponent<Image>();
            panel.sprite = UISprites.Panel;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1f;
            panel.raycastTarget = false;

            var titleRoot = UIBuilder.Node(panelRt, "Title");
            UIBuilder.PlaceTopCenter(titleRoot, 8f, 360f, 28f);
            var title = UIBuilder.Label(titleRoot, "Text", "设置 · 音量与按键", 24f, UISprites.TextDark,
                TextAlignmentOptions.Center);
            UIRoot.Stretch(title.rectTransform);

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
                float x = 16f + col * 176f;
                float y = 44f + row * 21f;
                float w = col == 0 ? 164f : 204f;

                var cell = UIBuilder.Node(panelRt, "Key" + i);
                UIBuilder.PlaceTopLeft(cell, x, y, w, 16f);
                var label = UIBuilder.Label(cell, "Text", keys[i, 0] + "   " + keys[i, 1], 12f,
                    UISprites.TextDark, TextAlignmentOptions.Left);
                UIRoot.Stretch(label.rectTransform);
            }

            // 第六轮：音效音量滑块。默认75%对应此前听到的原始大小，可降低或提高到100%。
            var volLabelRt = UIBuilder.Node(panelRt, "SfxVolumeLabel");
            UIBuilder.PlaceTopLeft(volLabelRt, 16f, 194f, 80f, 18f);
            var volLabel = UIBuilder.Label(volLabelRt, "Text", "音效音量", 12f, UISprites.TextDark, TextAlignmentOptions.Left);
            UIRoot.Stretch(volLabel.rectTransform);
            var sliderRt = UIBuilder.PlaceTopLeft(UIBuilder.Node(panelRt, "SfxVolumeSlider"), 96f, 196f, 190f, 16f);
            sliderRt.gameObject.AddComponent<CanvasGroup>(); // 仅作为可交互图形容器，无额外视觉
            var track = UIBuilder.Solid(sliderRt, "Track", new Color(0.24f, 0.31f, 0.46f, 1f));
            track.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(0f, 8f);
            track.rectTransform.anchoredPosition = Vector2.zero;
            track.raycastTarget = true;
            var fillArea = UIBuilder.Node(sliderRt, "Fill Area");
            UIRoot.Stretch(fillArea);
            fillArea.offsetMin = new Vector2(0f, 4f);
            fillArea.offsetMax = new Vector2(0f, -4f);
            var fill = UIBuilder.Solid(fillArea, "Fill", new Color(0.38f, 0.68f, 1f, 1f));
            UIRoot.Stretch(fill.rectTransform);
            var handleArea = UIBuilder.Node(sliderRt, "Handle Slide Area");
            UIRoot.Stretch(handleArea);
            handleArea.offsetMin = new Vector2(4f, 0f);
            handleArea.offsetMax = new Vector2(-4f, 0f);
            var handle = UIBuilder.Solid(handleArea, "Handle", new Color(1f, 0.88f, 0.45f, 1f));
            handle.rectTransform.sizeDelta = new Vector2(10f, 16f);
            handle.raycastTarget = true;
            _sfxSlider = sliderRt.gameObject.AddComponent<UnityEngine.UI.Slider>();
            _sfxSlider.fillRect = fill.rectTransform;
            _sfxSlider.handleRect = handle.rectTransform;
            _sfxSlider.targetGraphic = handle;
            _sfxSlider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;
            _sfxSlider.minValue = 0f;
            _sfxSlider.maxValue = 1f;
            _sfxSlider.wholeNumbers = false;
            _sfxSlider.value = Sfx.VolumeSetting;
            var valueRt = UIBuilder.Node(panelRt, "SfxVolumeValue");
            UIBuilder.PlaceTopLeft(valueRt, 296f, 194f, 70f, 18f);
            _sfxValueLabel = UIBuilder.Label(valueRt, "Text", Mathf.RoundToInt(Sfx.VolumeSetting * 100f) + "%", 12f,
                UISprites.TextDark, TextAlignmentOptions.Left);
            UIRoot.Stretch(_sfxValueLabel.rectTransform);
            _sfxSlider.onValueChanged.AddListener(v =>
            {
                Sfx.SetVolume(v);
                if (_sfxValueLabel != null) _sfxValueLabel.text = Mathf.RoundToInt(v * 100f) + "%";
            });

            var back = UIBuilder.TextButton(panelRt, "Back", "返回", 12f, out _, 134f, 22f);
            UIBuilder.PlaceTopCenter((RectTransform)back.transform, 226f, 134f, 22f);
            back.onClick.AddListener(() => _boot.CloseSettings());
        }

        // ---------------- 角色面板（9.7） ----------------

        private void BuildCharacterPanel(Transform parent)
        {
            var root = UIBuilder.Node(parent, "CharacterPanel");
            UIRoot.Stretch(root);
            _characterRoot = root.gameObject;

            var dim = UIBuilder.Solid(root, "Dim", new Color(0f, 0f, 0f, 0.5f));
            UIRoot.Stretch(dim.rectTransform);

            var panelRt = UIBuilder.Node(root, "Panel");
            panelRt.anchorMin = panelRt.anchorMax = new Vector2(0.5f, 0.5f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(267f, 207f);
            var panel = panelRt.gameObject.AddComponent<Image>();
            panel.sprite = UISprites.Panel;
            panel.type = Image.Type.Sliced;
            panel.pixelsPerUnitMultiplier = 1f;
            panel.raycastTarget = false;

            var titleRoot = UIBuilder.Node(panelRt, "Title");
            UIBuilder.PlaceTopCenter(titleRoot, 6f, 240f, 28f);
            var title = UIBuilder.Label(titleRoot, "Text", "角色面板", 24f, UISprites.TextDark,
                TextAlignmentOptions.Center);
            UIRoot.Stretch(title.rectTransform);

            string[] labels = { "生命", "攻击", "攻速", "防御", "吸血" };
            Color[] colors =
            {
                new Color(0.85f, 0.3f, 0.3f),
                new Color(0.95f, 0.6f, 0.3f),
                new Color(0.5f, 0.85f, 0.4f),
                new Color(0.9f, 0.85f, 0.4f),
                new Color(0.4f, 0.7f, 0.95f)
            };

            var valueFields = new TMP_Text[5];
            for (int i = 0; i < 5; i++)
            {
                float y = 40f + i * 25f;

                var chip = UIBuilder.Solid(panelRt, "Chip" + i, colors[i]);
                UIBuilder.PlaceTopLeft(chip.rectTransform, 24f, y + 3f, 9f, 9f);

                var nameRoot = UIBuilder.Node(panelRt, "Name" + i);
                UIBuilder.PlaceTopLeft(nameRoot, 42f, y, 70f, 16f);
                var nameLabel = UIBuilder.Label(nameRoot, "Text", labels[i], 12f,
                    UISprites.TextDark, TextAlignmentOptions.Left);
                UIRoot.Stretch(nameLabel.rectTransform);

                var valueRoot = UIBuilder.Node(panelRt, "Value" + i);
                UIBuilder.PlaceTopLeft(valueRoot, 120f, y, 110f, 16f);
                valueFields[i] = UIBuilder.Label(valueRoot, "Text", "-", 12f,
                    UISprites.TextDark, TextAlignmentOptions.Right);
                UIRoot.Stretch(valueFields[i].rectTransform);
            }

            _charHp = valueFields[0];
            _charAtk = valueFields[1];
            _charAspd = valueFields[2];
            _charDef = valueFields[3];
            _charLifesteal = valueFields[4];

            var close = UIBuilder.TextButton(panelRt, "Close", "关闭 (C / Esc)", 12f, out _, 134f, 20f);
            UIBuilder.PlaceTopCenter((RectTransform)close.transform, 172f, 134f, 20f);
            close.onClick.AddListener(() => _boot.ToggleCharacterPanel());
        }

        private void RefreshCharacterPanel()
        {
            var weapon = _boot.Weapon;
            var health = _boot.Combat != null ? _boot.Combat.Health : null;

            if (_charHp != null) _charHp.text = (health != null ? health.Max : 20).ToString();
            if (_charAtk != null) _charAtk.text = (5 + (weapon != null ? weapon.BonusAttack : 0)).ToString();
            if (_charAspd != null) _charAspd.text = (100 + (weapon != null ? weapon.BonusAttackSpeedPercent : 0)) + "%";
            if (_charDef != null) _charDef.text = (weapon != null ? weapon.BonusDefensePercent : 0) + "%";
            if (_charLifesteal != null) _charLifesteal.text = (weapon != null ? weapon.BonusLifestealPercent : 0) + "%";
        }

        // ---------------- 构建入口 ----------------

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var uiRoot = UIRoot.Ensure(transform);

            BuildMainMenu(uiRoot.OverlayLayer);
            BuildPause(uiRoot.DialogLayer);
            BuildSettings(uiRoot.OverlayLayer);
            BuildCharacterPanel(uiRoot.DialogLayer);

            // toast 放在最上层
            var toastRoot = UIBuilder.Node(uiRoot.OverlayLayer, "Toast");
            UIBuilder.PlaceBottomCenter(toastRoot, 74f, 500f, 16f);
            _toastLabel = UIBuilder.Label(toastRoot, "Text", string.Empty, 12f, new Color(0.25f, 0.35f, 0.55f, 1f),
                TextAlignmentOptions.Center);
            UIRoot.Stretch(_toastLabel.rectTransform);
            _toastLabel.gameObject.SetActive(false);

            _mainRoot.SetActive(false);
            _pauseRoot.SetActive(false);
            _settingsRoot.SetActive(false);
            _characterRoot.SetActive(false);
        }
    }
}
