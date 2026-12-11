// InventoryUI.cs
// 作用：M3 的背包界面——5x10 部件包、5x10 宝石包、四个装备位（各左右两格宝石槽），点选放置与右键销毁。
// 技巧：IMGUI 调试皮肤，坐标按 1920x1080 设计后整体缩放；打开时 Time.timeScale=0 暂停游戏（10.5 的雏形）。
using UnityEngine;
using Kitbash.Weapons;

namespace Kitbash.UI
{
    /// <summary>背包界面（B 开关）。正式美术在 M7 替换，这里先保证交互与规则完整。</summary>
    public class InventoryUI : MonoBehaviour
    {
        public InventoryModel Model;

        /// <summary>商人房内才允许出售（6.4）。</summary>
        public bool CanSell;
        public System.Action<int, bool> SellCallback;

        private enum SelKind { None, PartBag, GemBag, Equip }
        private struct Selection
        {
            public SelKind Kind;
            public int Index;
            public PartSlot Slot;
        }

        private Selection _selected;
        private bool _open;
        private float _scale = 1f;
        private GUIStyle _label;
        private GUIStyle _small;
        private GUIStyle _title;

        // 右键菜单状态
        private bool _menuOpen;
        private bool _menuIsGem;
        private int _menuIndex = -1;
        private Vector2 _menuPos;

        public bool IsOpen => _open;

        public void SetOpen(bool open)
        {
            _open = open;
            Time.timeScale = open ? 0f : 1f;
        }

        public void Toggle() => SetOpen(!_open);

        private void Update()
        {
            if (Input.GetKeyDown(KeyCode.B)) Toggle();
            if (_open && Input.GetKeyDown(KeyCode.Escape)) SetOpen(false);
        }

        private void OnGUI()
        {
            if (!_open || Model == null) return;

            _scale = Mathf.Min(Screen.width / 1920f, Screen.height / 1080f);
            InitStyles();

            // 雾化背景：低分辨率噪点拉伸 + 暗色遮罩，模拟毛玻璃（正式模糊在 M8 优化）
            DrawFog();

            DrawTitle();
            DrawPartsBag();
            DrawGemsBag();
            DrawEquipment();
            DrawStats();
            DrawHint();

            if (_menuOpen) DrawContextMenu();

            HandleInput();
            DrawTooltip();
        }

        // ---------------- 绘制 ----------------

        private void DrawTitle()
        {
            GUI.Label(Rect(120, 24, 1100, 90), "背包（B / Esc 关闭）", _title);
        }

        private void DrawPartsBag()
        {
            GUI.Label(Rect(120, 128, 500, 60), "部件背包 5 x 10", _label);

            const float cell = 58f;
            const float gap = 4f;
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int index = row * InventoryModel.BagWidth + col;
                    Rect r = Rect(120 + col * (cell + gap), 196 + row * (cell + gap), cell, cell);
                    DrawCell(r, Model.PartsBag[index] != null);
                    if (Model.PartsBag[index] != null)
                    {
                        DrawPartIcon(r, Model.PartsBag[index], 10);
                    }
                    if (_selected.Kind == SelKind.PartBag && _selected.Index == index) Outline(r, Color.yellow);
                }
            }
        }

        private void DrawGemsBag()
        {
            GUI.Label(Rect(1420, 128, 500, 60), "宝石背包 5 x 10", _label);

            const float cell = 56f;
            const float gap = 4f;
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int index = row * InventoryModel.BagWidth + col;
                    Rect r = Rect(1480 + col * (cell + gap), 196 + row * (cell + gap), cell, cell);
                    DrawCell(r, Model.GemsBag[index] >= 0);
                    if (Model.GemsBag[index] >= 0)
                    {
                        DrawGemIcon(r, (GemType)Model.GemsBag[index]);
                    }
                    if (_selected.Kind == SelKind.GemBag && _selected.Index == index) Outline(r, Color.yellow);
                }
            }
        }

        private void DrawEquipment()
        {
            GUI.Label(Rect(700, 128, 700, 60), "装备（首 / 中 / 后 / 末）", _label);

            const float slot = 96f;
            for (int i = 0; i < 4; i++)
            {
                var slotType = (PartSlot)i;
                float y = 196 + i * 118f;
                Rect r = Rect(830, y, slot, slot);
                DrawCell(r, true);
                var part = Model.Weapon.Get(slotType);
                if (part != null) DrawPartIcon(r, part, 34);
                if (_selected.Kind == SelKind.Equip && (int)_selected.Slot == i) Outline(r, Color.yellow);

                // 左右各两个宝石槽：0=左上 1=左下 2=右上 3=右下
                for (int s = 0; s < 4; s++)
                {
                    float sx = s < 2 ? 770f : 936f;
                    float sy = s % 2 == 0 ? y + 8f : y + 54f;
                    Rect sr = Rect(sx, sy, 34, 34);
                    DrawSocket(sr, part, s);
                }
            }
        }

        private void DrawSocket(Rect r, PartInstance part, int socketIndex)
        {
            bool unlocked = part != null && GemRules.IsUnlocked(socketIndex, part.SocketCount);
            Fill(r, new Color(0.12f, 0.13f, 0.16f, 1f));
            Outline(r, new Color(0.3f, 0.32f, 0.38f, 1f));

            if (!unlocked)
            {
                DrawSprite(r, PixelArt.LockSprite(), 12);
                return;
            }

            if (part.HasGem(socketIndex))
            {
                DrawGemIcon(r, part.GemAt(socketIndex));
            }
        }

        private void DrawStats()
        {
            var w = Model.Weapon;
            string text = string.Format(
                "攻击 {0}   生命 {1}   防御 {2}%   攻速 {3}%   吸血 {4}%",
                5 + w.BonusAttack,
                20 + w.BonusHealth,
                w.BonusDefensePercent,
                100 + w.BonusAttackSpeedPercent,
                w.BonusLifestealPercent);
            GUI.Label(Rect(520, 648, 1400, 64), text, _label);
        }

        private void DrawHint()
        {
            GUI.Label(Rect(120, 776, 1500, 38),
                "点击物品选中，再点目标放置；右键背包物品可销毁/出售；宝石槽按 6.3 顺序解锁。",
                _small);
        }

        private void DrawContextMenu()
        {
            float height = CanSell ? 144f : 100f;
            Rect box = new Rect(_menuPos.x, _menuPos.y, 160 * _scale, height * _scale);
            Fill(box, new Color(0.1f, 0.11f, 0.14f, 0.98f));
            Outline(box, new Color(0.4f, 0.42f, 0.5f, 1f));

            float y = box.y + 8 * _scale;
            if (CanSell)
            {
                string sellLabel = _menuIsGem ? "出售 40G" : "出售 20G";
                if (GUI.Button(new Rect(box.x + 8 * _scale, y, 144 * _scale, 34 * _scale), sellLabel))
                {
                    SellCallback?.Invoke(_menuIndex, _menuIsGem);
                    _menuOpen = false;
                }
                y += 42 * _scale;
            }

            if (GUI.Button(new Rect(box.x + 8 * _scale, y, 144 * _scale, 34 * _scale), "销毁"))
            {
                if (_menuIsGem) Model.DestroyGem(_menuIndex);
                else Model.DestroyPart(_menuIndex);
                _menuOpen = false;
            }
            y += 42 * _scale;

            if (GUI.Button(new Rect(box.x + 8 * _scale, y, 144 * _scale, 34 * _scale), "取消"))
            {
                _menuOpen = false;
            }
        }

        // ---------------- 输入 ----------------

        private void HandleInput()
        {
            var e = Event.current;
            if (e == null) return;

            if (e.type == EventType.MouseDown && e.button == 1)
            {
                if (TryHitBagItem(e.mousePosition, out bool isGem, out int index))
                {
                    _menuOpen = true;
                    _menuIsGem = isGem;
                    _menuIndex = index;
                    _menuPos = e.mousePosition;
                    _selected = default;
                    e.Use();
                }
                else
                {
                    _menuOpen = false;
                }
                return;
            }

            if (e.type != EventType.MouseDown || e.button != 0) return;
            if (_menuOpen) return;

            Vector2 m = e.mousePosition;

            // 1) 点背包部件
            if (TryHitBagItem(m, out bool gem, out int bagIndex))
            {
                if (gem)
                {
                    if (_selected.Kind == SelKind.GemBag && _selected.Index == bagIndex) _selected = default;
                    else _selected = new Selection { Kind = SelKind.GemBag, Index = bagIndex };
                }
                else
                {
                    if (_selected.Kind == SelKind.PartBag && _selected.Index == bagIndex) _selected = default;
                    else _selected = new Selection { Kind = SelKind.PartBag, Index = bagIndex };
                }
                e.Use();
                return;
            }

            // 2) 点装备位
            if (TryHitEquip(m, out PartSlot equipSlot))
            {
                if (_selected.Kind == SelKind.PartBag)
                {
                    Model.EquipFromBag(_selected.Index, equipSlot);
                    _selected = default;
                }
                else if (_selected.Kind == SelKind.Equip)
                {
                    Model.SwapEquipped(_selected.Slot, equipSlot);
                    _selected = default;
                }
                else
                {
                    _selected = new Selection { Kind = SelKind.Equip, Slot = equipSlot };
                }
                e.Use();
                return;
            }

            // 3) 点宝石槽
            if (TryHitSocket(m, out PartSlot socketSlot, out int socketIndex))
            {
                var part = Model.Weapon.Get(socketSlot);
                if (part != null && GemRules.IsUnlocked(socketIndex, part.SocketCount))
                {
                    if (_selected.Kind == SelKind.GemBag)
                    {
                        Model.SocketGemFromBag(_selected.Index, socketSlot, socketIndex);
                        _selected = default;
                    }
                    else if (part.HasGem(socketIndex))
                    {
                        Model.UnsocketGem(socketSlot, socketIndex);
                    }
                }
                e.Use();
                return;
            }

            // 4) 点空白：取消选择
            _selected = default;
            _menuOpen = false;
        }

        private bool TryHitBagItem(Vector2 m, out bool isGem, out int index)
        {
            const float cell = 58f;
            const float gap = 4f;
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int i = row * InventoryModel.BagWidth + col;
                    if (Rect(120 + col * (cell + gap), 196 + row * (cell + gap), cell, cell).Contains(m))
                    {
                        if (Model.PartsBag[i] != null) { isGem = false; index = i; return true; }
                    }
                    if (Rect(1480 + col * (cell + gap), 196 + row * (cell + gap), cell, cell).Contains(m))
                    {
                        if (Model.GemsBag[i] >= 0) { isGem = true; index = i; return true; }
                    }
                }
            }
            isGem = false;
            index = -1;
            return false;
        }

        private bool TryHitEquip(Vector2 m, out PartSlot slot)
        {
            const float size = 96f;
            for (int i = 0; i < 4; i++)
            {
                if (Rect(830, 196 + i * 118f, size, size).Contains(m))
                {
                    slot = (PartSlot)i;
                    return true;
                }
            }
            slot = PartSlot.Head;
            return false;
        }

        private bool TryHitSocket(Vector2 m, out PartSlot slot, out int socketIndex)
        {
            for (int i = 0; i < 4; i++)
            {
                float y = 196 + i * 118f;
                for (int s = 0; s < 4; s++)
                {
                    float sx = s < 2 ? 770f : 936f;
                    float sy = s % 2 == 0 ? y + 8f : y + 54f;
                    if (Rect(sx, sy, 34, 34).Contains(m))
                    {
                        slot = (PartSlot)i;
                        socketIndex = s;
                        return true;
                    }
                }
            }
            slot = PartSlot.Head;
            socketIndex = 0;
            return false;
        }

        // ---------------- 工具 ----------------

        private void DrawTooltip()
        {
            Vector2 m = Event.current.mousePosition;
            if (TryHitBagItem(m, out bool isGem, out int index))
            {
                string text = isGem
                    ? GemName((GemType)Model.GemsBag[index])
                    : PartText(Model.PartsBag[index]);
                var box = new Rect(m.x + 16, m.y + 16, 380 * _scale, 38 * _scale);
                Fill(box, new Color(0.05f, 0.05f, 0.07f, 0.95f));
                GUI.Label(box, text, _small);
                return;
            }
            if (TryHitEquip(m, out PartSlot hoverSlot))
            {
                var equipped = Model.Weapon.Get(hoverSlot);
                if (equipped != null)
                {
                    var box = new Rect(m.x + 16, m.y + 16, 520 * _scale, 38 * _scale);
                    Fill(box, new Color(0.05f, 0.05f, 0.07f, 0.95f));
                    GUI.Label(box, PartText(equipped), _small);
                    return;
                }
            }

            if (TryHitSocket(m, out PartSlot slot, out int socketIndex))
            {
                var part = Model.Weapon.Get(slot);
                if (part != null && GemRules.IsUnlocked(socketIndex, part.SocketCount) && part.HasGem(socketIndex))
                {
                    var box = new Rect(m.x + 16, m.y + 16, 320 * _scale, 38 * _scale);
                    Fill(box, new Color(0.05f, 0.05f, 0.07f, 0.95f));
                    GUI.Label(box, GemName(part.GemAt(socketIndex)), _small);
                }
            }
        }

        private static string PartText(PartInstance part)
        {
            if (part == null) return "";
            string stat;
            switch (part.Slot)
            {
                case PartSlot.Head: stat = "生命 +" + part.StatValue; break;
                case PartSlot.Mid: stat = "攻击 +" + part.StatValue; break;
                case PartSlot.Rear: stat = "防御 +" + part.StatValue + "%"; break;
                default: stat = "攻速 +" + part.StatValue + "%"; break;
            }
            return string.Format("{0}·{1} | {2} | 宝石槽 {3}/4", WeaponText.Weapon(part.Weapon), WeaponText.Slot(part.Slot), stat, part.SocketCount);
        }

        private static string GemName(GemType gem)
        {
            return WeaponText.Gem(gem);
        }

        private void DrawCell(Rect r, bool filled)
        {
            Fill(r, filled ? new Color(0.16f, 0.18f, 0.23f, 1f) : new Color(0.09f, 0.1f, 0.13f, 1f));
            Outline(r, new Color(0.26f, 0.28f, 0.34f, 1f));
        }

        private void DrawPartIcon(Rect cell, PartInstance part, int size)
        {
            var sprite = WeaponCatalog.LoadSprite(part.Weapon, part.Slot, size);
            if (sprite == null) return;
            float pad = 4 * _scale;
            Rect inner = new Rect(cell.x + pad, cell.y + pad, cell.width - pad * 2, cell.height - pad * 2);
            DrawSprite(inner, sprite, size);
        }

        private void DrawGemIcon(Rect cell, GemType gem)
        {
            float pad = cell.width * 0.18f;
            Rect inner = new Rect(cell.x + pad, cell.y + pad, cell.width - pad * 2, cell.height - pad * 2);
            DrawSprite(inner, PixelArt.GemSprite(gem), 16);
        }

        private void DrawSprite(Rect r, Sprite sprite, int size)
        {
            if (sprite == null) return;
            var tex = sprite.texture;
            var tr = sprite.textureRect;
            var uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            GUI.DrawTextureWithTexCoords(r, tex, uv, true);
        }

        private void InitStyles()
        {
            if (_label != null) return;
            _label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(48 * _scale) };
            _label.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            _small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(24 * _scale) };
            _small.normal.textColor = new Color(0.8f, 0.83f, 0.9f);
            _title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(72 * _scale), fontStyle = FontStyle.Bold };
            _title.normal.textColor = new Color(0.95f, 0.92f, 0.8f);

            var font = UIFont.Get();
            if (font != null)
            {
                _label.font = font;
                _small.font = font;
                _title.font = font;
            }
        }

        private Texture2D _fog;

        /// <summary>生成一次低分辨率噪点图，拉伸后形成雾状背景。</summary>
        private void DrawFog()
        {
            if (_fog == null)
            {
                const int w = 48;
                const int h = 27;
                _fog = new Texture2D(w, h, TextureFormat.RGBA32, false)
                {
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp
                };
                var rng = new System.Random(7);
                var pixels = new Color32[w * h];
                for (int i = 0; i < pixels.Length; i++)
                {
                    byte v = (byte)rng.Next(18, 56);
                    pixels[i] = new Color32(v, v, (byte)(v + 10), 255);
                }
                _fog.SetPixels32(pixels);
                _fog.Apply(false, false);
            }

            var full = new Rect(0f, 0f, Screen.width, Screen.height);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.75f);
            GUI.DrawTexture(full, _fog, ScaleMode.StretchToFill, false);
            GUI.color = new Color(0f, 0f, 0f, 0.45f);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private Rect Rect(float x, float y, float w, float h)
        {
            return new Rect(x * _scale, y * _scale, w * _scale, h * _scale);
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







