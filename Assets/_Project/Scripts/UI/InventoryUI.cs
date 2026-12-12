// InventoryUI.cs
// 作用：背包界面——5×10 部件包、5×10 宝石包、四个装备位（各左右两格宝石槽）、点选放置与右键销毁/出售。
// 技巧：v1.4 从 IMGUI 迁到 uGUI。交互方式保持完全一致（左键选中再点目标放置、右键弹出菜单、悬停出提示），
//       但鼠标事件改由 UiClickTarget + EventSystem 提供；单元格一次建好，打开期间每帧只刷图标与高亮状态。
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Kitbash.Weapons;

namespace Kitbash.UI
{
    /// <summary>背包界面（B 开关）。</summary>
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
        public bool IsOpen => _open;

        // ---- 布局常量（Canvas 单位，1080p 下 ×3 = 屏幕像素）----
        private const float Cell = 21f;
        private const float CellGap = 2f;
        private const float SlotSize = 34f;
        private const float SocketSize = 12f;
        private const float PartsX = 10f, PartsY = 58f;
        private const float GemsX = 520f;
        private const float EquipX = 303f, EquipY = 58f, EquipStep = 44f;
        private const float SocketLeftX = 269f, SocketRightX = 341f;

        // ---- uGUI 视图 ----
        private class CellView
        {
            public Image Bg;
            public Image Icon;
            public GameObject Sel;
            public GameObject Lock;
        }

        private bool _built;
        private GameObject _root;
        private CellView[] _partCells;
        private CellView[] _gemCells;
        private CellView[] _equipSlots;     // 长度 4
        private CellView[] _socketCells;    // 长度 16（4 装备位 × 4 槽）
        private TMP_Text _stats;
        private GameObject _menuRoot;
        private TMP_Text _menuSellLabel;
        private GameObject _menuSellItem;
        private GameObject _tooltipRoot;
        private TMP_Text _tooltipText;

        private bool _menuOpen;
        private bool _menuIsGem;
        private int _menuIndex = -1;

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

            if (!_open || Model == null)
            {
                if (_root != null && _root.activeSelf) _root.SetActive(false);
                return;
            }

            EnsureBuilt();
            if (!_root.activeSelf) _root.SetActive(true);
            Refresh();
        }

        // ---------------- 构建 ----------------

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var uiRoot = UIRoot.Ensure(transform);
            var rt = UIBuilder.Node(uiRoot.DialogLayer, "Inventory");
            UIRoot.Stretch(rt);
            _root = rt.gameObject;

            // 背景：暗色遮罩（原来的噪点雾化在 uGUI 里用半透明深色替代，观感一致且更省）
            var dim = UIBuilder.Solid(rt, "Dim", new Color(0.04f, 0.05f, 0.07f, 0.86f));
            UIRoot.Stretch(dim.rectTransform);

            // 标题
            var titleRoot = UIBuilder.Node(rt, "Title");
            UIBuilder.PlaceTopLeft(titleRoot, 10f, 6f, 400f, 30f);
            var title = UIBuilder.Label(titleRoot, "Text", "背包（B / Esc 关闭）", 24f, UISprites.Accent,
                TextAlignmentOptions.Left);
            UIRoot.Stretch(title.rectTransform);

            // 三个分区标题
            AddLabel(rt, "PartsLabel", "部件背包 5 × 10", PartsX, 40f);
            AddLabel(rt, "EquipLabel", "装备（首 / 中 / 后 / 末）", 240f, 40f);
            AddLabel(rt, "GemsLabel", "宝石背包 5 × 10", GemsX, 40f);

            // 部件包
            _partCells = new CellView[InventoryModel.BagWidth * InventoryModel.BagHeight];
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int index = row * InventoryModel.BagWidth + col;
                    float x = PartsX + col * (Cell + CellGap);
                    float y = PartsY + row * (Cell + CellGap);
                    _partCells[index] = MakeCell(rt, "Part" + index, x, y, Cell, false);
                    int captured = index;
                    Attach(_partCells[index], (btn) => OnBagCellClicked(captured, false, btn),
                        () => ShowTooltip(PartTextSafe(captured, false)), HideTooltip);
                }
            }

            // 宝石包
            _gemCells = new CellView[InventoryModel.BagWidth * InventoryModel.BagHeight];
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int index = row * InventoryModel.BagWidth + col;
                    float x = GemsX + col * (Cell + CellGap);
                    float y = PartsY + row * (Cell + CellGap);
                    _gemCells[index] = MakeCell(rt, "Gem" + index, x, y, Cell, false);
                    int captured = index;
                    Attach(_gemCells[index], (btn) => OnBagCellClicked(captured, true, btn),
                        () => ShowTooltip(PartTextSafe(captured, true)), HideTooltip);
                }
            }

            // 装备位 + 左右宝石槽
            _equipSlots = new CellView[4];
            _socketCells = new CellView[16];
            for (int i = 0; i < 4; i++)
            {
                float y = EquipY + i * EquipStep;
                _equipSlots[i] = MakeCell(rt, "Equip" + i, EquipX, y, SlotSize, false);
                int captured = i;
                Attach(_equipSlots[i], (btn) => OnEquipClicked(captured, btn),
                    () => ShowTooltip(EquipTextSafe(captured)), HideTooltip);

                for (int s = 0; s < 4; s++)
                {
                    float sx = s < 2 ? SocketLeftX : SocketRightX;
                    float sy = s % 2 == 0 ? y + 2f : y + 18f;
                    int si = i * 4 + s;
                    _socketCells[si] = MakeCell(rt, "Socket" + si, sx, sy, SocketSize, true);
                    int slotIdx = i, socketIdx = s;
                    Attach(_socketCells[si], (btn) => OnSocketClicked(slotIdx, socketIdx, btn),
                        () => ShowTooltip(SocketTextSafe(slotIdx, socketIdx)), HideTooltip);
                }
            }

            // 数值行
            var statsRoot = UIBuilder.Node(rt, "Stats");
            UIBuilder.PlaceTopLeft(statsRoot, 150f, 296f, 340f, 16f);
            _stats = UIBuilder.Label(statsRoot, "Text", string.Empty, 12f, UISprites.TextMain,
                TextAlignmentOptions.Center);
            UIRoot.Stretch(_stats.rectTransform);

            // 操作提示
            var hintRoot = UIBuilder.Node(rt, "Hint");
            UIBuilder.PlaceTopLeft(hintRoot, 10f, 330f, 600f, 16f);
            var hint = UIBuilder.Label(hintRoot, "Text",
                "点击物品选中，再点目标放置；右键背包物品可销毁/出售；宝石槽按 6.3 顺序解锁。",
                12f, UISprites.TextDim, TextAlignmentOptions.Left);
            UIRoot.Stretch(hint.rectTransform);

            BuildContextMenu(rt);
            BuildTooltip(rt);

            _root.SetActive(false);
        }

        private static void AddLabel(Transform parent, string name, string text, float x, float y)
        {
            var node = UIBuilder.Node(parent, name);
            UIBuilder.PlaceTopLeft(node, x, y, 220f, 16f);
            var label = UIBuilder.Label(node, "Text", text, 12f, UISprites.TextMain, TextAlignmentOptions.Left);
            UIRoot.Stretch(label.rectTransform);
        }

        /// <summary>建一个格子：底色 + 图标 + 选中框 +（可选）锁图标。</summary>
        private CellView MakeCell(Transform parent, string name, float x, float y, float size, bool isSocket)
        {
            var view = new CellView();

            var bg = UIBuilder.Box(parent, name, UISprites.Slot);
            UIBuilder.PlaceTopLeft(bg.rectTransform, x, y, size, size);
            bg.raycastTarget = true;   // 需要接收点击
            view.Bg = bg;

            // 图标
            var iconRt = UIBuilder.Node(bg.transform, "Icon");
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(2f, 2f);
            iconRt.offsetMax = new Vector2(-2f, -2f);
            var icon = iconRt.gameObject.AddComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            view.Icon = icon;

            // 锁（未解锁的宝石槽）
            var lockRt = UIBuilder.Node(bg.transform, "Lock");
            UIRoot.Stretch(lockRt);
            lockRt.offsetMin = new Vector2(2f, 2f);
            lockRt.offsetMax = new Vector2(-2f, -2f);
            var lockImg = lockRt.gameObject.AddComponent<Image>();
            lockImg.raycastTarget = false;
            lockImg.preserveAspect = true;
            view.Lock = lockRt.gameObject;
            view.Lock.SetActive(false);

            // 选中框：只有边框的 9-slice，不会挡住图标
            var selRt = UIBuilder.Node(bg.transform, "Selected");
            UIRoot.Stretch(selRt);
            var selImg = selRt.gameObject.AddComponent<Image>();
            selImg.sprite = UISprites.SelectFrame;
            selImg.type = Image.Type.Sliced;
            selImg.pixelsPerUnitMultiplier = 1f;
            selImg.raycastTarget = false;
            view.Sel = selRt.gameObject;
            view.Sel.SetActive(false);

            return view;
        }

        private void Attach(CellView view, System.Action<PointerEventData.InputButton> onClick,
            System.Action onHover, System.Action onExit)
        {
            var t = view.Bg.gameObject.AddComponent<UiClickTarget>();
            t.OnClick = onClick;
            t.OnHoverEnter = onHover;
            t.OnHoverExit = onExit;
        }

        private void BuildContextMenu(Transform parent)
        {
            var menu = UIBuilder.Node(parent, "ContextMenu");
            menu.anchorMin = menu.anchorMax = new Vector2(0f, 1f);
            menu.pivot = new Vector2(0f, 1f);
            menu.sizeDelta = new Vector2(56f, 52f);
            _menuRoot = menu.gameObject;

            var bg = UIBuilder.Box(menu, "Bg", UISprites.Panel);
            UIRoot.Stretch(bg.rectTransform);

            var sell = UIBuilder.TextButton(menu, "Sell", "出售", 12f, out _menuSellLabel, 48f, 14f);
            UIBuilder.PlaceTopLeft((RectTransform)sell.transform, 4f, 4f, 48f, 14f);
            sell.onClick.AddListener(() =>
            {
                SellCallback?.Invoke(_menuIndex, _menuIsGem);
                _menuOpen = false;
            });
            _menuSellItem = sell.gameObject;

            var destroy = UIBuilder.TextButton(menu, "Destroy", "销毁", 12f, out _, 48f, 14f);
            UIBuilder.PlaceTopLeft((RectTransform)destroy.transform, 4f, 20f, 48f, 14f);
            destroy.onClick.AddListener(() =>
            {
                if (_menuIsGem) Model.DestroyGem(_menuIndex);
                else Model.DestroyPart(_menuIndex);
                _menuOpen = false;
            });

            var cancel = UIBuilder.TextButton(menu, "Cancel", "取消", 12f, out _, 48f, 14f);
            UIBuilder.PlaceTopLeft((RectTransform)cancel.transform, 4f, 36f, 48f, 14f);
            cancel.onClick.AddListener(() => _menuOpen = false);

            _menuRoot.SetActive(false);
        }

        private void BuildTooltip(Transform parent)
        {
            var tip = UIBuilder.Node(parent, "Tooltip");
            tip.anchorMin = tip.anchorMax = new Vector2(0f, 1f);
            tip.pivot = new Vector2(0f, 1f);
            tip.sizeDelta = new Vector2(180f, 16f);
            _tooltipRoot = tip.gameObject;

            var bg = UIBuilder.Solid(tip, "Bg", new Color(0.05f, 0.05f, 0.07f, 0.95f));
            UIRoot.Stretch(bg.rectTransform);

            _tooltipText = UIBuilder.Label(tip, "Text", string.Empty, 12f, UISprites.TextMain,
                TextAlignmentOptions.Left);
            UIRoot.Stretch(_tooltipText.rectTransform);
            _tooltipText.rectTransform.offsetMin = new Vector2(3f, 0f);
            _tooltipText.rectTransform.offsetMax = new Vector2(-3f, 0f);

            _tooltipRoot.SetActive(false);
        }

        // ---------------- 交互 ----------------

        private void OnBagCellClicked(int index, bool isGem, PointerEventData.InputButton button)
        {
            if (Model == null) return;

            if (button == PointerEventData.InputButton.Right)
            {
                // 右键只在有物品时弹菜单
                bool has = isGem ? Model.GemsBag[index] >= 0 : Model.PartsBag[index] != null;
                if (!has) { _menuOpen = false; return; }

                _menuOpen = true;
                _menuIsGem = isGem;
                _menuIndex = index;
                _selected = default;
                PlaceContextMenu();
                return;
            }

            if (button != PointerEventData.InputButton.Left) return;
            if (_menuOpen) return;

            if (isGem)
            {
                if (Model.GemsBag[index] < 0) { _selected = default; return; }
                _selected = (_selected.Kind == SelKind.GemBag && _selected.Index == index)
                    ? default
                    : new Selection { Kind = SelKind.GemBag, Index = index };
            }
            else
            {
                if (Model.PartsBag[index] == null) { _selected = default; return; }
                _selected = (_selected.Kind == SelKind.PartBag && _selected.Index == index)
                    ? default
                    : new Selection { Kind = SelKind.PartBag, Index = index };
            }
        }

        private void OnEquipClicked(int slotIndex, PointerEventData.InputButton button)
        {
            if (Model == null) return;
            if (_menuOpen) return;

            var slot = (PartSlot)slotIndex;

            if (_selected.Kind == SelKind.PartBag)
            {
                Model.EquipFromBag(_selected.Index, slot);
                _selected = default;
            }
            else if (_selected.Kind == SelKind.Equip)
            {
                Model.SwapEquipped(_selected.Slot, slot);
                _selected = default;
            }
            else
            {
                _selected = new Selection { Kind = SelKind.Equip, Slot = slot };
            }
        }

        private void OnSocketClicked(int slotIndex, int socketIndex, PointerEventData.InputButton button)
        {
            if (Model == null) return;
            if (_menuOpen) return;

            var slot = (PartSlot)slotIndex;
            var part = Model.Weapon.Get(slot);
            if (part == null) return;
            if (!GemRules.IsUnlocked(socketIndex, part.SocketCount)) return;

            if (_selected.Kind == SelKind.GemBag)
            {
                Model.SocketGemFromBag(_selected.Index, slot, socketIndex);
                _selected = default;
            }
            else if (part.HasGem(socketIndex))
            {
                Model.UnsocketGem(slot, socketIndex);
            }
        }

        private void PlaceContextMenu()
        {
            Vector2 c = UIRoot.ScreenToCanvas(Input.mousePosition);
            var rt = (RectTransform)_menuRoot.transform;
            rt.anchoredPosition = new Vector2(c.x, -c.y);
            _menuRoot.SetActive(true);

            // 是否显示“出售”由 CanSell 决定
            if (_menuSellItem != null) _menuSellItem.SetActive(CanSell);
            if (_menuSellLabel != null) _menuSellLabel.text = _menuIsGem ? "出售 40G" : "出售 20G";
        }

        private void ShowTooltip(string text)
        {
            if (string.IsNullOrEmpty(text) || _tooltipRoot == null) { HideTooltip(); return; }

            Vector2 c = UIRoot.ScreenToCanvas(Input.mousePosition);
            var rt = (RectTransform)_tooltipRoot.transform;
            rt.anchoredPosition = new Vector2(c.x + 6f, -c.y - 6f);
            _tooltipText.text = text;
            _tooltipRoot.SetActive(true);
        }

        private void HideTooltip()
        {
            if (_tooltipRoot != null) _tooltipRoot.SetActive(false);
        }

        // ---------------- 每帧刷新 ----------------

        private void Refresh()
        {
            if (Model == null) return;

            for (int index = 0; index < _partCells.Length; index++)
            {
                var part = Model.PartsBag[index];
                var view = _partCells[index];
                SetIcon(view.Icon, part != null ? WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 10) : null);
                SetSelected(view, _selected.Kind == SelKind.PartBag && _selected.Index == index);
            }

            for (int index = 0; index < _gemCells.Length; index++)
            {
                int gem = Model.GemsBag[index];
                var view = _gemCells[index];
                SetIcon(view.Icon, gem >= 0 ? PixelArt.GemSprite((GemType)gem) : null);
                SetSelected(view, _selected.Kind == SelKind.GemBag && _selected.Index == index);
            }

            for (int i = 0; i < 4; i++)
            {
                var slotType = (PartSlot)i;
                var part = Model.Weapon.Get(slotType);
                SetIcon(_equipSlots[i].Icon,
                    part != null ? WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 34) : null);
                SetSelected(_equipSlots[i], _selected.Kind == SelKind.Equip && (int)_selected.Slot == i);

                for (int s = 0; s < 4; s++)
                {
                    var view = _socketCells[i * 4 + s];
                    bool unlocked = part != null && GemRules.IsUnlocked(s, part.SocketCount);

                    if (view.Lock != null) view.Lock.SetActive(part != null && !unlocked);
                    if (view.Lock != null && part != null && !unlocked)
                    {
                        var lockImg = view.Lock.GetComponent<Image>();
                        if (lockImg != null) lockImg.sprite = PixelArt.LockSprite();
                    }

                    if (unlocked && part.HasGem(s))
                    {
                        SetIcon(view.Icon, PixelArt.GemSprite(part.GemAt(s)));
                    }
                    else
                    {
                        SetIcon(view.Icon, null);
                    }
                }
            }

            var w = Model.Weapon;
            _stats.text = string.Format(
                "攻击 {0}   生命 {1}   防御 {2}%   攻速 {3}%   吸血 {4}%",
                5 + w.BonusAttack,
                20 + w.BonusHealth,
                w.BonusDefensePercent,
                100 + w.BonusAttackSpeedPercent,
                w.BonusLifestealPercent);

            if (_menuOpen && _menuRoot != null) _menuRoot.SetActive(true);
            else if (_menuRoot != null && _menuRoot.activeSelf) _menuRoot.SetActive(false);
        }

        private static void SetIcon(Image icon, Sprite sprite)
        {
            if (icon == null) return;
            icon.sprite = sprite;
            icon.enabled = sprite != null;
        }

        private static void SetSelected(CellView view, bool selected)
        {
            if (view.Sel == null) return;
            if (view.Sel.activeSelf != selected) view.Sel.SetActive(selected);
        }

        // ---------------- 文本 ----------------

        private string PartTextSafe(int index, bool isGem)
        {
            if (Model == null) return string.Empty;
            if (isGem)
            {
                int g = Model.GemsBag[index];
                return g >= 0 ? WeaponText.Gem((GemType)g) : string.Empty;
            }
            return PartText(Model.PartsBag[index]);
        }

        private string EquipTextSafe(int slotIndex)
        {
            if (Model == null) return string.Empty;
            return PartText(Model.Weapon.Get((PartSlot)slotIndex));
        }

        private string SocketTextSafe(int slotIndex, int socketIndex)
        {
            if (Model == null) return string.Empty;
            var part = Model.Weapon.Get((PartSlot)slotIndex);
            if (part == null || !part.HasGem(socketIndex)) return string.Empty;
            return WeaponText.Gem(part.GemAt(socketIndex));
        }

        private static string PartText(PartInstance part)
        {
            if (part == null) return string.Empty;
            string stat;
            switch (part.Slot)
            {
                case PartSlot.Head: stat = "生命 +" + part.StatValue; break;
                case PartSlot.Mid: stat = "攻击 +" + part.StatValue; break;
                case PartSlot.Rear: stat = "防御 +" + part.StatValue + "%"; break;
                default: stat = "攻速 +" + part.StatValue + "%"; break;
            }
            return string.Format("{0}·{1} | {2} | 宝石槽 {3}/4",
                WeaponText.Weapon(part.Weapon), WeaponText.Slot(part.Slot), stat, part.SocketCount);
        }
    }
}
