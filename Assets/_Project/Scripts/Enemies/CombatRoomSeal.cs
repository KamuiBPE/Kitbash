// CombatRoomSeal.cs
// 作用：战斗房间（小怪房/Boss房）的封锁表现与碰撞——进入时封住所有与通道相接的门口并显示浅蓝边框；
//       怪物清空后由 EnemyRoom 关闭全部空气墙和边框。放在独立组件中，避免 EnemyRoom 的刷怪逻辑被表现代码淹没。
using System.Collections.Generic;
using UnityEngine;
using Kitbash.Map;

namespace Kitbash.Enemies
{
    /// <summary>一个战斗房间的空气墙 + 最外框浅蓝半透明滤镜边框。</summary>
    public class CombatRoomSeal : MonoBehaviour
    {
        /// <summary>边框厚度：8 个像素格（PPU=32 → 0.25 世界单位）。</summary>
        public const float BoundaryThicknessPixels = 8f;
        public static readonly float BoundaryThicknessWorld = BoundaryThicknessPixels / PixelArt.PPU;
        /// <summary>浅蓝半透明滤镜颜色。</summary>
        // 木色地板上用偏蓝的色相 + 约55%不透明度，混色后仍是清楚的浅蓝，不发绿。
        public static readonly Color BorderColor = new Color(0.25f, 0.62f, 1f, 0.55f);
        public const int BorderSortingOrder = 60;
        private const float WallThicknessWorld = BoundaryThicknessPixels / 32f;
        private const float OpeningMarginWorld = 0.12f;

        private readonly List<BoxCollider2D> _barriers = new List<BoxCollider2D>();
        private readonly List<SpriteRenderer> _borderStrips = new List<SpriteRenderer>();
        private GameObject _borderRoot;
        private Rect _roomRect;
        private bool _built;
        private bool _shown;

        public int OpeningCount => _barriers.Count;
        public int ActiveBarrierCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _barriers.Count; i++)
                    if (_barriers[i] != null && _barriers[i].enabled && _barriers[i].gameObject.activeInHierarchy) n++;
                return n;
            }
        }
        public bool IsShown => _shown;
        public IReadOnlyList<BoxCollider2D> Barriers => _barriers;
        public IReadOnlyList<SpriteRenderer> BorderStrips => _borderStrips;

        /// <summary>按房间图构造：所有 Touches(roomId) 的通道在房间一侧的开口各生成一块 BoxCollider2D，初始关闭。</summary>
        public void Build(RoomGraph graph, int roomId)
        {
            if (_built) return;
            _built = true;
            _roomRect = graph.Get(roomId).WorldRect;
            BuildBorder();

            int opening = 0;
            for (int i = 0; i < graph.Corridors.Count; i++)
            {
                CorridorInfo corridor = graph.Corridors[i];
                if (!corridor.Touches(roomId)) continue;
                Rect cr = corridor.WorldRect;
                Vector2 center;
                Vector2 size;
                if (corridor.Horizontal)
                {
                    // 横向通道：房间在通道左端或右端，开口是竖墙。
                    bool roomOnLeft = graph.Get(roomId).Center.x < cr.center.x;
                    float x = roomOnLeft ? _roomRect.xMax + WallThicknessWorld * 0.5f
                                         : _roomRect.xMin - WallThicknessWorld * 0.5f;
                    center = new Vector2(x, cr.center.y);
                    size = new Vector2(WallThicknessWorld, cr.height + OpeningMarginWorld * 2f);
                }
                else
                {
                    // 纵向通道：房间在通道下端或上端，开口是横墙。
                    bool roomBelow = graph.Get(roomId).Center.y < cr.center.y;
                    float y = roomBelow ? _roomRect.yMax + WallThicknessWorld * 0.5f
                                        : _roomRect.yMin - WallThicknessWorld * 0.5f;
                    center = new Vector2(cr.center.x, y);
                    size = new Vector2(cr.width + OpeningMarginWorld * 2f, WallThicknessWorld);
                }

                var barrierGo = new GameObject("CombatSeal_" + opening);
                barrierGo.transform.SetParent(transform, true);
                barrierGo.transform.position = center;
                var box = barrierGo.AddComponent<BoxCollider2D>();
                box.size = size;
                box.isTrigger = false;
                barrierGo.SetActive(false);   // 激活房间时打开
                _barriers.Add(box);
                opening++;
            }
            Hide();
        }

        private void BuildBorder()
        {
            _borderRoot = new GameObject("CombatBorder");
            _borderRoot.transform.SetParent(transform, false);
            _borderRoot.transform.localPosition = Vector3.zero;
            float w = _roomRect.width;
            float h = _roomRect.height;
            float t = BoundaryThicknessWorld;
            // 四条纯色半透明带：上下整宽，左右只铺中间高度，避免四角叠两层颜色变深。
            AddStrip("Top", new Vector2(0f, h * 0.5f - t * 0.5f), new Vector2(w, t));
            AddStrip("Bottom", new Vector2(0f, -h * 0.5f + t * 0.5f), new Vector2(w, t));
            AddStrip("Left", new Vector2(-w * 0.5f + t * 0.5f, 0f), new Vector2(t, h - 2f * t));
            AddStrip("Right", new Vector2(w * 0.5f - t * 0.5f, 0f), new Vector2(t, h - 2f * t));
        }

        private void AddStrip(string name, Vector2 localPosition, Vector2 size)
        {
            var go = new GameObject("Border_" + name);
            go.transform.SetParent(_borderRoot.transform, false);
            go.transform.localPosition = localPosition;
            // WhiteSquareSprite 是 32px/PPU32 = 1 世界单位的纯白方块，按世界单位直接缩放。
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.WhiteSquareSprite();
            sr.color = BorderColor;
            sr.sortingOrder = BorderSortingOrder;
            _borderStrips.Add(sr);
        }

        public void Show()
        {
            if (!_built) return;
            _shown = true;
            if (_borderRoot != null) _borderRoot.SetActive(true);
            for (int i = 0; i < _barriers.Count; i++)
            {
                if (_barriers[i] == null) continue;
                _barriers[i].enabled = true;
                _barriers[i].gameObject.SetActive(true);
            }
        }

        public void Hide()
        {
            _shown = false;
            if (_borderRoot != null) _borderRoot.SetActive(false);
            for (int i = 0; i < _barriers.Count; i++)
            {
                if (_barriers[i] == null) continue;
                _barriers[i].enabled = false;
                _barriers[i].gameObject.SetActive(false);
            }
        }
    }
}
