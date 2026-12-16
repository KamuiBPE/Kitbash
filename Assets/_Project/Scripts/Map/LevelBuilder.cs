// LevelBuilder.cs
// 作用：把 RoomGraph 变成场景——房间地板、带门洞的墙体、通道、出口传送门、Boss 占位。
// 技巧（v1.5 重写）：地图**逐格铺砖**而不是用 SpriteDrawMode.Tiled 拉伸。
//   1 块砖 = 32px = 1 世界单位，所有地板/墙体都按整数格子摆放（格心在 x+0.5），
//   所以不会出现砖块被裁切、半块砖、两格之间对不齐的情况（反馈 #10）。
//   碰撞仍按“整段墙”用一个 BoxCollider2D，不随贴图数量增加。
using UnityEngine;

namespace Kitbash.Map
{
    /// <summary>地图可视化构建器，只负责摆对象与碰撞，不含玩法逻辑。</summary>
    public static class LevelBuilder
    {
        public struct BuiltLevel
        {
            public Transform Root;
            public Transform Portal;
        }

        public struct BuiltLobby
        {
            public Transform Root;
            public Transform Portal;
            public Vector3 Spawn;
            public Vector3[] RackPositions;
        }

        // 排序层：地板 -100 / 墙体 -50 / 墙角 -49
        private const int FloorOrder = -100;
        private const int WallOrder = -50;
        private const int CornerOrder = -49;

        /// <summary>
        /// 初始房（策划案 3.7）：10×8 的大厅，只有一个入口，入口旁的三个武器架。
        /// 固定放在远处坐标，避免和第一层出生点重叠；进入地牢时整体隐藏。
        /// 尺寸取偶数砖块，保证四边都落在整格边界上。
        /// </summary>
        public static BuiltLobby BuildLobby(Transform parent)
        {
            var root = new GameObject("Lobby").transform;
            root.SetParent(parent, false);

            // 用整数格子描述大厅：10×8，中心 (-100, 0)
            int w = 10, h = 8;
            int xMin = -100 - w / 2;
            int yMin = -h / 2;
            int xMax = xMin + w;
            int yMax = yMin + h;

            Vector2 c = new Vector2(xMin + w * 0.5f, yMin + h * 0.5f);

            // 入口小前厅的几何先算出来，因为大厅右墙的门洞要和它对齐
            const int VestibuleHeight = 4;
            const int VestibuleWidth = 5;
            int vx = xMax - 1;                                    // 与大厅右墙那一列重叠，门槛处地板连续
            int vy = yMin + (h - VestibuleHeight) / 2;
            int doorCenterY = vy + VestibuleHeight / 2;           // 门洞中心 = 侧厅竖直中心

            // 大厅地板
            SpawnTiles(root, "LobbyFloor", new RectInt(xMin, yMin, w, h), false, FloorOrder);

            // 四面墙（含四角）；右侧门洞的宽度与中心都取侧厅的，保证开口正好落在侧厅范围内。
            // v1.5 曾把中心写成 yMax-1，开口跑到 y=2..4，被侧厅顶墙堵死，侧厅和传送门完全进不去。
            BuildWallRow(root, "LobbyWallTop", xMin - 1, xMax + 1, yMax, true, 0, 0);
            BuildWallRow(root, "LobbyWallBottom", xMin - 1, xMax + 1, yMin - 1, true, 0, 0);
            BuildWallCol(root, "LobbyWallLeft", yMin - 1, yMax + 1, xMin - 1, false, 0, 0);
            BuildWallCol(root, "LobbyWallRight", yMin - 1, yMax + 1, xMax, false, VestibuleHeight, doorCenterY);

            // 大厅四角墙角块
            CreateCorner(root, "LobbyCorner_NE", new Vector2(xMax + 0.5f, yMax + 0.5f));
            CreateCorner(root, "LobbyCorner_NW", new Vector2(xMin - 0.5f, yMax + 0.5f));
            CreateCorner(root, "LobbyCorner_SE", new Vector2(xMax + 0.5f, yMin - 0.5f));
            CreateCorner(root, "LobbyCorner_SW", new Vector2(xMin - 0.5f, yMin - 0.5f));

            // 初始房也来几个火把 + 暖光
            SpawnTorches(root, xMin, yMin, xMax, yMax, 7);

            // 侧厅地板 + 上下右三面墙（左侧敞开，接大厅门洞）
            SpawnTiles(root, "LobbyVestibule",
                new RectInt(vx, vy, VestibuleWidth, VestibuleHeight), false, FloorOrder);
            BuildWallRow(root, "VestibuleTop", vx, vx + VestibuleWidth + 1, vy + VestibuleHeight, true, 0, 0);
            BuildWallRow(root, "VestibuleBottom", vx, vx + VestibuleWidth + 1, vy - 1, true, 0, 0);
            BuildWallCol(root, "VestibuleRight", vy - 1, vy + VestibuleHeight + 1, vx + VestibuleWidth, false, 0, 0);

            // 进入地牢的入口传送门
            var portal = new GameObject("LobbyPortal");
            portal.transform.SetParent(root, false);
            // 传送门放在侧厅正中，玩家从大厅门洞直着往右走就能碰到
            portal.transform.position = new Vector2(vx + VestibuleWidth * 0.5f, vy + VestibuleHeight * 0.5f);
            var portalSr = portal.AddComponent<SpriteRenderer>();
            portalSr.sprite = PixelArt.PortalSprite();
            portalSr.sortingOrder = 2;

            // 入口旁三个武器架
            // 反馈 #1：不再用程序化图标，直接拿 16×16 的真素材，按「首 / 中 / 后 / 末」从上到下一段段摞好，
            // 和局内手持武器的装配方式（WeaponView 的 offsets）保持一致。
            var rackOffsets = new[] { 45f / 32f, 30f / 32f, 15f / 32f, 0f };   // 首在最上、末在最下，间距 15/32
            var rackPositions = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                var display = new GameObject("WeaponDisplay_" + i);
                display.transform.SetParent(root, false);
                display.transform.position = new Vector2(xMin + 4.5f, yMax - 2.5f - i * 2f);
                rackPositions[i] = display.transform.position;

                var type = (Weapons.WeaponType)i;
                for (int s = 0; s < 4; s++)
                {
                    var partGo = new GameObject("Part_" + (Weapons.PartSlot)s);
                    partGo.transform.SetParent(display.transform, false);
                    partGo.transform.localPosition = new Vector3(0f, rackOffsets[s], 0f);

                    var partSr = partGo.AddComponent<SpriteRenderer>();
                    partSr.sprite = Weapons.WeaponCatalog.LoadSprite(type, (Weapons.PartSlot)s, 16);
                    partSr.sortingOrder = 5;
                }
            }

            return new BuiltLobby
            {
                Root = root,
                Portal = portal.transform,
                Spawn = new Vector3(c.x, c.y, 0f),
                RackPositions = rackPositions
            };
        }

        // ---------------- 关卡 ----------------

        public static BuiltLevel Build(RoomGraph graph, Transform parent)
        {
            var root = new GameObject("Level_" + graph.Layer).transform;
            root.SetParent(parent, false);

            foreach (var room in graph.Rooms)
            {
                BuildRoom(graph, room, root);
            }

            foreach (var corridor in graph.Corridors)
            {
                BuildCorridor(corridor, root);
            }

            // 出口传送门：靠近按 F 进入下一层。
            // 反馈 #2：第三层是最后一层且有 Boss，不生成出口（ExitId < 0），此时 Portal 为 null，
            // GameBootstrap 里对 _portal 已有空判断，所以「进入下一层」的交互自然不会出现。
            Transform portal = null;
            if (graph.ExitId >= 0)
            {
                var portalGo = new GameObject("Portal");
                portalGo.transform.SetParent(root, false);
                portalGo.transform.position = graph.Get(graph.ExitId).Center;
                var portalSr = portalGo.AddComponent<SpriteRenderer>();
                portalSr.sprite = PixelArt.PortalSprite();
                portalSr.sortingOrder = 2;
                portal = portalGo.transform;
            }

            // 第三层 Boss 占位
            if (graph.BossId >= 0)
            {
                var boss = new GameObject("BossPlaceholder");
                boss.transform.SetParent(root, false);
                boss.transform.position = graph.Get(graph.BossId).Center;
                boss.transform.localScale = Vector3.one * 2f;
                var bossSr = boss.AddComponent<SpriteRenderer>();
                bossSr.sprite = PixelArt.BossSprite();
                bossSr.sortingOrder = 8;
            }

            // portal 在第三层为 null（没有出口），这里不能再写 portal.transform，否则空引用
            return new BuiltLevel { Root = root, Portal = portal };
        }

        /// <summary>房间：地板 + 四边墙（相邻方向留出门洞）+ 四角墙角。</summary>
        private static void BuildRoom(RoomGraph graph, RoomNode room, Transform root)
        {
            int xMin = Mathf.RoundToInt(room.Center.x - room.Width * 0.5f);
            int yMin = Mathf.RoundToInt(room.Center.y - room.Height * 0.5f);
            int xMax = xMin + room.Width;
            int yMax = yMin + room.Height;

            SpawnTiles(root, "Floor_" + room.Id, new RectInt(xMin, yMin, room.Width, room.Height), false, FloorOrder);

            // 上 / 下：横向整排（两端各多 1 格，把四角包进去）
            BuildWallRow(root, "Wall_" + room.Id + "_up", xMin - 1, xMax + 1, yMax, true,
                DoorSpan(graph, room, Vector2Int.up), room.Center.x);
            BuildWallRow(root, "Wall_" + room.Id + "_down", xMin - 1, xMax + 1, yMin - 1, true,
                DoorSpan(graph, room, Vector2Int.down), room.Center.x);

            // 左 / 右：纵向整列
            BuildWallCol(root, "Wall_" + room.Id + "_left", yMin - 1, yMax + 1, xMin - 1, false,
                DoorSpan(graph, room, Vector2Int.left), room.Center.y);
            BuildWallCol(root, "Wall_" + room.Id + "_right", yMin - 1, yMax + 1, xMax, false,
                DoorSpan(graph, room, Vector2Int.right), room.Center.y);

            // 四角墙角块（压在墙砖之上，给交界一个收口）
            CreateCorner(root, "Corner_" + room.Id + "_NE", new Vector2(xMax + 0.5f, yMax + 0.5f));
            CreateCorner(root, "Corner_" + room.Id + "_NW", new Vector2(xMin - 0.5f, yMax + 0.5f));
            CreateCorner(root, "Corner_" + room.Id + "_SE", new Vector2(xMax + 0.5f, yMin - 0.5f));
            CreateCorner(root, "Corner_" + room.Id + "_SW", new Vector2(xMin - 0.5f, yMin - 0.5f));

            // 第六轮反馈 #13：围墙上放 2~4 个火把，带暖光滤镜
            SpawnTorches(root, xMin, yMin, xMax, yMax, room.Id + graph.Layer * 131);
        }

        /// <summary>
        /// 第六轮反馈 #13：在房间四面围墙上随机放 2~4 个火把（每格一个，贴在墙砖上），
        /// 每个火把挂一个 WarmLight 暖光滤镜（范围缓慢缩放，不改亮度）。
        /// </summary>
        private static void SpawnTorches(Transform root, int xMin, int yMin, int xMax, int yMax, int seed)
        {
            var rng = new System.Random(seed * 977 + 12345);
            int count = rng.Next(2, 5);   // 2~4 个

            var candidates = new System.Collections.Generic.List<Vector2Int>();
            for (int x = xMin + 1; x < xMax - 1; x += 2)
            {
                candidates.Add(new Vector2Int(x, yMax));       // 上墙
                candidates.Add(new Vector2Int(x, yMin - 1));   // 下墙
            }
            for (int y = yMin + 1; y < yMax - 1; y += 2)
            {
                candidates.Add(new Vector2Int(xMin - 1, y));   // 左墙
                candidates.Add(new Vector2Int(xMax, y));       // 右墙
            }

            for (int i = candidates.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                var tmp = candidates[i];
                candidates[i] = candidates[j];
                candidates[j] = tmp;
            }

            int placed = 0;
            for (int i = 0; i < candidates.Count && placed < count; i++)
            {
                var cell = candidates[i];
                var go = new GameObject("Torch");
                go.transform.SetParent(root, false);
                go.transform.position = new Vector3(cell.x + 0.5f, cell.y + 0.5f, 0f);

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = PixelArt.TorchSprite();
                sr.sortingOrder = 3;

                World.WarmLight.Attach(go.transform, 4.2f, 0.20f, 2.8f + placed * 0.4f);
                placed++;
            }
        }

        /// <summary>查某个方向的门宽（砖块数）；没有邻居返回 0。</summary>
        private static int DoorSpan(RoomGraph graph, RoomNode room, Vector2Int dir)
        {
            Vector2Int targetCell = room.Cell + dir;
            foreach (int nb in room.Neighbors)
            {
                if (graph.Get(nb).Cell != targetCell) continue;

                int a = Mathf.Min(room.Id, nb);
                int b = Mathf.Max(room.Id, nb);
                foreach (var corridor in graph.Corridors)
                {
                    if (corridor.A == a && corridor.B == b) return corridor.Width;
                }
            }
            return 0;
        }

        // ---------------- 墙体 ----------------

        /// <summary>横向墙排：cells 从 cellStart（含）到 cellEnd（不含），固定在第 row 格；doorWidth>0 时在 doorCenter 处留洞。</summary>
        private static void BuildWallRow(Transform root, string name, int cellStart, int cellEnd, int row,
            bool horizontal, int doorWidth, float doorCenter)
        {
            foreach (var seg in SplitByDoor(cellStart, cellEnd, doorWidth, doorCenter))
            {
                SpawnWallBlock(root, name, horizontal, seg.x, seg.y, row);
            }
        }

        private static void BuildWallCol(Transform root, string name, int cellStart, int cellEnd, int col,
            bool horizontal, int doorWidth, float doorCenter)
        {
            foreach (var seg in SplitByDoor(cellStart, cellEnd, doorWidth, doorCenter))
            {
                // 竖墙：长度沿 Y，固定列号是 col → horizontal 必须为 false
                SpawnWallBlock(root, name, false, seg.x, seg.y, col);
            }
        }

        /// <summary>把 [start,end) 按门洞切成 1~2 段，返回 (from,to) 列表。门洞对齐到整格。</summary>
        private static System.Collections.Generic.List<Vector2Int> SplitByDoor(int start, int end, int doorWidth, float doorCenter)
        {
            var result = new System.Collections.Generic.List<Vector2Int>(2);

            if (doorWidth <= 0)
            {
                result.Add(new Vector2Int(start, end));
                return result;
            }

            int half = doorWidth / 2;
            int gap0 = Mathf.RoundToInt(doorCenter) - half;
            int gap1 = gap0 + doorWidth;

            if (gap0 > start) result.Add(new Vector2Int(start, Mathf.Min(gap0, end)));
            if (gap1 < end) result.Add(new Vector2Int(Mathf.Max(gap1, start), end));
            return result;
        }

        /// <summary>
        /// 生成一段墙：逐格铺墙砖 + 一个覆盖整段的 BoxCollider2D（碰撞不随砖数变多）。
        /// horizontal=true 表示这一段的长度沿 X（行号是 row），false 表示沿 Y（列号是 col 参数）。
        /// </summary>
        private static void SpawnWallBlock(Transform root, string name, bool horizontal, int from, int to, int fixedIndex)
        {
            if (to <= from) return;

            RectInt cells = horizontal
                ? new RectInt(from, fixedIndex, to - from, 1)
                : new RectInt(fixedIndex, from, 1, to - from);

            SpawnTiles(root, name, cells, true, WallOrder);

            // 碰撞：覆盖整段（比逐格加 Collider 省很多）
            var go = new GameObject(name + "_Col");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector2(cells.xMin + cells.width * 0.5f, cells.yMin + cells.height * 0.5f);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(cells.width, cells.height);
        }

        // ---------------- 通道 ----------------

        /// <summary>通道：地板 + 两侧墙；两端不封口，直接通进房间门洞。</summary>
        private static void BuildCorridor(CorridorInfo corridor, Transform root)
        {
            Rect rect = corridor.WorldRect;
            RectInt cells = ToCellRect(rect);
            if (cells.width <= 0 || cells.height <= 0) return;

            string tag = corridor.A + "_" + corridor.B;
            SpawnTiles(root, "Corridor_" + tag, cells, false, FloorOrder);

            if (corridor.Horizontal)
            {
                BuildWallRow(root, "CorridorWall_" + tag + "_top", cells.xMin, cells.xMax, cells.yMax, true, 0, 0);
                BuildWallRow(root, "CorridorWall_" + tag + "_bottom", cells.xMin, cells.xMax, cells.yMin - 1, true, 0, 0);
            }
            else
            {
                BuildWallCol(root, "CorridorWall_" + tag + "_left", cells.yMin, cells.yMax, cells.xMin - 1, true, 0, 0);
                BuildWallCol(root, "CorridorWall_" + tag + "_right", cells.yMin, cells.yMax, cells.xMax, true, 0, 0);
            }
        }

        // ---------------- 铺砖 ----------------

        /// <summary>
        /// 在整数格范围内逐格铺砖。每格一个 SpriteRenderer，位置取格心（x+0.5, y+0.5），
        /// 砖块永远完整、彼此严丝合缝；变体按格子坐标稳定散开，避免整片重复。
        /// </summary>
        private static void SpawnTiles(Transform parent, string name, RectInt cells, bool wall, int sortingOrder)
        {
            if (cells.width <= 0 || cells.height <= 0) return;

            var root = new GameObject(name);
            root.transform.SetParent(parent, false);

            for (int y = cells.yMin; y < cells.yMax; y++)
            {
                for (int x = cells.xMin; x < cells.xMax; x++)
                {
                    var go = new GameObject("t");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = new Vector3(x + 0.5f, y + 0.5f, 0f);

                    var sr = go.AddComponent<SpriteRenderer>();
                    int variant = PixelArt.VariantIndex(x * 73856093 ^ y * 19349663);
                    sr.sprite = wall ? PixelArt.WallTile(variant) : PixelArt.FloorTile(variant);
                    sr.sortingOrder = sortingOrder;
                }
            }
        }

        /// <summary>房间四角的墙角块（1×1），画在墙体之上做交界收口；碰撞由墙段负责。</summary>
        private static void CreateCorner(Transform root, string name, Vector2 center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = center;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.CornerTile();
            sr.sortingOrder = CornerOrder;
        }

        /// <summary>世界矩形 → 整数格子矩形（四舍五入到最近的格边界，避免半块砖）。</summary>
        private static RectInt ToCellRect(Rect rect)
        {
            int x0 = Mathf.RoundToInt(rect.xMin);
            int y0 = Mathf.RoundToInt(rect.yMin);
            int x1 = Mathf.RoundToInt(rect.xMax);
            int y1 = Mathf.RoundToInt(rect.yMax);
            return new RectInt(x0, y0, Mathf.Max(0, x1 - x0), Mathf.Max(0, y1 - y0));
        }
    }
}
