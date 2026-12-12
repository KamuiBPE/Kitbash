// LevelBuilder.cs
// 作用：把 RoomGraph 变成场景——房间地板、带门洞的墙体、通道、出口传送门、Boss 占位。
// 技巧：墙体按“整段 / 留门两段”两种方式生成，门宽直接取通道宽度，保证通道和房间开口严丝合缝。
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

        /// <summary>
        /// 初始房（策划案 3.7）：10×7 的大厅，只有一个入口，入口旁的三个武器架。
        /// 固定放在远处坐标，避免和第一层出生点重叠；进入地牢时整体隐藏。
        /// </summary>
        public static BuiltLobby BuildLobby(Transform parent)
        {
            var root = new GameObject("Lobby").transform;
            root.SetParent(parent, false);

            Vector2 c = new Vector2(-100f, 0f);
            float w = 10f;
            float h = 7f;

            // 大厅地板
            CreateFloor(root, "LobbyFloor", c, new Vector2(w, h));

            // 四面墙：右侧留 3 格宽的入口门洞
            BuildWallLine(root, "LobbyWallTop",
                new Vector2(c.x - w * 0.5f - 0.5f, c.y + h * 0.5f + 0.5f),
                new Vector2(c.x + w * 0.5f + 0.5f, c.y + h * 0.5f + 0.5f), true, c.x, 0);
            BuildWallLine(root, "LobbyWallBottom",
                new Vector2(c.x - w * 0.5f - 0.5f, c.y - h * 0.5f - 0.5f),
                new Vector2(c.x + w * 0.5f + 0.5f, c.y - h * 0.5f - 0.5f), true, c.x, 0);
            BuildWallLine(root, "LobbyWallLeft",
                new Vector2(c.x - w * 0.5f - 0.5f, c.y - h * 0.5f - 0.5f),
                new Vector2(c.x - w * 0.5f - 0.5f, c.y + h * 0.5f + 0.5f), false, c.y, 0);
            BuildWallLine(root, "LobbyWallRight",
                new Vector2(c.x + w * 0.5f + 0.5f, c.y - h * 0.5f - 0.5f),
                new Vector2(c.x + w * 0.5f + 0.5f, c.y + h * 0.5f + 0.5f), false, c.y, 3);

            // 大厅四角墙角块
            float lobbyCx = w * 0.5f + 0.5f;
            float lobbyCy = h * 0.5f + 0.5f;
            CreateCorner(root, "LobbyCorner_NE", new Vector2(c.x + lobbyCx, c.y + lobbyCy));
            CreateCorner(root, "LobbyCorner_NW", new Vector2(c.x - lobbyCx, c.y + lobbyCy));
            CreateCorner(root, "LobbyCorner_SE", new Vector2(c.x + lobbyCx, c.y - lobbyCy));
            CreateCorner(root, "LobbyCorner_SW", new Vector2(c.x - lobbyCx, c.y - lobbyCy));

            // 入口小前厅（左侧与大厅门洞相通）
            Vector2 vestibule = new Vector2(c.x + w * 0.5f + 2f, c.y);
            CreateFloor(root, "LobbyVestibule", vestibule, new Vector2(4f, 3f), 2);
            BuildWallLine(root, "VestibuleTop",
                new Vector2(vestibule.x - 2f, vestibule.y + 1.5f + 0.5f),
                new Vector2(vestibule.x + 2f + 0.5f, vestibule.y + 1.5f + 0.5f), true, vestibule.x, 0);
            BuildWallLine(root, "VestibuleBottom",
                new Vector2(vestibule.x - 2f, vestibule.y - 1.5f - 0.5f),
                new Vector2(vestibule.x + 2f + 0.5f, vestibule.y - 1.5f - 0.5f), true, vestibule.x, 0);
            BuildWallLine(root, "VestibuleRight",
                new Vector2(vestibule.x + 2f + 0.5f, vestibule.y - 1.5f - 0.5f),
                new Vector2(vestibule.x + 2f + 0.5f, vestibule.y + 1.5f + 0.5f), false, vestibule.y, 0);

            // 进入地牢的入口传送门
            var portal = new GameObject("LobbyPortal");
            portal.transform.SetParent(root, false);
            portal.transform.position = new Vector2(vestibule.x + 1.2f, vestibule.y);
            var portalSr = portal.AddComponent<SpriteRenderer>();
            portalSr.sprite = PixelArt.PortalSprite();
            portalSr.sortingOrder = 2;

            // 入口旁三个武器架（M3 接武器选择，M2 只做展示）
            var rackPositions = new Vector3[3];
            for (int i = 0; i < 3; i++)
            {
                var display = new GameObject("WeaponDisplay_" + i);
                display.transform.SetParent(root, false);
                display.transform.position = new Vector2(c.x + 3f, c.y + 2f - i * 2f);
                rackPositions[i] = display.transform.position;

                var displaySr = display.AddComponent<SpriteRenderer>();
                displaySr.sprite = PixelArt.WeaponIcon(i);
                displaySr.sortingOrder = 5;
            }

            return new BuiltLobby
            {
                Root = root,
                Portal = portal.transform,
                Spawn = new Vector3(c.x - w * 0.5f + 1.6f, c.y, 0f),
                RackPositions = rackPositions
            };
        }

        private static void CreateFloor(Transform root, string name, Vector2 center, Vector2 size, int variant = 0)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = center;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.FloorTile(variant);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            sr.sortingOrder = -100;
        }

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

            // 出口传送门：M2 只做“靠近按 F 进入下一层”，M6 再换成正式门/动画
            var portal = new GameObject("Portal");
            portal.transform.SetParent(root, false);
            portal.transform.position = graph.Get(graph.ExitId).Center;
            var portalSr = portal.AddComponent<SpriteRenderer>();
            portalSr.sprite = PixelArt.PortalSprite();
            portalSr.sortingOrder = 2;

            // 第三层 Boss 占位（正式 Boss 在 M6）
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

            return new BuiltLevel { Root = root, Portal = portal.transform };
        }

        /// <summary>房间：地板 + 四边墙（相邻方向留出门洞）。</summary>
        private static void BuildRoom(RoomGraph graph, RoomNode room, Transform root)
        {
            var floor = new GameObject("Floor_" + room.Id);
            floor.transform.SetParent(root, false);
            floor.transform.position = room.Center;
            var fsr = floor.AddComponent<SpriteRenderer>();
            fsr.sprite = PixelArt.FloorTile(room.Id);
            fsr.drawMode = SpriteDrawMode.Tiled;
            fsr.tileMode = SpriteTileMode.Continuous;
            fsr.size = new Vector2(room.Width, room.Height);
            fsr.sortingOrder = -100;

            float halfW = room.Width * 0.5f;
            float halfH = room.Height * 0.5f;
            Vector2 c = room.Center;

            // 四面墙的中线端点（含四角，多画半格避免缝隙）
            BuildWall(graph, room, Vector2Int.up,
                new Vector2(c.x - halfW - 0.5f, c.y + halfH + 0.5f),
                new Vector2(c.x + halfW + 0.5f, c.y + halfH + 0.5f),
                true, c.x, root);

            BuildWall(graph, room, Vector2Int.down,
                new Vector2(c.x - halfW - 0.5f, c.y - halfH - 0.5f),
                new Vector2(c.x + halfW + 0.5f, c.y - halfH - 0.5f),
                true, c.x, root);

            BuildWall(graph, room, Vector2Int.left,
                new Vector2(c.x - halfW - 0.5f, c.y - halfH - 0.5f),
                new Vector2(c.x - halfW - 0.5f, c.y + halfH + 0.5f),
                false, c.y, root);

            BuildWall(graph, room, Vector2Int.right,
                new Vector2(c.x + halfW + 0.5f, c.y - halfH - 0.5f),
                new Vector2(c.x + halfW + 0.5f, c.y + halfH + 0.5f),
                false, c.y, root);

            // 四角墙角块：给两面墙的交界一个明确收口（墙体本身已覆盖碰撞，这里只加视觉）
            float cornerX = halfW + 0.5f;
            float cornerY = halfH + 0.5f;
            CreateCorner(root, "Corner_" + room.Id + "_NE", new Vector2(c.x + cornerX, c.y + cornerY));
            CreateCorner(root, "Corner_" + room.Id + "_NW", new Vector2(c.x - cornerX, c.y + cornerY));
            CreateCorner(root, "Corner_" + room.Id + "_SE", new Vector2(c.x + cornerX, c.y - cornerY));
            CreateCorner(root, "Corner_" + room.Id + "_SW", new Vector2(c.x - cornerX, c.y - cornerY));
        }

        /// <summary>房间四角的墙角块（1×1），画在墙体之上做交界收口；碰撞由墙块本身负责。</summary>
        private static void CreateCorner(Transform root, string name, Vector2 center)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = center;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.CornerTile();
            sr.sortingOrder = -49;
        }

        /// <summary>查某个方向上的门宽；没有邻居则返回 0（整面墙）。</summary>
        private static int DoorWidth(RoomGraph graph, RoomNode room, Vector2Int dir)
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

        private static void BuildWall(RoomGraph graph, RoomNode room, Vector2Int dir,
            Vector2 a, Vector2 b, bool horizontal, float doorCenter, Transform root)
        {
            int doorWidth = DoorWidth(graph, room, dir);
            string name = "Wall_" + room.Id + "_" + dir.x + "_" + dir.y;
            BuildWallLine(root, name, a, b, horizontal, doorCenter, doorWidth);
        }

        /// <summary>沿一条线画墙；doorWidth>0 时在 doorCenter 处留出门洞。</summary>
        private static void BuildWallLine(Transform root, string name, Vector2 a, Vector2 b,
            bool horizontal, float doorCenter, int doorWidth)
        {
            const float thickness = 1f;
            float lo = horizontal ? Mathf.Min(a.x, b.x) : Mathf.Min(a.y, b.y);
            float hi = horizontal ? Mathf.Max(a.x, b.x) : Mathf.Max(a.y, b.y);
            float fixedAxis = horizontal ? a.y : a.x;

            if (doorWidth <= 0)
            {
                Vector2 center = horizontal
                    ? new Vector2((lo + hi) * 0.5f, fixedAxis)
                    : new Vector2(fixedAxis, (lo + hi) * 0.5f);
                Vector2 size = horizontal ? new Vector2(hi - lo, thickness) : new Vector2(thickness, hi - lo);
                CreateWallBlock(root, name, center, size);
                return;
            }

            float gap0 = doorCenter - doorWidth * 0.5f;
            float gap1 = doorCenter + doorWidth * 0.5f;

            if (gap0 - lo > 0.2f)
            {
                float len = gap0 - lo;
                Vector2 center = horizontal
                    ? new Vector2((lo + gap0) * 0.5f, fixedAxis)
                    : new Vector2(fixedAxis, (lo + gap0) * 0.5f);
                Vector2 size = horizontal ? new Vector2(len, thickness) : new Vector2(thickness, len);
                CreateWallBlock(root, name + "_a", center, size);
            }
            if (hi - gap1 > 0.2f)
            {
                float len = hi - gap1;
                Vector2 center = horizontal
                    ? new Vector2((gap1 + hi) * 0.5f, fixedAxis)
                    : new Vector2(fixedAxis, (gap1 + hi) * 0.5f);
                Vector2 size = horizontal ? new Vector2(len, thickness) : new Vector2(thickness, len);
                CreateWallBlock(root, name + "_b", center, size);
            }
        }

        private static void CreateWallBlock(Transform root, string name, Vector2 center, Vector2 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.transform.position = center;

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.WallTile(PixelArt.VariantIndex(name));
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = size;
            sr.sortingOrder = -50;

            var col = go.AddComponent<BoxCollider2D>();
            col.size = size;
        }

        /// <summary>通道：地板 + 两侧墙；两端不封口，直接通进房间门洞。</summary>
        private static void BuildCorridor(CorridorInfo corridor, Transform root)
        {
            Rect rect = corridor.WorldRect;

            var floor = new GameObject("Corridor_" + corridor.A + "_" + corridor.B);
            floor.transform.SetParent(root, false);
            floor.transform.position = rect.center;
            var sr = floor.AddComponent<SpriteRenderer>();
            sr.sprite = PixelArt.FloorTile(corridor.A * 2 + corridor.B);
            sr.drawMode = SpriteDrawMode.Tiled;
            sr.tileMode = SpriteTileMode.Continuous;
            sr.size = rect.size;
            sr.sortingOrder = -100;

            string tag = corridor.A + "_" + corridor.B;
            if (corridor.Horizontal)
            {
                CreateWallBlock(root, "CorridorWall_" + tag + "_top",
                    new Vector2(rect.center.x, rect.yMax + 0.5f), new Vector2(rect.width, 1f));
                CreateWallBlock(root, "CorridorWall_" + tag + "_bottom",
                    new Vector2(rect.center.x, rect.yMin - 0.5f), new Vector2(rect.width, 1f));
            }
            else
            {
                CreateWallBlock(root, "CorridorWall_" + tag + "_left",
                    new Vector2(rect.xMin - 0.5f, rect.center.y), new Vector2(1f, rect.height));
                CreateWallBlock(root, "CorridorWall_" + tag + "_right",
                    new Vector2(rect.xMax + 0.5f, rect.center.y), new Vector2(1f, rect.height));
            }
        }
    }
}

