// MapValidation.cs
// 作用：在编辑器里批量生成地图（300 种子 × 3 层）并断言策划案 3.5 的全部约束，作为地图系统的自动化验收。
// 技巧：不依赖场景与渲染，batchmode 下 -executeMethod 直接运行，失败返回非 0 退出码。
using UnityEditor;
using UnityEngine;
using Kitbash.Map;

namespace Kitbash.EditorTools
{
    /// <summary>地图生成约束的批量验收。</summary>
    public static class MapValidation
    {
        private const int SeedCount = 300;

        [MenuItem("Kitbash/Validate Map Generation")]
        public static void Run()
        {
            int failures = 0;
            int checkedLayers = 0;

            for (int s = 1; s <= SeedCount; s++)
            {
                bool merchantSeen = false;
                bool chestSeen = false;

                for (int layer = 1; layer <= 3; layer++)
                {
                    RoomGraph graph;
                    try
                    {
                        graph = MapGenerator.Generate(layer, s * 977 + layer * 13, merchantSeen, chestSeen);
                    }
                    catch (System.Exception e)
                    {
                        failures++;
                        Debug.LogError("[MapValidation] 生成异常 seed=" + s + " layer=" + layer + " : " + e.Message);
                        break;
                    }

                    checkedLayers++;
                    string error = Check(graph, layer);
                    if (error != null)
                    {
                        failures++;
                        Debug.LogError("[MapValidation] seed=" + s + " layer=" + layer + " : " + error);
                    }

                    // 跨层保证：三层内商人/宝箱至少各一次
                    merchantSeen |= HasType(graph, RoomType.Merchant);
                    chestSeen |= HasType(graph, RoomType.Chest);
                }

                if (!merchantSeen || !chestSeen)
                {
                    failures++;
                    Debug.LogError("[MapValidation] seed=" + s + " 三层内商人/宝箱缺失 merchant=" + merchantSeen + " chest=" + chestSeen);
                }
            }

            Debug.Log(string.Format("[MapValidation] 完成：{0} 层地图，失败 {1} 项", checkedLayers, failures));
            EditorApplication.Exit(failures == 0 ? 0 : 1);
        }

        private static string Check(RoomGraph g, int layer)
        {
            if (g == null) return "graph 为空";
            if (g.Rooms.Count < 6 || g.Rooms.Count > 8) return "房间数 " + g.Rooms.Count;

            foreach (var room in g.Rooms)
            {
                if (room.Id == g.ExitId)
                {
                    if (room.Degree != 1) return "出口度数 " + room.Degree;
                }
                else if (room.Degree < 2 || room.Degree > 4)
                {
                    return "房间 " + room.Id + " 度数 " + room.Degree;
                }

                if (room.Width < 9 || room.Width > 16) return "房间宽 " + room.Width;
                if (room.Height < 8 || room.Height > 13) return "房间高 " + room.Height;
            }

            // 出生点不能向左
            var spawn = g.Get(g.SpawnId);
            foreach (int nb in spawn.Neighbors)
            {
                if (g.Get(nb).Cell == spawn.Cell + Vector2Int.left) return "出生点向左开门";
            }

            // 一层不能有商人
            if (layer == 1 && HasType(g, RoomType.Merchant)) return "一层出现商人房";

            // Boss 约束
            if (layer == 3)
            {
                if (g.BossId < 0) return "第三层缺 Boss";
                var boss = g.Get(g.BossId);
                int dist = Mathf.Abs(boss.Cell.x - spawn.Cell.x) + Mathf.Abs(boss.Cell.y - spawn.Cell.y);
                if (dist == 1) return "Boss 与出生点十字相邻";
                // 反馈 #2：第三层没有出口房，此时不校验「Boss 是否在必经之路上」
                if (g.ExitId >= 0 && IsCritical(g, g.BossId)) return "Boss 在必经之路上";
            }
            else if (g.BossId >= 0)
            {
                return "非第三层出现 Boss";
            }

            // 通道尺寸
            foreach (var c in g.Corridors)
            {
                if (c.Width < 5 || c.Width > 7) return "通道宽度 " + c.Width;
                float len = c.Horizontal ? c.WorldRect.width : c.WorldRect.height;
                if (len < 12f || len > 18f) return "通道长度 " + len.ToString("F1");
            }

            return null;
        }

        private static bool IsCritical(RoomGraph g, int v)
        {
            var visited = new System.Collections.Generic.HashSet<int> { g.SpawnId };
            var queue = new System.Collections.Generic.Queue<int>();
            queue.Enqueue(g.SpawnId);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                if (cur == v) continue;
                foreach (int nb in g.Get(cur).Neighbors)
                {
                    if (nb == v || !visited.Add(nb)) continue;
                    queue.Enqueue(nb);
                }
            }
            return !visited.Contains(g.ExitId);
        }

        private static bool HasType(RoomGraph g, RoomType type)
        {
            for (int i = 0; i < g.Rooms.Count; i++)
            {
                if (g.Rooms[i].Type == type) return true;
            }
            return false;
        }
    }
}
