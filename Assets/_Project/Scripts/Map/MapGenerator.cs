// MapGenerator.cs
// 作用：按策划案 3.5 生成一层地牢的房间图——6~8 个房间、随机商人/宝箱、Boss 约束、出生点不出左、出口为末端。
// 技巧：先生成网格上的生成树，再补边把非出口房间度数抬到 2~4；用 BFS 判断“必经之路”（割点）；
//       失败就换随机种子重试，最终返回可复现的 RoomGraph。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Map
{
    /// <summary>带约束的房间图生成器。</summary>
    public static class MapGenerator
    {
        private static readonly Vector2Int[] Dirs =
        {
            Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right
        };

        /// <summary>生成本层地图；merchantSeen/chestSeen 用于保证三层内两种特殊房至少各出现一次。</summary>
        public static RoomGraph Generate(int layer, int seed, bool merchantSeen, bool chestSeen)
        {
            return Generate(layer, seed, merchantSeen ? 1 : 0, chestSeen ? 1 : 0, false);
        }

        public static RoomGraph Generate(int layer, int seed, int merchantCount, int chestCount, bool forgeGenerated)
        {
            // 正常约束
            for (int attempt = 0; attempt < 600; attempt++)
            {
                var rng = new System.Random(seed + attempt * 7919 + layer * 104729);
                var graph = TryBuild(layer, seed, rng, merchantCount, chestCount, forgeGenerated, false);
                if (graph != null) return graph;
            }

            // 放宽 Boss “不在必经路”的要求（只要求不在最短路），避免极端种子卡死
            for (int attempt = 0; attempt < 600; attempt++)
            {
                var rng = new System.Random(seed + attempt * 7919 + layer * 104729 + 31);
                var graph = TryBuild(layer, seed, rng, merchantCount, chestCount, forgeGenerated, true);
                if (graph != null) return graph;
            }

            Debug.LogError("[Map] 地图生成失败，使用兜底直线地图 layer=" + layer);
            return Fallback(layer, seed);
        }

        private static RoomGraph TryBuild(int layer, int seed, System.Random rng,
            int merchantCount, int chestCount, bool forgeGenerated, bool relaxBoss)
        {
            int roomCount = rng.Next(6, 9); // 6~8

            var cells = new List<Vector2Int> { Vector2Int.zero };
            var index = new Dictionary<Vector2Int, int> { { Vector2Int.zero, 0 } };
            var neighbors = new List<HashSet<int>> { new HashSet<int>() };

            // 1) 从出生点向外长出生成树
            while (cells.Count < roomCount)
            {
                bool added = false;
                for (int guard = 0; guard < 400 && !added; guard++)
                {
                    int from = rng.Next(cells.Count);
                    Vector2Int dir = Dirs[rng.Next(Dirs.Length)];

                    // 出生点不能向左开门
                    if (cells[from] == Vector2Int.zero && dir == Vector2Int.left) continue;

                    Vector2Int target = cells[from] + dir;
                    if (index.ContainsKey(target)) continue;
                    if (Mathf.Abs(target.x) > 3 || Mathf.Abs(target.y) > 2) continue;

                    int id = cells.Count;
                    cells.Add(target);
                    index[target] = id;
                    neighbors.Add(new HashSet<int>());
                    neighbors[id].Add(from);
                    neighbors[from].Add(id);
                    added = true;
                }
                if (!added) return null;
            }

            // 2) 补边形成环路，同时避免度数超过 4
            for (int i = 0; i < cells.Count; i++)
            {
                for (int j = i + 1; j < cells.Count; j++)
                {
                    if (!IsAdjacent(cells[i], cells[j])) continue;
                    if (neighbors[i].Contains(j)) continue;
                    if (neighbors[i].Count >= 4 || neighbors[j].Count >= 4) continue;
                    if (cells[i] == Vector2Int.zero && cells[j] == Vector2Int.left) continue;
                    if (cells[j] == Vector2Int.zero && cells[i] == Vector2Int.left) continue;
                    if (rng.NextDouble() > 0.55) continue;
                    neighbors[i].Add(j);
                    neighbors[j].Add(i);
                }
            }

            // 3) 选一个最远的叶子作为出口
            var leaves = new List<int>();
            for (int i = 0; i < cells.Count; i++)
            {
                if (neighbors[i].Count == 1) leaves.Add(i);
            }
            if (leaves.Count == 0) return null;

            // 反馈 #2：第三层是最后一层且有 Boss，不设出口房 —— 打完 Boss 直接进结算。
            int exitId = -1;
            if (layer != 4)
            {
                int best = -1;
                foreach (int leaf in leaves)
                {
                    int d = Manhattan(cells[leaf]);
                    if (d > best)
                    {
                        best = d;
                        exitId = leaf;
                    }
                }
                if (exitId < 0) return null;
            }

            // 4) 其它叶子补一条边，保证非出口房间度数 2~4
            foreach (int leaf in leaves)
            {
                if (leaf == exitId) continue;
                if (neighbors[leaf].Count >= 2) continue;

                bool fixedLeaf = false;
                for (int j = 0; j < cells.Count && !fixedLeaf; j++)
                {
                    if (j == leaf || j == exitId) continue;
                    if (!IsAdjacent(cells[leaf], cells[j])) continue;
                    if (neighbors[leaf].Contains(j)) continue;
                    if (neighbors[j].Count >= 4) continue;
                    neighbors[leaf].Add(j);
                    neighbors[j].Add(leaf);
                    fixedLeaf = true;
                }
                if (!fixedLeaf) return null;
            }

            // 5) 度数与出口校验
            for (int i = 0; i < cells.Count; i++)
            {
                int degree = neighbors[i].Count;
                if (i == exitId)
                {
                    if (degree != 1) return null;
                }
                else if (degree < 2 || degree > 4)
                {
                    return null;
                }
            }

            // 6) Boss：第三层、不与出生点十字相邻、不在必经之路上
            int bossId = -1;
            if (layer == 4)
            {
                var candidates = new List<int>();
                for (int i = 0; i < cells.Count; i++)
                {
                    if (i == 0 || i == exitId) continue;
                    if (Manhattan(cells[i]) == 1) continue;
                    // 没有出口房（第三层）时不存在「必经之路」，只需满足不在出生点隔壁
                    if (exitId >= 0)
                    {
                        if (!relaxBoss && IsOnCriticalPath(i, 0, exitId, neighbors)) continue;
                        if (relaxBoss && IsOnShortestPath(i, 0, exitId, neighbors)) continue;
                    }
                    candidates.Add(i);
                }
                if (candidates.Count == 0) return null;
                bossId = candidates[rng.Next(candidates.Count)];
            }

            // 7) 组装数据
            var graph = new RoomGraph { Layer = layer, Seed = seed };
            for (int i = 0; i < cells.Count; i++)
            {
                var node = new RoomNode
                {
                    Id = i,
                    Cell = cells[i],
                    // 反馈 #10：尺寸取偶数砖块。房间中心是整数，偶数宽高才能让四边都落在整格边界上，
                    // 逐格铺砖时不会出现半块砖；奇数宽高会让边缘落在 x.5 上，砖块被切一半。
                    Width = rng.Next(6, 9) * 2,    // 12 / 14 / 16
                    Height = rng.Next(5, 7) * 2    // 10 / 12
                };
                node.Center = new Vector2(cells[i].x * graph.CellPitch.x, cells[i].y * graph.CellPitch.y);
                foreach (int nb in neighbors[i]) node.Neighbors.Add(nb);
                graph.Rooms.Add(node);
            }
            graph.SpawnId = 0;
            graph.ExitId = exitId;
            graph.BossId = bossId;
            graph.Rooms[0].Type = RoomType.Spawn;
            if (exitId >= 0) graph.Rooms[exitId].Type = RoomType.Exit;
            if (bossId >= 0) graph.Rooms[bossId].Type = RoomType.Boss;

            // 8) 分配商人/宝箱/怪物房
            var free = new List<int>();
            for (int i = 0; i < cells.Count; i++)
            {
                if (i == 0 || i == exitId || i == bossId) continue;
                free.Add(i);
            }
            Shuffle(free, rng);

            // 第六轮：商人/宝箱只在2~4层，全局各至少1次、至多2次；第四层兜底补齐至少一次。
            bool wantMerchant = WantSpecial(merchantCount, layer, rng);
            bool wantChest = WantSpecial(chestCount, layer, rng);
            // 锻造房只在3/4层；第三层若未生成，第四层强制生成，全局恰好一间。
            bool wantForge = layer >= 3 && layer <= 4 && !forgeGenerated
                && (layer == 4 || rng.NextDouble() < 0.5);

            if (wantForge && free.Count > 0)
            {
                graph.Rooms[free[free.Count - 1]].Type = RoomType.Forge;
                free.RemoveAt(free.Count - 1);
            }

            if (wantMerchant && free.Count > 0)
            {
                graph.Rooms[free[free.Count - 1]].Type = RoomType.Merchant;
                free.RemoveAt(free.Count - 1);
            }
            if (wantChest && free.Count > 0)
            {
                graph.Rooms[free[free.Count - 1]].Type = RoomType.Chest;
                free.RemoveAt(free.Count - 1);
            }

            // 9) 生成通道（宽度 5~7，长度由两侧房间尺寸和网格间距决定）
            for (int i = 0; i < cells.Count; i++)
            {
                foreach (int j in neighbors[i])
                {
                    if (j <= i) continue;
                    var a = graph.Rooms[i];
                    var b = graph.Rooms[j];
                    var corridor = new CorridorInfo
                    {
                        A = i,
                        B = j,
                        // 反馈 #10：通道宽度取偶数，门洞才能对齐到整格。
                        // 策划案给的是 5~7，偶数只有 6，所以固定 6（MapValidation 的 5~7 断言仍然成立）。
                        Width = 6,
                        Horizontal = a.Cell.y == b.Cell.y
                    };
                    corridor.WorldRect = BuildCorridorRect(a, b, corridor.Width, corridor.Horizontal);
                    graph.Corridors.Add(corridor);
                }
            }

            // 10) 总约束校验
            if (!Validate(graph)) return null;

            // 2~4层内特殊房规则：全局各1~2间；锻造房全局恰好一间。
            if (layer == 4)
            {
                int mc = merchantCount + (graph.Rooms.Exists(r => r.Type == RoomType.Merchant) ? 1 : 0);
                int cc = chestCount + (graph.Rooms.Exists(r => r.Type == RoomType.Chest) ? 1 : 0);
                int fc = (forgeGenerated ? 1 : 0) + (graph.Rooms.Exists(r => r.Type == RoomType.Forge) ? 1 : 0);
                if (mc < 1 || mc > 2 || cc < 1 || cc > 2 || fc != 1) return null;
            }

            return graph;
        }

        private static bool WantSpecial(int count, int layer, System.Random rng)
        {
            if (layer < 2 || layer > 4 || count >= 2) return false;
            if (layer == 4 && count == 0) return true;
            return rng.NextDouble() < (count == 0 ? 0.42 : 0.25);
        }

        /// <summary>两间相邻房间之间的通道地板矩形（按两房间的相对位置取朝向彼此的两条边）。</summary>
        private static Rect BuildCorridorRect(RoomNode a, RoomNode b, int width, bool horizontal)
        {
            if (horizontal)
            {
                float x1, x2;
                if (a.Center.x < b.Center.x)
                {
                    x1 = a.Center.x + a.Width * 0.5f;   // a 的右边
                    x2 = b.Center.x - b.Width * 0.5f;   // b 的左边
                }
                else
                {
                    x1 = a.Center.x - a.Width * 0.5f;   // a 的左边
                    x2 = b.Center.x + b.Width * 0.5f;   // b 的右边
                }
                float minX = Mathf.Min(x1, x2);
                float maxX = Mathf.Max(x1, x2);
                return new Rect(minX, a.Center.y - width * 0.5f, maxX - minX, width);
            }
            else
            {
                float y1, y2;
                if (a.Center.y < b.Center.y)
                {
                    y1 = a.Center.y + a.Height * 0.5f;  // a 的上边
                    y2 = b.Center.y - b.Height * 0.5f;  // b 的下边
                }
                else
                {
                    y1 = a.Center.y - a.Height * 0.5f;  // a 的下边
                    y2 = b.Center.y + b.Height * 0.5f;  // b 的上边
                }
                float minY = Mathf.Min(y1, y2);
                float maxY = Mathf.Max(y1, y2);
                return new Rect(a.Center.x - width * 0.5f, minY, width, maxY - minY);
            }
        }

        /// <summary>完整约束校验，任何一条不满足都换种子重来。</summary>
        private static bool Validate(RoomGraph graph)
        {
            if (graph.Rooms.Count < 6 || graph.Rooms.Count > 8) return false;

            foreach (var room in graph.Rooms)
            {
                int degree = room.Degree;
                if (room.Id == graph.ExitId)
                {
                    if (degree != 1) return false;
                }
                else if (degree < 2 || degree > 4)
                {
                    return false;
                }
            }

            // 出生点不能向左开门
            var spawn = graph.Get(graph.SpawnId);
            foreach (int nb in spawn.Neighbors)
            {
                if (graph.Get(nb).Cell == spawn.Cell + Vector2Int.left) return false;
            }

            // 一层不能有商人房
            if (graph.Layer == 1 && graph.Rooms.Exists(r => r.Type == RoomType.Merchant || r.Type == RoomType.Chest || r.Type == RoomType.Forge)) return false;
            if ((graph.Layer == 2 || graph.Layer == 3) && graph.Rooms.Exists(r => r.Type == RoomType.Forge)) return false;

            // Boss 房约束
            if (graph.Layer == 4)
            {
                if (graph.BossId < 0) return false;
                var boss = graph.Get(graph.BossId);
                int distToSpawn = Mathf.Abs(boss.Cell.x - spawn.Cell.x) + Mathf.Abs(boss.Cell.y - spawn.Cell.y);
                if (distToSpawn == 1) return false;
                // 第四层没有出口房，不存在「必经之路」这个概念
                if (graph.ExitId >= 0 && OnCriticalPath(graph, graph.BossId)) return false;
            }
            else if (graph.BossId >= 0) return false;

            return true;
        }

        /// <summary>移除 v 后出生点是否还能到出口；不能则 v 在必经之路上。</summary>
        private static bool OnCriticalPath(RoomGraph graph, int v)
        {
            var visited = new HashSet<int>();
            var queue = new Queue<int>();
            queue.Enqueue(graph.SpawnId);
            visited.Add(graph.SpawnId);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                if (cur == v) continue;
                foreach (int nb in graph.Get(cur).Neighbors)
                {
                    if (nb == v || visited.Contains(nb)) continue;
                    visited.Add(nb);
                    queue.Enqueue(nb);
                }
            }
            return !visited.Contains(graph.ExitId);
        }

        private static bool IsOnCriticalPath(int v, int start, int target, List<HashSet<int>> neighbors)
        {
            var visited = new HashSet<int> { start };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                if (cur == v) continue;
                foreach (int nb in neighbors[cur])
                {
                    if (nb == v || !visited.Add(nb)) continue;
                    queue.Enqueue(nb);
                }
            }
            return !visited.Contains(target);
        }

        private static bool IsOnShortestPath(int v, int start, int target, List<HashSet<int>> neighbors)
        {
            var dist = new Dictionary<int, int> { { start, 0 } };
            var queue = new Queue<int>();
            queue.Enqueue(start);
            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (int nb in neighbors[cur])
                {
                    if (dist.ContainsKey(nb)) continue;
                    dist[nb] = dist[cur] + 1;
                    queue.Enqueue(nb);
                }
            }
            return dist.ContainsKey(v) && dist[v] <= dist[target];
        }

        private static bool IsAdjacent(Vector2Int a, Vector2Int b)
        {
            return Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;
        }

        private static int Manhattan(Vector2Int cell) => Mathf.Abs(cell.x) + Mathf.Abs(cell.y);

        private static void Shuffle<T>(List<T> list, System.Random rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        /// <summary>兜底地图：出生点—怪物房—出口，保证任何种子下游戏都能开局。</summary>
        private static RoomGraph Fallback(int layer, int seed)
        {
            var graph = new RoomGraph { Layer = layer, Seed = seed };
            for (int i = 0; i < 3; i++)
            {
                var node = new RoomNode
                {
                    Id = i,
                    Cell = new Vector2Int(i, 0),
                    Width = 14,
                    Height = 12,
                    Center = new Vector2(i * graph.CellPitch.x, 0f)
                };
                graph.Rooms.Add(node);
            }
            graph.Rooms[0].Type = RoomType.Spawn;
            graph.Rooms[1].Type = RoomType.Monster;
            graph.Rooms[2].Type = RoomType.Exit;
            graph.Rooms[0].Neighbors.Add(1);
            graph.Rooms[1].Neighbors.Add(0);
            graph.Rooms[1].Neighbors.Add(2);
            graph.Rooms[2].Neighbors.Add(1);
            graph.SpawnId = 0;
            graph.ExitId = 2;

            graph.Corridors.Add(new CorridorInfo
            {
                A = 0, B = 1, Width = 6, Horizontal = true,
                WorldRect = BuildCorridorRect(graph.Rooms[0], graph.Rooms[1], 6, true)
            });
            graph.Corridors.Add(new CorridorInfo
            {
                A = 1, B = 2, Width = 6, Horizontal = true,
                WorldRect = BuildCorridorRect(graph.Rooms[1], graph.Rooms[2], 6, true)
            });
            return graph;
        }
    }
}
