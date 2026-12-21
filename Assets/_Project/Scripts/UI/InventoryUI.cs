// InventoryUI.cs
// 作用：背包界面——6×10 部件包、6×10 宝石包、四个装备位（各左右两列共四个宝石槽）、点选放置与右键丢弃/出售。
// 第六轮（v1.13）反馈 #21/#22：底板直接使用作者自绘的 640×360 《背包UI》图（含大边框 / 格子边框 / 圆角），
//   本脚本只负责在格子内框里居中摆 16px 图标、悬停高亮、点击区域与文字；尺寸全部按作者新布局的像素坐标写死。
// 技巧：底板是一张整屏 Image，格子本身是透明点击层，所以不依赖九宫格也不会拉伸变形。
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

        // ---- 布局常量（Canvas 单位 = 640×360 下的游戏像素；对照作者《背包UI》图）----
        private const float PartsPanelX = 64f, PartsPanelY = 32f;
        private const float GemsPanelX = 419f, GemsPanelY = 32f;
        private const float CellOuter = 20f;      // 边框 2 + 内框 16
        private const float CellStep = 24f;       // 外框之间留 4
        private const float CellStart = 8f;       // 面板内第一格外框距面板左上角
        private const float CellIconInset = 2f;   // 内框 16 在外框 20 里
        private const float EquipX = 299f, EquipY = 37f, EquipStep = 60f;
        private const float EquipSize = 42f;      // 边框 4 + 内框 34
        private const float EquipIconInset = 4f;
        private const float SocketSize = 22f;     // 边框 3 + 内框 16
        private const float SocketIconInset = 3f;
        private const float SocketLeftX = 269f, SocketRightX = 349f;
        private const float SocketY1 = -5f, SocketY2 = 25f;   // 相对装备格顶端
        private const float TooltipShiftX = 30f;  // 原 6 + 两个中文字符（2×12）= 30

        // ---- uGUI 视图 ----
        private class CellView
        {
            public Image Icon;
            public Image Hover;
            public Image Sel;
            public GameObject Lock;
        }

        private bool _built;
        private GameObject _root;
        private CellView[] _partCells;
        private CellView[] _gemCells;
        private CellView[] _equipSlots;
        private CellView[] _socketCells;
        private CellView _hoverView;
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

            // 标题
            var titleRoot = UIBuilder.Node(rt, "Title");
            UIBuilder.PlaceTopLeft(titleRoot, 10f, 1f, 400f, 30f);
            var title = UIBuilder.Label(titleRoot, "Text", "背包（B / Esc 关闭）", 24f, UISprites.TextLight,
                TextAlignmentOptions.Left, outline: true);
            UIRoot.Stretch(title.rectTransform);

            // 作者自绘的整屏底板（大边框 6 / 单格边框 2 / 装备格 4 / 宝石槽 3，位置都在图上）
            var bgSprite = PixelArt.LoadArt("Art/UI/InventoryBg");
            if (bgSprite != null)
            {
                var bg = UIBuilder.Node(rt, "BagBg");
                UIRoot.Stretch(bg);
                var bgImg = bg.gameObject.AddComponent<Image>();
                bgImg.sprite = bgSprite;
                bgImg.color = Color.white;
                bgImg.raycastTarget = false;
            }

            // 部件包 6×10
            _partCells = new CellView[InventoryModel.BagSize];
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int index = row * InventoryModel.BagWidth + col;
                    float x = PartsPanelX + CellStart + col * CellStep;
                    float y = PartsPanelY + CellStart + row * CellStep;
                    _partCells[index] = MakeCell(rt, "Part" + index, x, y, CellOuter, CellIconInset, false);
                    int captured = index;
                    Attach(_partCells[index],
                        btn => OnBagCellClicked(captured, false, btn),
                        () => ShowTooltip(PartTextSafe(captured, false), _partCells[captured]),
                        HideTooltip);
                }
            }

            // 宝石包 6×10
            _gemCells = new CellView[InventoryModel.BagSize];
            for (int row = 0; row < InventoryModel.BagHeight; row++)
            {
                for (int col = 0; col < InventoryModel.BagWidth; col++)
                {
                    int index = row * InventoryModel.BagWidth + col;
                    float x = GemsPanelX + CellStart + col * CellStep;
                    float y = GemsPanelY + CellStart + row * CellStep;
                    _gemCells[index] = MakeCell(rt, "Gem" + index, x, y, CellOuter, CellIconInset, false);
                    int captured = index;
                    Attach(_gemCells[index],
                        btn => OnBagCellClicked(captured, true, btn),
                        () => ShowTooltip(PartTextSafe(captured, true), _gemCells[captured]),
                        HideTooltip);
                }
            }

            // 装备位（内框 34）+ 左右各 2 个宝石槽（内框 16）
            _equipSlots = new CellView[4];
            _socketCells = new CellView[16];
            for (int i = 0; i < 4; i++)
            {
                float y = EquipY + i * EquipStep;
                _equipSlots[i] = MakeCell(rt, "Equip" + i, EquipX, y, EquipSize, EquipIconInset, false);
                int captured = i;
                Attach(_equipSlots[i],
                    btn => OnEquipClicked(captured, btn),
                    () => ShowTooltip(EquipTextSafe(captured), _equipSlots[captured]),
                    HideTooltip);

                for (int s = 0; s < 4; s++)
                {
                    float sx = s < 2 ? SocketLeftX : SocketRightX;
                    float sy = y + (s % 2 == 0 ? SocketY1 : SocketY2);
                    int si = i * 4 + s;
                    _socketCells[si] = MakeCell(rt, "Socket" + si, sx, sy, SocketSize, SocketIconInset, true);
                    int slotIdx = i, socketIdx = s;
                    Attach(_socketCells[si],
                        btn => OnSocketClicked(slotIdx, socketIdx, btn),
                        () => ShowTooltip(SocketTextSafe(slotIdx, socketIdx), _socketCells[si]),
                        HideTooltip);
                }
            }

            // 数值行
            var statsRoot = UIBuilder.Node(rt, "Stats");
            UIBuilder.PlaceTopLeft(statsRoot, 150f, 292f, 340f, 16f);
            _stats = UIBuilder.Label(statsRoot, "Text", string.Empty, 12f, UISprites.TextLight,
                TextAlignmentOptions.Center, outline: true);
            UIRoot.Stretch(_stats.rectTransform);

            // 操作提示
            var hintRoot = UIBuilder.Node(rt, "Hint");
            UIBuilder.PlaceTopLeft(hintRoot, 10f, 334f, 600f, 16f);
            var hint = UIBuilder.Label(hintRoot, "Text",
                "点击物品选中，再点目标放置；右键背包物品可丢弃/出售；宝石槽按 6.3 顺序解锁。",
                12f, UISprites.TextDim, TextAlignmentOptions.Left, outline: true);
            UIRoot.Stretch(hint.rectTransform);

            BuildContextMenu(rt);
            BuildTooltip(rt);

            _root.SetActive(false);
        }


        /// <summary>建一个格子：透明点击层 + 居中图标 + 悬停/选中高亮（+ 可选的锁）。</summary>
        private CellView MakeCell(Transform parent, string name, float x, float y, float outer, float iconInset, bool isSocket)
        {
            var view = new CellView();

            var rt = UIBuilder.Node(parent, name);
            UIBuilder.PlaceTopLeft(rt, x, y, outer, outer);
            var hit = rt.gameObject.AddComponent<Image>();
            hit.color = new Color(0f, 0f, 0f, 0f);
            hit.raycastTarget = true;   // 点击层

            // 图标：内框区域居中（16 / 34）
            var iconRt = UIBuilder.Node(rt, "Icon");
            iconRt.anchorMin = Vector2.zero;
            iconRt.anchorMax = Vector2.one;
            iconRt.offsetMin = new Vector2(iconInset, iconInset);
            iconRt.offsetMax = new Vector2(-iconInset, -iconInset);
            var icon = iconRt.gameObject.AddComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            view.Icon = icon;

            // 悬停 / 选中：圆角高亮框（反馈 #22）
            var hover = UIBuilder.Node(rt, "Hover");
            UIRoot.Stretch(hover);
            var hoverImg = hover.gameObject.AddComponent<Image>();
            hoverImg.sprite = UISprites.RoundedHighlight(Mathf.RoundToInt(outer));
            hoverImg.color = Color.white;
            hoverImg.raycastTarget = false;
            hoverImg.gameObject.SetActive(false);
            view.Hover = hoverImg;

            var sel = UIBuilder.Node(rt, "Selected");
            UIRoot.Stretch(sel);
            var selImg = sel.gameObject.AddComponent<Image>();
            selImg.sprite = UISprites.RoundedHighlight(Mathf.RoundToInt(outer));
            selImg.color = new Color(1f, 0.88f, 0.5f, 1f);
            selImg.raycastTarget = false;
            selImg.gameObject.SetActive(false);
            view.Sel = selImg;

            // 锁（未解锁的宝石槽）
            var lockRt = UIBuilder.Node(rt, "Lock");
            lockRt.anchorMin = Vector2.zero;
            lockRt.anchorMax = Vector2.one;
            lockRt.offsetMin = new Vector2(iconInset, iconInset);
            lockRt.offsetMax = new Vector2(-iconInset, -iconInset);
            var lockImg = lockRt.gameObject.AddComponent<Image>();
            lockImg.raycastTarget = false;
            lockImg.preserveAspect = true;
            view.Lock = isSocket ? lockRt.gameObject : null;
            lockRt.gameObject.SetActive(false);   // 非宝石槽不显示锁，而且必须关掉：空 Image 会画成白块

            return view;
        }

        private void Attach(CellView view, System.Action<PointerEventData.InputButton> onClick,
            System.Action onHover, System.Action onExit)
        {
            var t = view.Hover.transform.parent.gameObject.AddComponent<UiClickTarget>();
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

            // 字体 ArkPixel12（ark12.ttf）没有 U+6BC1「毁」的字形，直接写「销毁」会显示成方框（□）；
            // 改用同义且字形齐全的「丢弃」，保持全套像素字体一致。详见 UIFont.cs 顶部说明。
            var destroy = UIBuilder.TextButton(menu, "Destroy", "丢弃", 12f, out _, 48f, 14f);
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

            // 第六轮反馈 #14：背包文本框改成浅蓝灰 + 深色字
            var bg = UIBuilder.Solid(tip, "Bg", new Color(0.86f, 0.91f, 1.00f, 1f));
            UIRoot.Stretch(bg.rectTransform);

            _tooltipText = UIBuilder.Label(tip, "Text", string.Empty, 12f, UISprites.TextDark,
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
                // 第十轮反馈 #3：装备格只认自己的部位——首件只能进首格、中件只能进中格、后件只能进后格、末件只能进末格。
                // 已经装在身上的部件不能和别的装备格互换；点同一格 = 取消选中，点别的格 = 操作被拒绝并保留原选中。
                if (_selected.Slot == slot)
                {
                    _selected = default;
                }
                else if (Model.SwapEquipped(_selected.Slot, slot))
                {
                    // 只有旧存档把两件放反时才会走到这里：交换即复位
                    _selected = default;
                }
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

        private void ShowTooltip(string text, CellView view)
        {
            if (_hoverView != null && _hoverView.Hover != null) _hoverView.Hover.gameObject.SetActive(false);
            _hoverView = view;
            if (_hoverView != null && _hoverView.Hover != null) _hoverView.Hover.gameObject.SetActive(true);

            if (string.IsNullOrEmpty(text) || _tooltipRoot == null) { HideTooltip(false); return; }

            Vector2 c = UIRoot.ScreenToCanvas(Input.mousePosition);
            var rt = (RectTransform)_tooltipRoot.transform;
            // 第六轮反馈 #3：文本框往右挪两个中文字符（2×12=24）→ 6 + 24 = 30
            rt.anchoredPosition = new Vector2(c.x + TooltipShiftX, -c.y - 6f);
            _tooltipText.text = text;
            // 第七轮 #5：文本框宽度跟着文字走，去掉右侧大片空白
            _tooltipText.ForceMeshUpdate();
            float width = Mathf.CeilToInt(_tooltipText.preferredWidth) + 8f;
            rt.sizeDelta = new Vector2(Mathf.Max(48f, width), 16f);
            _tooltipRoot.SetActive(true);
        }

        private void HideTooltip()
        {
            HideTooltip(true);
        }

        private void HideTooltip(bool hideHover)
        {
            if (hideHover && _hoverView != null && _hoverView.Hover != null)
            {
                _hoverView.Hover.gameObject.SetActive(false);
                _hoverView = null;
            }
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
                // 第六轮反馈 #21：背包图标改用 16px 武器素材
                SetIcon(view.Icon, part != null ? WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16) : null);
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

        /// <summary>第七轮 #5：宝石名字 + 它能提供的效果（如「攻击宝石：攻击+3」）。</summary>
        private static string GemLine(GemType gem)
        {
            return WeaponText.Gem(gem) + "：" + WeaponText.GemEffect(gem);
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
            if (view.Sel.gameObject.activeSelf != selected) view.Sel.gameObject.SetActive(selected);
        }

        // ---------------- 文本 ----------------

        private string PartTextSafe(int index, bool isGem)
        {
            if (Model == null) return string.Empty;
            if (isGem)
            {
                int g = Model.GemsBag[index];
                return g >= 0 ? GemLine((GemType)g) : string.Empty;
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
            return GemLine(part.GemAt(socketIndex));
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
            return string.Format("{0}·{1}｜{2}｜宝石槽{3}/4",
                WeaponText.Weapon(part.Weapon), WeaponText.Slot(part.Slot), stat, part.SocketCount);
        }
    }
}
