// MinimapUI.cs
// 作用：M2 的小地图与大地图——按 3.3 规则做“靠近 4 格才揭示”、进入房间后标类型、Boss 房提前亮符号。
// 技巧：直接复用 RoomGraph 的世界矩形做距离判定；IMGUI 画矩形方便快速验证，M7 会换成正式 UI 皮肤。
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Map;

namespace Kitbash.UI
{
    /// <summary>小地图 + 大地图（M 键切换，Esc 关闭）。当前为调试皮肤。</summary>
    public class MinimapUI : MonoBehaviour
    {
        public RoomGraph Graph;
        public PlayerController Player;
        public float RevealRadius = 4f;
        /// <summary>初始房不显示小地图；进入地牢后由 GameBootstrap 打开。</summary>
        public bool Visible = true;

        private readonly HashSet<int> _revealedRooms = new HashSet<int>();
        private readonly HashSet<int> _enteredRooms = new HashSet<int>();
        private readonly HashSet<int> _revealedCorridors = new HashSet<int>();
        private bool _bigMap;

        public bool BigMapOpen => _bigMap;

        public void SetGraph(RoomGraph graph)
        {
            Graph = graph;
            _revealedRooms.Clear();
            _enteredRooms.Clear();
            _revealedCorridors.Clear();
        }

        /// <summary>供自动化测试直接开关大地图。</summary>
        public void SetBigMap(bool open)
        {
            _bigMap = open;
        }

        private void Update()
        {
            if (!Visible || Graph == null || Player == null) return;

            Vector2 p = Player.transform.position;

            // 房间：靠近 4 格揭示；踏入后记录“已进入”
            for (int i = 0; i < Graph.Rooms.Count; i++)
            {
                var room = Graph.Rooms[i];
                if (!_revealedRooms.Contains(i) && DistanceToRect(p, room.WorldRect) <= RevealRadius)
                {
                    _revealedRooms.Add(i);
                }
                if (room.WorldRect.Contains(p))
                {
                    _enteredRooms.Add(i);
                    _revealedRooms.Add(i);
                }
            }

            // 通道：靠近 4 格揭示
            for (int i = 0; i < Graph.Corridors.Count; i++)
            {
                if (!_revealedCorridors.Contains(i) &&
                    DistanceToRect(p, Graph.Corridors[i].WorldRect) <= RevealRadius)
                {
                    _revealedCorridors.Add(i);
                }
            }

            if (Input.GetKeyDown(KeyCode.M)) _bigMap = !_bigMap;
            if (_bigMap && Input.GetKeyDown(KeyCode.Escape)) _bigMap = false;
        }

        private void OnGUI()
        {
            if (!Visible || Graph == null) return;
            if (_bigMap) DrawBigMap();
            else DrawMinimap();
        }

        // ---------------- 小地图 ----------------

        private void DrawMinimap()
        {
            Rect panel = new Rect(Screen.width - 236f, 8f, 228f, 170f);
            Fill(panel, new Color(0.05f, 0.05f, 0.08f, 0.85f));

            Rect bounds = PaddedBounds(Graph.WorldBounds(), 2f);
            float pad = 8f;
            float scale = Mathf.Min((panel.width - pad * 2f) / Mathf.Max(bounds.width, 1f),
                                    (panel.height - pad * 2f) / Mathf.Max(bounds.height, 1f));

            DrawCorridors(panel, bounds, scale, pad, false);
            DrawRooms(panel, bounds, scale, pad, false);
            DrawPlayer(panel, bounds, scale, pad);

            GUI.color = Color.white;
            GUI.Label(new Rect(panel.x + 6f, panel.y + panel.height - 16f, 200f, 16f),
                "LAYER " + Graph.Layer + "   M = MAP", SmallStyle());
        }

        // ---------------- 大地图 ----------------

        private void DrawBigMap()
        {
            Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0f, 0f, 0f, 0.75f));

            Rect panel = new Rect((Screen.width - 720f) * 0.5f, (Screen.height - 520f) * 0.5f, 720f, 520f);
            Fill(panel, new Color(0.07f, 0.08f, 0.1f, 0.96f));

            GUI.color = Color.white;
            GUI.Label(new Rect(panel.x + 12f, panel.y + 8f, 400f, 20f), "LAYER MAP  (M / ESC to close)", SmallStyle());

            Rect bounds = PaddedBounds(Graph.WorldBounds(), 2f);
            float pad = 24f;
            float scale = Mathf.Min((panel.width - pad * 2f) / Mathf.Max(bounds.width, 1f),
                                    (panel.height - pad * 2f - 24f) / Mathf.Max(bounds.height, 1f));

            DrawCorridors(panel, bounds, scale, pad, true);
            DrawRooms(panel, bounds, scale, pad, true);
            DrawPlayer(panel, bounds, scale, pad);

            GUI.color = Color.white;
        }

        // ---------------- 绘制细节 ----------------

        private void DrawCorridors(Rect panel, Rect bounds, float scale, float pad, bool showAll)
        {
            for (int i = 0; i < Graph.Corridors.Count; i++)
            {
                if (!showAll && !_revealedCorridors.Contains(i)) continue;
                Rect r = ToScreen(Graph.Corridors[i].WorldRect, panel, bounds, scale, pad);
                Fill(r, new Color(0.22f, 0.24f, 0.3f, 0.95f));
            }
        }

        private void DrawRooms(Rect panel, Rect bounds, float scale, float pad, bool showAll)
        {
            for (int i = 0; i < Graph.Rooms.Count; i++)
            {
                var room = Graph.Rooms[i];
                bool revealed = showAll || _revealedRooms.Contains(i);
                if (!revealed) continue;

                bool entered = _enteredRooms.Contains(i);
                // Boss 房按 3.3：靠近就亮符号，不需要进入
                bool showSymbol = entered || room.Type == RoomType.Boss;

                Rect r = ToScreen(room.WorldRect, panel, bounds, scale, pad);
                Color color = showSymbol
                    ? RoomGraph.ColorOf(room.Type)
                    : new Color(0.28f, 0.3f, 0.36f, 0.95f);
                Fill(r, color);

                if (showSymbol && r.width > 10f)
                {
                    GUI.color = new Color(0.05f, 0.05f, 0.05f, 1f);
                    GUI.Label(r, SymbolOf(room.Type), CenterStyle());
                }
            }
        }

        private void DrawPlayer(Rect panel, Rect bounds, float scale, float pad)
        {
            if (Player == null) return;
            Vector2 screen = ToScreenPoint(Player.transform.position, panel, bounds, scale, pad);
            Fill(new Rect(screen.x - 2f, screen.y - 2f, 4f, 4f), new Color(1f, 0.9f, 0.3f, 1f));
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
                default: return "";
            }
        }

        private static Rect ToScreen(Rect world, Rect panel, Rect bounds, float scale, float pad)
        {
            float x = panel.x + pad + (world.xMin - bounds.xMin) * scale;
            float y = panel.y + pad + (bounds.yMax - world.yMax) * scale;
            return new Rect(x, y, Mathf.Max(2f, world.width * scale), Mathf.Max(2f, world.height * scale));
        }

        private static Vector2 ToScreenPoint(Vector2 world, Rect panel, Rect bounds, float scale, float pad)
        {
            return new Vector2(
                panel.x + pad + (world.x - bounds.xMin) * scale,
                panel.y + pad + (bounds.yMax - world.y) * scale);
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

        private static void Fill(Rect rect, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static GUIStyle _small;
        private static GUIStyle SmallStyle()
        {
            if (_small == null)
            {
                _small = new GUIStyle(GUI.skin.label) { fontSize = 11 };
                _small.normal.textColor = new Color(0.85f, 0.88f, 0.95f);
            }
            return _small;
        }

        private static GUIStyle _center;
        private static GUIStyle CenterStyle()
        {
            if (_center == null)
            {
                _center = new GUIStyle(GUI.skin.label) { fontSize = 10, alignment = TextAnchor.MiddleCenter };
                _center.normal.textColor = new Color(0.05f, 0.05f, 0.05f);
            }
            return _center;
        }
    }
}
