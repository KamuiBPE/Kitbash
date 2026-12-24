// RoomGraph.cs
// 作用：定义 M2 地图的数据模型——房间节点、通道、层级与约束所需的信息。
// 技巧：纯数据类，不依赖场景对象，方便地图生成器单测与小地图直接复用同一份数据。
using System.Collections.Generic;
using UnityEngine;

namespace Kitbash.Map
{
    /// <summary>房间类型（对应策划案 3.4 的小地图符号）。</summary>
    public enum RoomType
    {
        Spawn,     // 出生点（安全房）
        Exit,      // 下层出口（安全房，道路末端）
        Monster,   // 小怪房
        Merchant,  // 商人房
        Chest,     // 宝箱房
        Boss,      // Boss 房（仅第四层）
        Forge      // 神器锻造房（全局恰好一间，只出现在第三层或第四层）
    }

    /// <summary>单个房间。尺寸单位是 32px 砖块。</summary>
    public class RoomNode
    {
        public int Id;
        public Vector2Int Cell;            // 网格坐标，用于判断相邻
        public RoomType Type = RoomType.Monster;
        public int Width = 12;             // 横向砖块数（策划案 9~16）
        public int Height = 10;            // 纵向砖块数（策划案 8~13）
        public Vector2 Center;             // 世界坐标中心（单位）
        public readonly List<int> Neighbors = new List<int>();

        /// <summary>房间在世界中的矩形范围（用于小地图接近判定）。</summary>
        public Rect WorldRect => new Rect(
            Center.x - Width * 0.5f,
            Center.y - Height * 0.5f,
            Width,
            Height);

        public int Degree => Neighbors.Count;
    }

    /// <summary>两个房间之间的通道，宽度 5~7，长度由两侧房间尺寸决定。</summary>
    public class CorridorInfo
    {
        public int A;
        public int B;
        /// <summary>通道宽度（砖块数）。取偶数，保证门洞对齐到整格（反馈 #10）。</summary>
        public int Width = 6;
        public Rect WorldRect;             // 通道地板矩形
        public bool Horizontal;

        /// <summary>两端房间编号是否包含指定房间。</summary>
        public bool Touches(int roomId) => A == roomId || B == roomId;
    }

    /// <summary>一层完整地图：房间 + 通道 + 关键房间编号。</summary>
    public class RoomGraph
    {
        public int Layer;
        public int Seed;
        public Vector2 CellPitch = new Vector2(28f, 26f);
        public readonly List<RoomNode> Rooms = new List<RoomNode>();
        public readonly List<CorridorInfo> Corridors = new List<CorridorInfo>();
        public int SpawnId;
        public int ExitId;
        public int BossId = -1;

        public RoomNode Get(int id) => Rooms[id];

        /// <summary>两房间是否直接相连。</summary>
        public bool AreConnected(int a, int b)
        {
            var node = Rooms[a];
            return node.Neighbors.Contains(b);
        }

        /// <summary>地图在世界坐标里的包围盒，小地图按它做缩放。</summary>
        public Rect WorldBounds()
        {
            if (Rooms.Count == 0) return new Rect(-1f, -1f, 2f, 2f);

            float minX = float.MaxValue, minY = float.MaxValue;
            float maxX = float.MinValue, maxY = float.MinValue;
            foreach (var room in Rooms)
            {
                var r = room.WorldRect;
                minX = Mathf.Min(minX, r.xMin);
                minY = Mathf.Min(minY, r.yMin);
                maxX = Mathf.Max(maxX, r.xMax);
                maxY = Mathf.Max(maxY, r.yMax);
            }
            return Rect.MinMaxRect(minX, minY, maxX, maxY);
        }

        /// <summary>小地图/大地图用的类型颜色。</summary>
        public static Color ColorOf(RoomType type)
        {
            switch (type)
            {
                case RoomType.Spawn: return new Color(0.45f, 0.85f, 0.55f);
                case RoomType.Exit: return new Color(0.35f, 0.75f, 0.95f);
                case RoomType.Merchant: return new Color(0.95f, 0.8f, 0.3f);
                case RoomType.Chest: return new Color(0.85f, 0.6f, 0.25f);
                case RoomType.Boss: return new Color(0.9f, 0.3f, 0.3f);
                case RoomType.Forge: return new Color(1f, 0.5f, 0.15f);
                default: return new Color(0.55f, 0.6f, 0.7f);
            }
        }
    }
}
