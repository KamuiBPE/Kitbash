// ForgeUI.cs
// 第六轮神器锻造界面：严格按作者640×360美术排布；左侧60格素材背包、左右16×16素材槽、中央铁砧、下方成品预览。
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Weapons;
using Kitbash.UI;

namespace Kitbash
{
    public class ForgeUI : MonoBehaviour
    {
        public const float HintX = 392f, HintY = 62f, HintWidth = 230f, HintHeight = 214f;
        public const string HintText =
            "因为技术力有限，无法画出所有武器排列组合之后的样子，所以放在左边的部件会作为基底，底下的格子会继承左边部件的贴图以及对应的动作模组。\n铁砧左右两边的格子，只能放同种类但是来自不同武器的部件，例如骑士剑·后和巨斧·后。";
        private static readonly float[] CellX = { 74f, 99f, 123f, 147f, 171f, 195f };
        private static readonly float[] CellY = { 42f, 66f, 90f, 114f, 138f, 162f, 186f, 210f, 234f, 258f };
        private const float LeftSlotX = 259f, LeftSlotY = 131f, RightSlotX = 365f, RightSlotY = 131f, OutSlotX = 312f, OutSlotY = 211f;
        private const float ForgeButtonX = 304f, ForgeButtonY = 160f, ForgeButtonW = 32f, ForgeButtonH = 16f;

        public enum InputSide { Left, Right }

        private InventoryModel _model;
        private GameBootstrap _boot;
        private bool _open, _built;
        private GameObject _root, _tipRoot;
        private TMP_Text _goldLabel, _costLabel, _hintLabel, _tipText;
        private Button _forgeButton;
        private readonly Image[] _gridIcons = new Image[InventoryModel.BagSize];
        private readonly Image[] _gridHovers = new Image[InventoryModel.BagSize];
        private readonly Image[] _gridArtifacts = new Image[InventoryModel.BagSize];
        private Image _leftIcon, _rightIcon, _outIcon, _redOverlay, _leftActive, _rightActive;
        private Image _outHover;
        private int _hoverGrid = -1;
        private int _leftIndex = -1, _rightIndex = -1;
        private InputSide _active = InputSide.Left;
        private PartInstance _forged;
        private string _tipContent = string.Empty;
        private bool _useTestPointer;
        private Vector2 _testPointerCanvas;
        public static bool AnyOpen { get; private set; }

        public bool IsOpen => _open;
        public int LeftIndex => _leftIndex;
        public int RightIndex => _rightIndex;
        public InputSide ActiveInput => _active;
        public PartInstance PreviewArtifact => ArtifactForgeRules.Preview(Staged(_leftIndex), Staged(_rightIndex));
        public PartInstance ForgedArtifact => _forged;
        public bool ForgeButtonInteractable => _forgeButton != null && _forgeButton.interactable;
        public RectTransform RootRect => _root != null ? (RectTransform)_root.transform : null;
        public RectTransform TooltipRectTransform => _tipRoot != null ? (RectTransform)_tipRoot.transform : null;
        public bool TooltipVisible => _tipRoot != null && _tipRoot.activeSelf;
        public string TooltipContent => _tipContent;
        public string HintLabelText => _hintLabel != null ? _hintLabel.text : string.Empty;
        public string CostText => _costLabel != null ? _costLabel.text : string.Empty;
        public string GoldText => _goldLabel != null ? _goldLabel.text : string.Empty;
        public bool RedOverlayVisible => _redOverlay != null && _redOverlay.gameObject.activeSelf;
        public bool OutputHoverHighlighted => _outHover != null && _outHover.gameObject.activeSelf;
        public float OutputIconAlpha => _outIcon != null ? _outIcon.color.a : 0f;
        public Color OutputOverlayColor => _redOverlay != null ? _redOverlay.color : Color.clear;
        public Sprite OutputSprite => _outIcon != null ? _outIcon.sprite : null;
        public Sprite LeftInputSprite => _leftIcon != null ? _leftIcon.sprite : null;
        public Sprite RightInputSprite => _rightIcon != null ? _rightIcon.sprite : null;
        public RectTransform ForgeButtonRect => _forgeButton != null ? (RectTransform)_forgeButton.transform : null;
        public RectTransform HintRect => _hintLabel != null ? (RectTransform)_hintLabel.transform.parent : null;
        public Texture LayoutTexture { get; private set; }
        public int HoverGridIndex => _hoverGrid;
        public bool IsGridIconVisible(int index) => index >= 0 && index < _gridIcons.Length && _gridIcons[index].enabled;
        public bool IsGridHoverHighlighted(int index) => index >= 0 && index < _gridHovers.Length
            && _gridHovers[index] != null && _gridHovers[index].gameObject.activeSelf;
        public bool IsGridArtifactHighlighted(int index) => index >= 0 && index < _gridArtifacts.Length
            && _gridArtifacts[index] != null && _gridArtifacts[index].gameObject.activeSelf;

        public void Bind(InventoryModel model, GameBootstrap boot)
        {
            _model = model;
            _boot = boot;
        }

        private PartInstance Staged(int index)
        {
            return _model != null && index >= 0 && index < InventoryModel.BagSize ? _model.PartsBag[index] : null;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            var uiRoot = UIRoot.Ensure(transform);
            var rt = UIBuilder.Node(uiRoot.DialogLayer, "ArtifactForge");
            UIRoot.Stretch(rt);
            _root = rt.gameObject;
            var back = UIBuilder.Solid(rt, "Backdrop", new Color(0.075f, 0.09f, 0.145f, 0.985f));
            UIRoot.Stretch(back.rectTransform);

            // 作者原始640×360美术：仅移除中央黑色占位块（改放真正按钮），其余像素/位置/厚度保持1:1。
            LayoutTexture = Resources.Load<Texture2D>("UI/Forge/forge_layout");
            if (LayoutTexture != null)
            {
                LayoutTexture.filterMode = FilterMode.Point;
                LayoutTexture.wrapMode = TextureWrapMode.Clamp;
            }
            var artRt = UIBuilder.PlaceTopLeft(UIBuilder.Node(rt, "ProvidedForgeArt"), 0f, 0f, 640f, 360f);
            var art = artRt.gameObject.AddComponent<RawImage>();
            art.texture = LayoutTexture;
            art.raycastTarget = false;

            for (int i = 0; i < _gridIcons.Length; i++)
            {
                int index = i;
                int col = i % InventoryModel.BagWidth, row = i / InventoryModel.BagWidth;
                var cell = UIBuilder.PlaceTopLeft(UIBuilder.Node(artRt, "Material_" + i), CellX[col], CellY[row], 16f, 16f);
                var hit = cell.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
                var btn = cell.gameObject.AddComponent<Button>();
                btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => OnGridClicked(index));
                var iconRt = UIBuilder.Node(cell, "Icon");
                UIRoot.Stretch(iconRt);
                var icon = iconRt.gameObject.AddComponent<Image>();
                icon.raycastTarget = false;
                icon.preserveAspect = true;
                _gridIcons[i] = icon;

                // 悬停白光：与背包界面同款圆角高亮框（白色边框 + 半透明内填充），不挡图标、不接收射线。
                var hoverRt = UIBuilder.Node(cell, "Hover");
                UIRoot.Stretch(hoverRt);
                var hover = hoverRt.gameObject.AddComponent<Image>();
                hover.sprite = UISprites.RoundedHighlight(16);
                hover.type = Image.Type.Simple;
                hover.color = Color.white;
                hover.raycastTarget = false;
                hover.gameObject.SetActive(false);
                _gridHovers[i] = hover;

                // 神器的常驻红色滤镜：成品领取回到部件背包后，在锻造界面的格子里也能一眼认出。
                var artifactRt = UIBuilder.Node(cell, "ArtifactHighlight");
                UIRoot.Stretch(artifactRt);
                var artifactGlow = artifactRt.gameObject.AddComponent<Image>();
                artifactGlow.sprite = UISprites.RoundedHighlight(16);
                artifactGlow.type = Image.Type.Simple;
                artifactGlow.color = InventoryUI.ArtifactRed;
                artifactGlow.raycastTarget = false;
                artifactGlow.gameObject.SetActive(false);
                _gridArtifacts[i] = artifactGlow;

                var cellHover = cell.gameObject.AddComponent<UiHoverTarget>();
                cellHover.OnHoverEnter = () => OnGridHover(index);
                cellHover.OnHoverExit = () => { if (_hoverGrid == index) HideTip(); };
            }

            _leftIcon = BuildSlot(artRt, "LeftMaterialSlot", LeftSlotX, LeftSlotY, InputSide.Left, out _leftActive);
            _rightIcon = BuildSlot(artRt, "RightMaterialSlot", RightSlotX, RightSlotY, InputSide.Right, out _rightActive);
            _outIcon = BuildSlot(artRt, "ArtifactPreviewSlot", OutSlotX, OutSlotY, InputSide.Left, out _, false);
            // 下方格子的常驻红色滤镜：实体图标之上。
            var redRt = UIBuilder.Node(artRt, "ArtifactRedGlow");
            _redOverlay = redRt.gameObject.AddComponent<Image>();
            _redOverlay.sprite = UISprites.RoundedHighlight(16);
            _redOverlay.type = Image.Type.Simple;
            _redOverlay.color = InventoryUI.ArtifactRed;
            _redOverlay.raycastTarget = false;
            _redOverlay.gameObject.SetActive(false);

            _forgeButton = UIBuilder.TextButton(artRt, "ForgeButton", "锻造", 12f, out _, ForgeButtonW, ForgeButtonH);
            UIBuilder.PlaceTopLeft((RectTransform)_forgeButton.transform, ForgeButtonX, ForgeButtonY, ForgeButtonW, ForgeButtonH);
            _forgeButton.onClick.AddListener(TryForge);

            var costRt = UIBuilder.PlaceTopLeft(UIBuilder.Node(artRt, "ForgeCost"), 286f, 178f, 68f, 14f);
            _costLabel = UIBuilder.Label(costRt, "Text", ArtifactForgeRules.Cost + "金币", 11f, UISprites.Accent,
                TextAlignmentOptions.Center, outline: true);
            UIRoot.Stretch(_costLabel.rectTransform);

            // 右侧留白区域：按照要求写入神器的贴图/动作继承说明。
            var hintNode = UIBuilder.PlaceTopLeft(UIBuilder.Node(artRt, "InheritanceHint"), HintX, HintY, HintWidth, HintHeight);
            _hintLabel = UIBuilder.Label(hintNode, "Text", HintText, 12f, new Color(0.82f, 0.90f, 1f, 1f), TextAlignmentOptions.TopLeft);
            UIRoot.Stretch(_hintLabel.rectTransform);
            _hintLabel.enableWordWrapping = true;
            _hintLabel.overflowMode = TextOverflowModes.Overflow;
            _hintLabel.lineSpacing = 8f;

            var goldRt = UIBuilder.PlaceTopLeft(UIBuilder.Node(artRt, "OwnedGold"), 478f, 292f, 140f, 18f);
            _goldLabel = UIBuilder.Label(goldRt, "Text", "金币 0", 12f, UISprites.Accent, TextAlignmentOptions.Left, outline: true);
            UIRoot.Stretch(_goldLabel.rectTransform);

            var closeRt = UIBuilder.PlaceTopLeft(UIBuilder.Node(artRt, "CloseHint"), 392f, 326f, 230f, 16f);
            var closeHint = UIBuilder.Label(closeRt, "Text", "Esc 关闭锻造", 12f, UISprites.TextDim, TextAlignmentOptions.Left);
            UIRoot.Stretch(closeHint.rectTransform);

            BuildTooltip(rt);
            _root.SetActive(false);
        }

        private Image BuildSlot(Transform parent, string name, float x, float y, InputSide side, out Image activeFrame, bool interactive = true)
        {
            var slot = UIBuilder.PlaceTopLeft(UIBuilder.Node(parent, name), x, y, 16f, 16f);
            var iconRt = UIBuilder.Node(slot, "Icon");
            UIRoot.Stretch(iconRt);
            var icon = iconRt.gameObject.AddComponent<Image>();
            icon.raycastTarget = false;
            icon.preserveAspect = true;
            if (interactive)
            {
                var hit = slot.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
                var btn = slot.gameObject.AddComponent<Button>();
                btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;
                InputSide captured = side;
                btn.onClick.AddListener(() => OnInputClicked(captured));
                var hover = slot.gameObject.AddComponent<UiHoverTarget>();
                hover.OnHoverEnter = () => OnSlotHover(side);
                hover.OnHoverExit = () => HideTip();
                var frameRt = UIBuilder.Node(slot, "ActiveFrame");
                UIRoot.Stretch(frameRt);
                activeFrame = frameRt.gameObject.AddComponent<Image>();
                activeFrame.sprite = UISprites.RoundedHighlight(16);
                activeFrame.type = Image.Type.Simple;
                activeFrame.color = new Color(1f, 0.88f, 0.42f, 0.52f);
                activeFrame.raycastTarget = false;
            }
            else
            {
                activeFrame = null;
                var hover = slot.gameObject.AddComponent<UiHoverTarget>();
                hover.OnHoverEnter = OnOutputHover;
                hover.OnHoverExit = HideTip;
                // RawImage/透明Image才可被图形射线命中：为预览格加透明命中层。
                var hit = slot.gameObject.AddComponent<Image>();
                hit.color = new Color(0f, 0f, 0f, 0f);
                hit.raycastTarget = true;
                hit.transform.SetAsFirstSibling();
                // 成品格可点击领取：点击后神器离开成品格、追加到部件背包已有部件之后。
                var btn = slot.gameObject.AddComponent<Button>();
                btn.targetGraphic = hit;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(OnOutputClicked);

                var outHoverRt = UIBuilder.Node(slot, "Hover");
                UIRoot.Stretch(outHoverRt);
                var outHover = outHoverRt.gameObject.AddComponent<Image>();
                outHover.sprite = UISprites.RoundedHighlight(16);
                outHover.type = Image.Type.Simple;
                outHover.color = Color.white;
                outHover.raycastTarget = false;
                outHover.gameObject.SetActive(false);
                _outHover = outHover;
            }
            return icon;
        }

        private void BuildTooltip(Transform parent)
        {
            var tip = UIBuilder.PlaceTopLeft(UIBuilder.Node(parent, "ForgeTooltip"), 0f, 0f, 120f, 40f);
            _tipRoot = tip.gameObject;
            var bg = UIBuilder.Solid(tip, "Bg", new Color(0.86f, 0.91f, 1f, 1f));
            UIRoot.Stretch(bg.rectTransform);
            _tipText = UIBuilder.Label(tip, "Text", string.Empty, 12f, UISprites.TextDark, TextAlignmentOptions.TopLeft);
            _tipText.richText = true;
            UIRoot.Stretch(_tipText.rectTransform);
            _tipText.rectTransform.offsetMin = new Vector2(3f, 2f);
            _tipText.rectTransform.offsetMax = new Vector2(-3f, -2f);
            _tipRoot.SetActive(false);
        }

        public void Open()
        {
            if (_open || _model == null) return;
            EnsureBuilt();
            _leftIndex = _rightIndex = -1;
            _forged = null;
            _active = InputSide.Left;
            _hoverGrid = -1;
            _open = true;
            AnyOpen = true;
            Time.timeScale = 0f;
            _root.SetActive(true);
            HideTip();
            Refresh();
        }

        public void Close()
        {
            if (!_open) return;
            _open = false;
            AnyOpen = false;
            // 关闭界面时成品格若还有未领取的神器，自动放回背包，避免吞掉已付费的成品。
            if (_forged != null && _model != null) _model.ClaimForgedArtifact(_forged);
            _leftIndex = _rightIndex = -1;
            _forged = null;
            Time.timeScale = 1f;
            if (_root != null) _root.SetActive(false);
            HideTip();
            if (_boot != null && _boot.Hud != null) _boot.Hud.Visible = true;
        }

        private void Update()
        {
            if (!_open) return;
            if (Input.GetKeyDown(KeyCode.Escape)) Close();
        }

        private void LateUpdate()
        {
            if (!_open) return;
            Refresh();   // 在输入/按钮/金币变化后的同一帧同步预览
        }

        private bool IsStaged(int i) => i == _leftIndex || i == _rightIndex;

        public void TestClickCell(int index) => OnGridClicked(index);
        public void TestClickSlot(InputSide side) => OnInputClicked(side);
        public void TestClickForge() { if (_forgeButton != null && _forgeButton.interactable) _forgeButton.onClick.Invoke(); }
        public void TestClickOutput() => OnOutputClicked();
        public void TestHoverGrid(int index) => OnGridHover(index);

        private void OnGridClicked(int index)
        {
            if (!_open || _model == null) return;
            // 成品还在成品格时先领取成品；未领取前不能清掉它去开下一炉。
            if (_forged != null) return;
            var part = _model.PartsBag[index];
            if (!ArtifactForgeRules.CanUseAsMaterial(part) || IsStaged(index)) return;
            if (_active == InputSide.Left)
            {
                var right = Staged(_rightIndex);
                if (right != null && (!ArtifactForgeRules.CanUseAsMaterial(part) || part.Slot != right.Slot || part.Weapon == right.Weapon)) return;
                _leftIndex = index;
                if (_rightIndex < 0) _active = InputSide.Right;
            }
            else
            {
                var left = Staged(_leftIndex);
                if (left != null && (part.Slot != left.Slot || part.Weapon == left.Weapon)) return;
                _rightIndex = index;
                if (_leftIndex < 0) _active = InputSide.Left;
            }
            HideTip();
            Refresh();
        }

        private void OnInputClicked(InputSide side)
        {
            if (!_open) return;
            if (_forged != null) return;   // 先点击成品领取，再重新选择投入侧
            if (side == InputSide.Left)
            {
                if (_leftIndex >= 0) _leftIndex = -1;
                _active = InputSide.Left;
            }
            else
            {
                if (_rightIndex >= 0) _rightIndex = -1;
                _active = InputSide.Right;
            }
            HideTip();
            Refresh();
        }

        private void TryForge()
        {
            if (!_open || _boot == null || _model == null) return;
            var preview = PreviewArtifact;
            if (preview == null || _forged != null || _boot.Gold < ArtifactForgeRules.Cost) return;
            if (!_boot.TrySpendGold(ArtifactForgeRules.Cost)) return;
            var made = _model.ForgeParts(_leftIndex, _rightIndex);
            if (made == null)
            {
                _boot.AddGold(ArtifactForgeRules.Cost);
                return;
            }
            _forged = made;
            _leftIndex = _rightIndex = -1;
            _active = InputSide.Left;
            _hoverGrid = -1;
            HideTip();
            Refresh();
            Debug.Log("[Forge] forged " + WeaponText.ArtifactName(made) + " cost=" + ArtifactForgeRules.Cost + " goldLeft=" + _boot.Gold);
        }

        /// <summary>点击成品格里的成品：从成品格消失并追加到部件背包已有部件之后；随后可以开始下一炉锻造。</summary>
        private void OnOutputClicked()
        {
            if (!_open || _model == null) return;
            if (_forged == null) return;   // 虚影只是预览，不能领取
            var made = _forged;
            int bagIndex = _model.ClaimForgedArtifact(made);
            if (bagIndex < 0) return;
            _forged = null;
            HideTip();
            Refresh();
            Debug.Log("[Forge] claimed " + WeaponText.ArtifactName(made) + " bagIndex=" + bagIndex);
        }

        private void Refresh()
        {
            if (!_open || _model == null) return;
            for (int i = 0; i < _gridIcons.Length; i++)
            {
                var part = _model.PartsBag[i];
                // 锻造界面的部件背包显示全部部件（含已领取的神器）；神器只能看/不能当材料。
                bool show = part != null && !IsStaged(i);
                var icon = _gridIcons[i];
                icon.enabled = show;
                icon.sprite = show ? WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16) : null;
                icon.color = Color.white;
                bool artGlow = show && part.IsArtifact;
                if (_gridArtifacts[i] != null && _gridArtifacts[i].gameObject.activeSelf != artGlow)
                    _gridArtifacts[i].gameObject.SetActive(artGlow);
            }
            SetSlot(_leftIcon, _leftActive, _leftIndex, InputSide.Left, false);
            SetSlot(_rightIcon, _rightActive, _rightIndex, InputSide.Right, false);
            var preview = PreviewArtifact;
            PartInstance display = _forged != null ? _forged : preview;
            bool showOut = display != null;
            _outIcon.enabled = showOut;
            _outIcon.sprite = display != null ? WeaponCatalog.LoadSprite(display.Weapon, display.Slot, 16) : null;
            _outIcon.color = display == null ? Color.clear : (_forged != null ? Color.white : new Color(1f, 1f, 1f, 0.46f));
            _redOverlay.gameObject.SetActive(_forged != null);
            _redOverlay.rectTransform.anchorMin = _redOverlay.rectTransform.anchorMax = new Vector2(0f, 1f);
            _redOverlay.rectTransform.pivot = new Vector2(0f, 1f);
            _redOverlay.rectTransform.anchoredPosition = new Vector2(OutSlotX, -OutSlotY);
            _redOverlay.rectTransform.sizeDelta = new Vector2(16f, 16f);
            bool can = preview != null && _forged == null && _boot != null && _boot.Gold >= ArtifactForgeRules.Cost;
            if (_forgeButton != null) _forgeButton.interactable = can;
            if (_costLabel != null) _costLabel.color = (_boot != null && _boot.Gold >= ArtifactForgeRules.Cost) ? UISprites.Accent : new Color(1f, 0.38f, 0.32f, 1f);
            if (_goldLabel != null) _goldLabel.text = "金币 " + (_boot != null ? _boot.Gold : 0);
            if (_hintLabel != null) _hintLabel.text = HintText;
            if (_outHover != null && display == null && _outHover.gameObject.activeSelf) _outHover.gameObject.SetActive(false);
            ApplyHoverHighlights();
        }

        private void SetSlot(Image icon, Image activeFrame, int index, InputSide side, bool ghost)
        {
            var part = Staged(index);
            icon.enabled = part != null;
            icon.sprite = part != null ? WeaponCatalog.LoadSprite(part.Weapon, part.Slot, 16) : null;
            icon.color = Color.white;
            if (activeFrame != null) activeFrame.gameObject.SetActive(_active == side && _forged == null);
        }

        private void OnSlotHover(InputSide side)
        {
            var part = Staged(side == InputSide.Left ? _leftIndex : _rightIndex);
            if (part != null) ShowTip(WeaponText.PartTooltip(part)); else HideTip();
        }

        /// <summary>悬停部件背包格：显示与背包界面一致的白色高亮和部件/神器介绍；格子为空或被暂存时不显示。</summary>
        private void OnGridHover(int index)
        {
            if (!_open || _model == null || index < 0 || index >= InventoryModel.BagSize) { HideTip(); return; }
            var part = _model.PartsBag[index];
            if (part == null || IsStaged(index)) { HideTip(); return; }
            _hoverGrid = index;
            ApplyHoverHighlights();
            ShowTip(WeaponText.PartTooltip(part));
        }

        private void ApplyHoverHighlights()
        {
            for (int i = 0; i < _gridHovers.Length; i++)
            {
                if (_gridHovers[i] == null) continue;
                bool on = _open && i == _hoverGrid && _model != null && _model.PartsBag[i] != null && !IsStaged(i);
                if (_gridHovers[i].gameObject.activeSelf != on) _gridHovers[i].gameObject.SetActive(on);
            }
        }

        private void OnOutputHover()
        {
            var display = _forged != null ? _forged : PreviewArtifact;
            if (display == null) { HideTip(); return; }
            if (_outHover != null) _outHover.gameObject.SetActive(true);
            ShowTip(WeaponText.PartTooltip(display));
        }

        private void ShowTip(string text)
        {
            if (_tipRoot == null) return;
            Vector2 c = PointerCanvas();
            _tipText.text = text;
            _tipContent = text;
            _tipText.ForceMeshUpdate();
            float w = Mathf.Max(48f, Mathf.CeilToInt(_tipText.preferredWidth) + 8f);
            float h = Mathf.Max(16f, Mathf.CeilToInt(_tipText.preferredHeight) + 4f);
            var rt = (RectTransform)_tipRoot.transform;
            rt.sizeDelta = new Vector2(w, h);
            Rect view = rt.parent is RectTransform pr ? pr.rect : new Rect(0f, 0f, 640f, 360f);
            float top = Mathf.Max(6f, Mathf.Min(c.y, view.height - h - 6f));
            float x = c.x + 12f;
            if (x + w > view.width - 6f) x = Mathf.Max(6f, view.width - 6f - w);
            rt.anchoredPosition = new Vector2(x, -top);
            _tipRoot.SetActive(true);
        }

        private Vector2 PointerCanvas()
        {
            return _useTestPointer ? _testPointerCanvas : UIRoot.ScreenToCanvas(Input.mousePosition);
        }

        /// <summary>测试用：注入 Canvas（左上原点）鼠标坐标，让悬停提示框的位置可复现；实际游玩不调用。</summary>
        public void SetTestPointerCanvas(Vector2 canvasPosition)
        {
            _useTestPointer = true;
            _testPointerCanvas = canvasPosition;
        }
        public void ClearTestPointer() => _useTestPointer = false;

        private void HideTip()
        {
            _tipContent = string.Empty;
            if (_tipRoot != null) _tipRoot.SetActive(false);
            if (_hoverGrid != -1) { _hoverGrid = -1; ApplyHoverHighlights(); }
            if (_outHover != null && _outHover.gameObject.activeSelf) _outHover.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            if (_open) Close();
        }

        public void TestHoverOutput(Vector2 canvasPointer)
        {
            // 走与悬停回调相同的文本生成；指针坐标直接作为候选位置验证边界。
            var display = _forged != null ? _forged : PreviewArtifact;
            if (display == null) { HideTip(); return; }
            if (_outHover != null) _outHover.gameObject.SetActive(true);
            ShowTipAt(WeaponText.PartTooltip(display), canvasPointer);
        }
        private void ShowTipAt(string text, Vector2 c)
        {
            _tipText.text = text; _tipContent = text; _tipText.ForceMeshUpdate();
            float w = Mathf.Max(48f, Mathf.CeilToInt(_tipText.preferredWidth) + 8f);
            float h = Mathf.Max(16f, Mathf.CeilToInt(_tipText.preferredHeight) + 4f);
            var rt = (RectTransform)_tipRoot.transform; rt.sizeDelta = new Vector2(w, h);
            Rect view = rt.parent is RectTransform pr ? pr.rect : new Rect(0f, 0f, 640f, 360f);
            float top = Mathf.Max(6f, Mathf.Min(c.y, view.height - h - 6f));
            float x = c.x + 12f; if (x + w > view.width - 6f) x = Mathf.Max(6f, view.width - 6f - w);
            rt.anchoredPosition = new Vector2(x, -top); _tipRoot.SetActive(true);
        }
    }
}
