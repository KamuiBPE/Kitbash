// BuffHud.cs
// 第四轮 Q 增益 HUD：屏幕底部居中、离底16px的16×16主题图标；彩色液面在白色边框/图案下方，随剩余时间由满到空下沉。
// 悬停显示与Q技能一致的说明；文本框读取Canvas实际宽高，若靠下/靠右可能出画则自动向上/向左回拉。
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Combat;
using Kitbash.Weapons;
using Kitbash.UI;

namespace Kitbash
{
    public class BuffHud : MonoBehaviour
    {
        public const float IconSize = 16f;
        public const float BottomGap = 16f;
        public const float IconGap = 4f;
        public const float TooltipScreenMargin = 6f;
        public const float TooltipPointerGap = 12f;
        private static readonly WeaponType[] Order =
        {
            WeaponType.KnightSword, WeaponType.Spear, WeaponType.Axe, WeaponType.Katana
        };

        private class Slot
        {
            public WeaponType Type;
            public RectTransform Root;
            public RawImage Liquid;
            public RawImage White;
            public RawImage Shadow;
            public float Ratio;
            public Color LiquidColor;
        }

        private readonly List<Slot> _slots = new List<Slot>();
        private PlayerCombat _combat;
        private bool _built;
        private RectTransform _layer;
        private RectTransform _tooltipRoot;
        private TMP_Text _tooltipText;
        private WeaponType? _hovered;
        private bool _useTestPointer;
        private Vector2 _testPointerCanvas;
        private string _tooltipContent = string.Empty;

        public bool TooltipVisible => _tooltipRoot != null && _tooltipRoot.gameObject.activeSelf;
        public string TooltipContent => _tooltipContent;
        public RectTransform TooltipRectTransform => _tooltipRoot;
        public int ActiveCount { get; private set; }

        public void Bind(PlayerCombat combat) { _combat = combat; }

        private static string Key(WeaponType type)
        {
            switch (type)
            {
                case WeaponType.KnightSword: return "knightsword";
                case WeaponType.Spear: return "spear";
                case WeaponType.Axe: return "axe";
                default: return "katana";
            }
        }

        /// <summary>图标悬停说明：第一行武器Q标题，后面是换行后的完整Q技能描述（文字与后部Q部件说明同源）。</summary>
        public static string TooltipFor(WeaponType type)
        {
            return WeaponText.Weapon(type) + "·Q\n" + TooltipText.Wrap(WeaponText.PartSkill(type, PartSlot.Rear));
        }

        private static Texture2D LoadTexture(string key)
        {
            var tex = Resources.Load<Texture2D>("UI/Buff/q_buff_" + key);
            if (tex == null)
            {
                Debug.LogWarning("[BuffHud] 缺少Q增益图标贴图 UI/Buff/q_buff_" + key);
                return null;
            }
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            var uiRoot = UIRoot.Ensure(transform);
            _layer = UIBuilder.Node(uiRoot.HudLayer, "QBuffLayer");
            UIRoot.Stretch(_layer);
            foreach (var type in Order)
            {
                string key = Key(type);
                Texture2D icon = LoadTexture(key);
                Texture2D mask = LoadTexture(key + "_mask");
                var rt = UIBuilder.Node(_layer, "QBuff_" + type);
                rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
                rt.pivot = new Vector2(0.5f, 0f);
                rt.anchoredPosition = new Vector2(0f, BottomGap);
                rt.sizeDelta = new Vector2(IconSize, IconSize);

                var shadowRt = UIBuilder.Node(rt, "Shadow");
                UIRoot.Stretch(shadowRt);
                shadowRt.anchoredPosition = new Vector2(0f, -1f);
                var shadow = shadowRt.gameObject.AddComponent<RawImage>();
                shadow.texture = icon;
                shadow.color = new Color(0.03f, 0.04f, 0.08f, 0.72f);
                shadow.raycastTarget = false;

                var liquidRt = UIBuilder.Node(rt, "Liquid");
                liquidRt.anchorMin = liquidRt.anchorMax = new Vector2(0.5f, 0f);
                liquidRt.pivot = new Vector2(0.5f, 0f);
                liquidRt.anchoredPosition = Vector2.zero;
                liquidRt.sizeDelta = new Vector2(IconSize, IconSize);
                var liquid = liquidRt.gameObject.AddComponent<RawImage>();
                liquid.texture = mask;
                liquid.color = WeaponTheme.QColor(type);
                liquid.raycastTarget = false;

                var whiteRt = UIBuilder.Node(rt, "White");
                UIRoot.Stretch(whiteRt);
                var white = whiteRt.gameObject.AddComponent<RawImage>();
                white.texture = icon;
                white.color = Color.white;
                white.raycastTarget = false;

                var hit = UIBuilder.Solid(rt, "HoverArea", new Color(0f, 0f, 0f, 0f));
                UIRoot.Stretch(hit.rectTransform);
                hit.raycastTarget = true;
                var target = hit.gameObject.AddComponent<UiHoverTarget>();
                WeaponType captured = type;
                target.OnHoverEnter = () => OnBuffHover(captured);
                target.OnHoverExit = () => OnBuffHoverExit(captured);

                rt.gameObject.SetActive(false);
                _slots.Add(new Slot { Type = type, Root = rt, Liquid = liquid, White = white, Shadow = shadow });
            }

            var tip = UIBuilder.Node(uiRoot.OverlayLayer, "QBuffTooltip");
            _tooltipRoot = tip;
            tip.anchorMin = tip.anchorMax = new Vector2(0f, 1f);
            tip.pivot = new Vector2(0f, 1f);
            var bg = UIBuilder.Solid(tip, "Bg", new Color(0.86f, 0.91f, 1.00f, 1f));
            UIRoot.Stretch(bg.rectTransform);
            _tooltipText = UIBuilder.Label(tip, "Text", string.Empty, 12f, UISprites.TextDark, TextAlignmentOptions.Left);
            UIRoot.Stretch(_tooltipText.rectTransform);
            _tooltipText.rectTransform.offsetMin = new Vector2(3f, 2f);
            _tooltipText.rectTransform.offsetMax = new Vector2(-3f, -2f);
            tip.gameObject.SetActive(false);
        }

        private bool ActiveOf(WeaponType type, out float remaining, out float duration)
        {
            duration = QDurationFor(type);
            remaining = 0f;
            if (_combat == null) return false;
            switch (type)
            {
                case WeaponType.KnightSword: remaining = _combat.KnightQRemaining; break;
                case WeaponType.Spear: remaining = _combat.SpearQRemaining; break;
                case WeaponType.Axe: remaining = _combat.AxeQRemaining; break;
                default: remaining = _combat.IaiBuffRemaining; break;
            }
            return remaining > 0f;
        }

        public static float QDurationFor(WeaponType type)
        {
            return type == WeaponType.Katana ? KatanaRules.IaiBuffDuration : PlayerCombat.QBuffDuration;
        }

        private void Update()
        {
            if (_combat == null) return;
            EnsureBuilt();
            int active = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!ActiveOf(s.Type, out float remaining, out float duration))
                {
                    if (s.Root.gameObject.activeSelf) s.Root.gameObject.SetActive(false);
                    s.Ratio = 0f;
                    if (_hovered.HasValue && _hovered.Value == s.Type) HideTooltip();
                    continue;
                }
                active++;
            }
            ActiveCount = active;
            int visualIndex = 0;
            for (int i = 0; i < _slots.Count; i++)
            {
                var s = _slots[i];
                if (!ActiveOf(s.Type, out float remaining, out float duration)) continue;
                float ratio = Mathf.Clamp01(remaining / Mathf.Max(0.01f, duration));
                s.Ratio = ratio;
                s.LiquidColor = WeaponTheme.QColor(s.Type);
                if (!s.Root.gameObject.activeSelf) s.Root.gameObject.SetActive(true);
                // 以“当前显示的全部增益”为整体居中；只有一枚时x=0，底边永远在Canvas y=16。
                float x = (visualIndex - (active - 1) * 0.5f) * (IconSize + IconGap);
                s.Root.anchoredPosition = new Vector2(x, BottomGap);
                s.Root.sizeDelta = new Vector2(IconSize, IconSize);
                visualIndex++;

                // 液面：只取掩码底部 ratio 段（真实16px内高），随剩余时间下降，不拉伸不变形。
                s.Liquid.gameObject.SetActive(ratio > 0.001f);
                s.Liquid.color = s.LiquidColor;
                var lr = s.Liquid.rectTransform;
                lr.anchoredPosition = Vector2.zero;
                lr.sizeDelta = new Vector2(IconSize, IconSize * ratio);
                s.Liquid.uvRect = new Rect(0f, 0f, 1f, ratio);
                s.White.color = Color.white;
                s.Shadow.color = new Color(0.03f, 0.04f, 0.08f, 0.72f);
            }
        }

        private Vector2 PointerCanvas()
        {
            return _useTestPointer ? _testPointerCanvas : UIRoot.ScreenToCanvas(Input.mousePosition);
        }

        private void OnBuffHover(WeaponType type)
        {
            if (_combat == null) return;
            EnsureBuilt();
            if (!ActiveOf(type, out float remaining, out float duration) || remaining <= 0f) return;
            _hovered = type;
            _tooltipContent = TooltipFor(type);
            _tooltipText.text = _tooltipContent;
            _tooltipRoot.gameObject.SetActive(true);
            _tooltipText.ForceMeshUpdate();
            float width = Mathf.Max(48f, Mathf.CeilToInt(_tooltipText.preferredWidth) + 8f);
            float height = Mathf.Max(16f, Mathf.CeilToInt(_tooltipText.preferredHeight) + 4f);
            Vector2 c = PointerCanvas();
            Rect view = _tooltipRoot.parent is RectTransform parentRt ? parentRt.rect
                : new Rect(0f, 0f, UIRoot.DesignWidth, UIRoot.DesignHeight);
            float top = Mathf.Min(c.y, view.height - height - TooltipScreenMargin);
            top = Mathf.Max(TooltipScreenMargin, top);
            float x = c.x + TooltipPointerGap;
            if (x + width > view.width - TooltipScreenMargin) x = view.width - TooltipScreenMargin - width;
            x = Mathf.Max(TooltipScreenMargin, x);
            _tooltipRoot.pivot = new Vector2(0f, 1f);
            _tooltipRoot.sizeDelta = new Vector2(width, height);
            _tooltipRoot.anchoredPosition = new Vector2(x, -top);
        }

        private void OnBuffHoverExit(WeaponType type)
        {
            if (_hovered.HasValue && _hovered.Value == type) HideTooltip();
        }

        private void HideTooltip()
        {
            _hovered = null;
            if (_tooltipRoot != null) _tooltipRoot.gameObject.SetActive(false);
        }

        private void OnDisable()
        {
            HideTooltip();
        }

        public void TestSetPointerCanvas(Vector2 canvasPosition)
        {
            _useTestPointer = true;
            _testPointerCanvas = canvasPosition;
        }

        public void ClearTestPointer()
        {
            _useTestPointer = false;
            HideTooltip();
        }

        /// <summary>走与EventSystem悬停回调相同的入口；坐标原点左上，单位Canvas像素。</summary>
        public void TestHover(WeaponType type, Vector2 canvasPointer)
        {
            _useTestPointer = true;
            _testPointerCanvas = canvasPointer;
            OnBuffHover(type);
        }

        public void TestExitHover() => HideTooltip();

        public bool IsIconVisible(WeaponType type)
        {
            EnsureBuilt();
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Type == type) return _slots[i].Root.gameObject.activeSelf;
            return false;
        }

        public RectTransform IconRect(WeaponType type)
        {
            EnsureBuilt();
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Type == type) return _slots[i].Root;
            return null;
        }

        public float FillAmount(WeaponType type)
        {
            EnsureBuilt();
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Type == type) return _slots[i].Ratio;
            return 0f;
        }

        public Color FillColor(WeaponType type)
        {
            EnsureBuilt();
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Type == type) return _slots[i].Liquid.color;
            return Color.clear;
        }

        public RectTransform LiquidRect(WeaponType type)
        {
            EnsureBuilt();
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Type == type) return _slots[i].Liquid.rectTransform;
            return null;
        }

        public RawImage WhiteIcon(WeaponType type)
        {
            EnsureBuilt();
            for (int i = 0; i < _slots.Count; i++) if (_slots[i].Type == type) return _slots[i].White;
            return null;
        }
    }
}
