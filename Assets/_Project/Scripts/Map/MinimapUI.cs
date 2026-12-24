// MinimapUI.cs
// 作用：小地图与大地图——按 3.3 规则“靠近 4 格才揭示”，进入房间后标类型，Boss 房提前亮符号。
// 技巧：uGUI 版不再每帧 OnGUI 重画，而是把房间/通道做成 Image 子节点，只在“揭示集合变化 / 切换大地图 /
//       换层”时重建一次；玩家光点单独每帧挪动。这样躲开了每帧创建 GameObject 的开销。
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Kitbash.Map;

namespace Kitbash.UI
{
    /// <summary>小地图 + 大地图（M 键切换，Esc 关闭）。uGUI 版。</summary>
    public class MinimapUI : MonoBehaviour
    {
        public RoomGraph Graph;
        public PlayerController Player;
        /// <summary>提供战斗状态与传送实现；由 GameBootstrap 在 Awake 中注入。</summary>
        public GameBootstrap Boot;
        public float RevealRadius = 4f;
        /// <summary>初始房不显示小地图；进入地牢后由 GameBootstrap 打开。</summary>
        public bool Visible = true;

        private readonly HashSet<int> _revealedRooms = new HashSet<int>();
        private readonly HashSet<int> _enteredRooms = new HashSet<int>();
        private readonly HashSet<int> _revealedCorridors = new HashSet<int>();
        private bool _bigMap;

        public bool BigMapOpen => _bigMap;

        private bool _built;
        private bool _dirty = true;
        private GameObject _miniRoot, _bigRoot;
        private RectTransform _miniContent, _bigContent;
        private Image _miniDot, _bigDot;
        private TMP_Text _miniLayer, _bigTitle, _bigHint;

        // 小地图/大地图面板尺寸（Canvas 单位 = 1080p 下的 1/3）
        private const float MiniW = 76f, MiniH = 57f;
        private const float BigW = 240f, BigH = 173f;
        private const float BigTop = 20f, BigFooter = 18f;

        public void SetGraph(RoomGraph graph)
        {
            Graph = graph;
            _revealedRooms.Clear();
            _enteredRooms.Clear();
            _revealedCorridors.Clear();
            _bigMap = false;
            _dirty = true;
        }

        /// <summary>供自动化测试直接开关大地图；打开同样受「战斗中不可打开」限制。</summary>
        public void SetBigMap(bool open)
        {
            if (open && !CanOpenBigMap()) { _bigMap = false; _dirty = true; return; }
            _bigMap = open;
            _dirty = true;
        }

        /// <summary>大地图能否打开/保持打开：在游玩中、界面可见、未被暂停，且当前不在战斗中。</summary>
        public bool CanOpenBigMap()
        {
            return Graph != null && Player != null && Visible && Time.timeScale > 0f && (Boot == null || !Boot.IsInCombat);
        }

        /// <summary>与 M 键完全一致的开关入口（自动化测试也用它）：战斗中不能打开；已打开再按则关闭。</summary>
        public bool TryToggleBigMap()
        {
            if (_bigMap) { _bigMap = false; _dirty = true; return false; }
            if (!CanOpenBigMap()) return false;
            _bigMap = true;
            _dirty = true;
            return true;
        }

        private void Update()
        {
            if (Graph == null || Player == null) return;

            Vector2 p = Player.transform.position;

            for (int i = 0; i < Graph.Rooms.Count; i++)
            {
                var room = Graph.Rooms[i];
                if (!_revealedRooms.Contains(i) && DistanceToRect(p, room.WorldRect) <= RevealRadius)
                {
                    _revealedRooms.Add(i);
                    _dirty = true;
                }
                if (room.WorldRect.Contains(p) && _enteredRooms.Add(i))
                {
                    _revealedRooms.Add(i);
                    _dirty = true;
                }
            }

            for (int i = 0; i < Graph.Corridors.Count; i++)
            {
                if (!_revealedCorridors.Contains(i) &&
                    DistanceToRect(p, Graph.Corridors[i].WorldRect) <= RevealRadius)
                {
                    _revealedCorridors.Add(i);
                    _dirty = true;
                }
            }

            if (Input.GetKeyDown(KeyCode.M)) TryToggleBigMap();
            // 已打开时进入战斗 / 被暂停 / 打开背包（timeScale=0）都立即收起大地图，战斗中始终不可用。
            if (_bigMap && (Input.GetKeyDown(KeyCode.Escape) || !CanOpenBigMap())) { _bigMap = false; _dirty = true; }

            EnsureBuilt();
            ApplyVisibility();

            if (_dirty) Rebuild();
            UpdateDot();
        }

        private void EnsureBuilt()
        {
            if (_built) return;
            _built = true;

            var uiRoot = UIRoot.Ensure(transform);

            // ---- 小地图 ----
            var mini = UIBuilder.Node(uiRoot.HudLayer, "Minimap");
            UIBuilder.PlaceTopRight(mini, 3f, 3f, MiniW, MiniH);
            _miniRoot = mini.gameObject;
            var miniBg = UIBuilder.Box(mini, "Bg", UISprites.Panel);
            UIRoot.Stretch(miniBg.rectTransform);

            _miniContent = UIBuilder.Node(mini, "Content");
            // 上 2 让开面板边，下 16 让开底部的层数文字
            _miniContent.anchorMin = Vector2.zero;
            _miniContent.anchorMax = Vector2.one;
            _miniContent.offsetMin = new Vector2(2f, 16f);
            _miniContent.offsetMax = new Vector2(-2f, -2f);

            var miniLabel = UIBuilder.Node(mini, "Label");
            UIBuilder.PlaceBottomCenter(miniLabel, 2f, MiniW - 6f, 14f);
            _miniLayer = UIBuilder.Label(miniLabel, "Text", "M 地图", 12f, UISprites.TextMutedDark,
                TextAlignmentOptions.Center);
            UIRoot.Stretch(_miniLayer.rectTransform);

            // ---- 大地图 ----
            var big = UIBuilder.Node(uiRoot.DialogLayer, "BigMap");
            UIRoot.Stretch(big);
            _bigRoot = big.gameObject;

            var dim = UIBuilder.Solid(big, "Dim", new Color(0f, 0f, 0f, 0.75f));
            UIRoot.Stretch(dim.rectTransform);

            var bigPanel = UIBuilder.Node(big, "Panel");
            bigPanel.anchorMin = bigPanel.anchorMax = new Vector2(0.5f, 0.5f);
            bigPanel.pivot = new Vector2(0.5f, 0.5f);
            bigPanel.anchoredPosition = Vector2.zero;
            bigPanel.sizeDelta = new Vector2(BigW, BigH);
            var bigBg = UIBuilder.Box(bigPanel, "Bg", UISprites.Panel);
            UIRoot.Stretch(bigBg.rectTransform);

            var titleRoot = UIBuilder.Node(bigPanel, "Title");
            UIBuilder.PlaceTopLeft(titleRoot, 8f, 6f, BigW - 16f, 16f);
            _bigTitle = UIBuilder.Label(titleRoot, "Text", "本层地图（M / Esc 关闭）", 12f,
                UISprites.TextDark, TextAlignmentOptions.Left);
            UIRoot.Stretch(_bigTitle.rectTransform);

            _bigContent = UIBuilder.Node(bigPanel, "Content");
            // 上 20 让开标题行，下 18 让开底部的传送提示，左右各留 4
            _bigContent.anchorMin = Vector2.zero;
            _bigContent.anchorMax = Vector2.one;
            _bigContent.offsetMin = new Vector2(4f, BigFooter);
            _bigContent.offsetMax = new Vector2(-4f, -BigTop);

            // 底部提示：亮边房间 = 进入过且已通关，可点击传送到该房间正中央；通道不可传送。
            var hintRoot = UIBuilder.Node(bigPanel, "Hint");
            hintRoot.anchorMin = hintRoot.anchorMax = new Vector2(0f, 0f);
            hintRoot.pivot = new Vector2(0f, 0f);
            hintRoot.anchoredPosition = new Vector2(8f, 3f);
            hintRoot.sizeDelta = new Vector2(BigW - 16f, 14f);
            _bigHint = UIBuilder.Label(hintRoot, "Text", "亮边房间（已通关）点击传送到中央", 12f,
                UISprites.TextMutedDark, TextAlignmentOptions.Left);
            UIRoot.Stretch(_bigHint.rectTransform);

            // 玩家光点挂在内容节点下，重建时按名字跳过
            _miniDot = UIBuilder.Solid(_miniContent, "Player", new Color(1f, 0.9f, 0.3f, 1f));
            _miniDot.rectTransform.sizeDelta = new Vector2(2f, 2f);

            _bigDot = UIBuilder.Solid(_bigContent, "Player", new Color(1f, 0.9f, 0.3f, 1f));
            _bigDot.rectTransform.sizeDelta = new Vector2(4f, 4f);

            _miniRoot.SetActive(false);
            _bigRoot.SetActive(false);
        }

        private void ApplyVisibility()
        {
            if (_miniRoot == null) return;

            // 背包/商店/暂停等界面打开时 timeScale=0，此时不该再显示小地图（否则会和界面标题重叠）
            bool show = Visible && Time.timeScale > 0f;
            if (_miniRoot.activeSelf != show) _miniRoot.SetActive(show);
            bool bigOn = show && _bigMap;
            if (_bigRoot.activeSelf != bigOn) _bigRoot.SetActive(bigOn);
        }

        // ---------------- 重建静态内容 ----------------

        private void Rebuild()
        {
            _dirty = false;
            if (Graph == null) return;

            if (Visible && !_bigMap)
            {
                BuildInto(_miniContent, MiniW - 4f, MiniH - 18f, false);
            }
            else if (Visible && _bigMap)
            {
                BuildInto(_bigContent, BigW - 8f, BigH - BigTop - BigFooter, true);
                if (_bigTitle != null) _bigTitle.text = "第 " + Graph.Layer + " 层地图（M / Esc 关闭）";
            }

            // 第七轮 #4：玩家光点永远压在地图房间/通道之上（之前被后建的房间块盖住了）
            if (_miniDot != null) _miniDot.transform.SetAsLastSibling();
            if (_bigDot != null) _bigDot.transform.SetAsLastSibling();
        }

        /// <summary>
        /// 把通道/房间/符号铺进指定容器；坐标以容器左上角为原点。
        /// 小地图和大地图共用同一份探索记录：只画已揭示的通道与房间，大地图不再显示未探索内容。
        /// interactive=true（大地图）时给房间块加点击层：只有「进入过且已通关」的房间可点击传送；通道永远不可点击。
        /// </summary>
        private void BuildInto(RectTransform content, float innerW, float innerH, bool interactive)
        {
            // 清空旧内容，但保留玩家光点
            for (int i = content.childCount - 1; i >= 0; i--)
            {
                var child = content.GetChild(i);
                if (child.name == "Player") continue;
                Destroy(child.gameObject);
            }

            Rect bounds = PaddedBounds(Graph.WorldBounds(), 2f);
            float scale = Mathf.Min(innerW / Mathf.Max(bounds.width, 1f), innerH / Mathf.Max(bounds.height, 1f));

            // 通道
            for (int i = 0; i < Graph.Corridors.Count; i++)
            {
                if (!_revealedCorridors.Contains(i)) continue;
                Rect r = ToCanvasRect(Graph.Corridors[i].WorldRect, bounds, scale);
                var img = UIBuilder.Solid(content, "C" + i, new Color(0.22f, 0.24f, 0.3f, 0.95f));
                ApplyRect(img.rectTransform, r);
                img.raycastTarget = false;   // 通道不能点击传送
            }

            // 房间
            for (int i = 0; i < Graph.Rooms.Count; i++)
            {
                var room = Graph.Rooms[i];
                if (!_revealedRooms.Contains(i)) continue;

                bool entered = _enteredRooms.Contains(i);
                bool showSymbol = entered || room.Type == RoomType.Boss;
                bool teleportable = entered && Boot != null && Boot.IsRoomClearedForTeleport(i);

                Rect r = ToCanvasRect(room.WorldRect, bounds, scale);
                Color color = showSymbol ? RoomGraph.ColorOf(room.Type) : new Color(0.28f, 0.3f, 0.36f, 0.95f);
                var img = UIBuilder.Solid(content, "R" + i, color);
                ApplyRect(img.rectTransform, r);

                if (interactive)
                {
                    img.raycastTarget = true;
                    int roomId = i;
                    var btn = img.gameObject.AddComponent<Button>();
                    btn.targetGraphic = img;
                    btn.interactable = teleportable;
                    btn.transition = teleportable ? Selectable.Transition.ColorTint : Selectable.Transition.None;
                    if (teleportable)
                    {
                        ColorBlock cb = btn.colors;
                        cb.normalColor = Color.white;
                        cb.highlightedColor = new Color(1.22f, 1.22f, 1.22f, 1f);
                        cb.pressedColor = new Color(0.72f, 0.72f, 0.78f, 1f);
                        cb.selectedColor = Color.white;
                        cb.disabledColor = Color.white;
                        cb.fadeDuration = 0.05f;
                        btn.colors = cb;
                    }
                    btn.onClick.AddListener(() => OnBigMapRoomClicked(roomId));

                    // 亮边 = 已进入且已通关（普通房进入过即可；怪物/Boss 房必须清场），提示可点击传送。
                    if (teleportable)
                    {
                        var glow = UIBuilder.Node(content, "T" + i);
                        ApplyRect(glow, r);
                        var glowImg = glow.gameObject.AddComponent<Image>();
                        glowImg.sprite = UISprites.RoundedHighlight(16);
                        glowImg.type = Image.Type.Simple;
                        glowImg.color = new Color(1f, 0.92f, 0.55f, 0.95f);
                        glowImg.raycastTarget = false;
                    }
                }

                string symbol = SymbolOf(room.Type);
                if (showSymbol && !string.IsNullOrEmpty(symbol) && r.width >= 10f && r.height >= 12f)
                {
                    var t = UIBuilder.Label(content, "S" + i, symbol, 12f, new Color(0.05f, 0.05f, 0.05f),
                        TextAlignmentOptions.Center);
                    ApplyRect(t.rectTransform, r);
                }
            }
        }

        /// <summary>大地图点击房间：只有进入过、已通关（怪物房已清场）且当前不在战斗中的房间才能传送。</summary>
        private void OnBigMapRoomClicked(int roomId)
        {
            if (!_bigMap || Graph == null || Boot == null) return;
            if (roomId < 0 || roomId >= Graph.Rooms.Count) return;
            if (!_enteredRooms.Contains(roomId)) return;
            if (!Boot.TryTeleportToRoom(roomId)) return;
            _bigMap = false;
            _dirty = true;
        }

        private void UpdateDot()
        {
            if (Graph == null || Player == null) return;

            if (Visible && !_bigMap && _miniDot != null)
            {
                PositionDot(_miniDot.rectTransform, MiniW - 4f, MiniH - 18f);
            }
            else if (Visible && _bigMap && _bigDot != null)
            {
                PositionDot(_bigDot.rectTransform, BigW - 8f, BigH - BigTop - BigFooter);
            }
        }

        private void PositionDot(RectTransform dot, float innerW, float innerH)
        {
            Rect bounds = PaddedBounds(Graph.WorldBounds(), 2f);
            float scale = Mathf.Min(innerW / Mathf.Max(bounds.width, 1f), innerH / Mathf.Max(bounds.height, 1f));

            Vector2 p = Player.transform.position;
            float x = (p.x - bounds.xMin) * scale;
            float y = (bounds.yMax - p.y) * scale;

            dot.anchorMin = dot.anchorMax = new Vector2(0f, 1f);
            dot.pivot = new Vector2(0.5f, 0.5f);
            dot.anchoredPosition = new Vector2(x, -y);
        }

        /// <summary>把“容器左上角为原点、y 向下”的矩形套到 RectTransform 上。</summary>
        private static void ApplyRect(RectTransform rt, Rect r)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(r.x, -r.y);
            rt.sizeDelta = new Vector2(r.width, r.height);
        }

        private static string SymbolOf(RoomType type)
        {
            switch (type)
            {
                case RoomType.Spawn: return "S";
                case RoomType.Exit: return "E";
                case RoomType.Merchant: return "M";
                case RoomType.Chest: return "C";
                case RoomType.Boss: return "B";
                case RoomType.Forge: return "F";
                default: return string.Empty;
            }
        }

        private static Rect ToCanvasRect(Rect world, Rect bounds, float scale)
        {
            float x = (world.xMin - bounds.xMin) * scale;
            float y = (bounds.yMax - world.yMax) * scale;
            return new Rect(x, y, Mathf.Max(2f, world.width * scale), Mathf.Max(2f, world.height * scale));
        }

        private static Rect PaddedBounds(Rect r, float padding)
        {
            return new Rect(r.xMin - padding, r.yMin - padding, r.width + padding * 2f, r.height + padding * 2f);
        }

        private static float DistanceToRect(Vector2 p, Rect r)
        {
            float dx = 0f;
            if (p.x < r.xMin) dx = r.xMin - p.x;
            else if (p.x > r.xMax) dx = p.x - r.xMax;

            float dy = 0f;
            if (p.y < r.yMin) dy = r.yMin - p.y;
            else if (p.y > r.yMax) dy = p.y - r.yMax;

            return Mathf.Sqrt(dx * dx + dy * dy);
        }

        // ---------------- 自动化验证接口 ----------------

        public bool IsRoomRevealed(int roomId) => _revealedRooms.Contains(roomId);
        public bool IsCorridorRevealed(int corridorIndex) => _revealedCorridors.Contains(corridorIndex);
        public bool IsRoomEntered(int roomId) => _enteredRooms.Contains(roomId);
        /// <summary>测试用：该房间当前是否可在大地图点击传送（已在大地图中、已进入过、已通关）。</summary>
        public bool IsRoomTeleportable(int roomId) => _bigMap && _enteredRooms.Contains(roomId)
            && Boot != null && Boot.IsRoomClearedForTeleport(roomId);
        public void TestClickBigMapRoom(int roomId) => OnBigMapRoomClicked(roomId);
        public bool BigMapShowsRoom(int roomId) => _bigContent != null && _bigContent.Find("R" + roomId) != null;
        public bool MiniMapShowsRoom(int roomId) => _miniContent != null && _miniContent.Find("R" + roomId) != null;
        public bool BigMapShowsCorridor(int corridorIndex) => _bigContent != null && _bigContent.Find("C" + corridorIndex) != null;
        public bool MiniMapShowsCorridor(int corridorIndex) => _miniContent != null && _miniContent.Find("C" + corridorIndex) != null;
        public bool BigMapCorridorHasButton(int corridorIndex)
        {
            if (_bigContent == null) return false;
            var t = _bigContent.Find("C" + corridorIndex);
            return t != null && t.GetComponent<Button>() != null;
        }
    }
}
