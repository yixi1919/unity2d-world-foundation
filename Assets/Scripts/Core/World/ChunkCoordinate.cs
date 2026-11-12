using System;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// Chunk 坐标 — 标识世界中某个 Chunk 的索引位置。
    ///
    /// Chunk 是世界中 Block 的容器单元。
    /// ChunkCoordinate (0, 0) 对应 Block 范围 [0, ChunkSizeX) × [0, ChunkSizeY)。
    /// </summary>
    [System.Serializable]
    public struct ChunkCoordinate : IEquatable<ChunkCoordinate>
    {
        public int x;
        public int y;

        // ──────────────────────────
        //  构造
        // ──────────────────────────

        public ChunkCoordinate(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        // ──────────────────────────
        //  静态属性
        // ──────────────────────────

        public static ChunkCoordinate zero => new ChunkCoordinate(0, 0);
        public static ChunkCoordinate one  => new ChunkCoordinate(1, 1);

        // ──────────────────────────
        //  Chunk → 世界相关
        // ──────────────────────────

        /// <summary>此 Chunk 左下角 Block 坐标。</summary>
        public readonly BlockCoordinate OriginBlock
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new BlockCoordinate(x * ws.ChunkSizeX, y * ws.ChunkSizeY);
            }
        }

        /// <summary>此 Chunk 的中心点（浮点世界坐标）。</summary>
        public readonly Vector2 CenterWorld
        {
            get
            {
                var ws = WorldSettings.Instance;
                float cx = (x + 0.5f) * ws.ChunkSizeX * ws.TileSize;
                float cy = (y + 0.5f) * ws.ChunkSizeY * ws.TileSize;
                return new Vector2(cx, cy);
            }
        }

        /// <summary>此 Chunk 在世界空间中的包围盒左下角。</summary>
        public readonly Vector2 WorldMin
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new Vector2(
                    x * ws.ChunkSizeX * ws.TileSize,
                    y * ws.ChunkSizeY * ws.TileSize);
            }
        }

        /// <summary>此 Chunk 在世界空间中的包围盒右上角。</summary>
        public readonly Vector2 WorldMax
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new Vector2(
                    (x + 1) * ws.ChunkSizeX * ws.TileSize,
                    (y + 1) * ws.ChunkSizeY * ws.TileSize);
            }
        }

        // ──────────────────────────
        //  相邻
        // ──────────────────────────

        /// <summary>获取相邻 Chunk 坐标。</summary>
        public readonly ChunkCoordinate GetNeighbor(Direction dir)
        {
            Vector2Int offset = DirectionUtility.GetOffset(dir);
            return new ChunkCoordinate(x + offset.x, y + offset.y);
        }

        /// <summary>获取相邻 Chunk 坐标（整数偏移）。</summary>
        public readonly ChunkCoordinate GetNeighbor(int dx, int dy)
        {
            return new ChunkCoordinate(x + dx, y + dy);
        }

        // ──────────────────────────
        //  距离
        // ──────────────────────────

        /// <summary>切比雪夫距离（Chebyshev）。</summary>
        public readonly int ChebyshevDistance(ChunkCoordinate other)
        {
            int dx = Math.Abs(x - other.x);
            int dy = Math.Abs(y - other.y);
            return dx > dy ? dx : dy;
        }

        /// <summary>曼哈顿距离（Manhattan）。</summary>
        public readonly int ManhattanDistance(ChunkCoordinate other)
        {
            return Math.Abs(x - other.x) + Math.Abs(y - other.y);
        }

        /// <summary>到原点的切比雪夫距离。</summary>
        public readonly int ChebyshevMagnitude
        {
            get
            {
                int ax = Math.Abs(x);
                int ay = Math.Abs(y);
                return ax > ay ? ax : ay;
            }
        }

        // ──────────────────────────
        //  序列化
        // ──────────────────────────

        /// <summary>紧凑字符串 key，适合做 Dictionary key 拼接。</summary>
        public readonly string ToKey() => $"{x}_{y}";

        public override readonly string ToString() => $"Chunk({x}, {y})";

        // ──────────────────────────
        //  相等
        // ──────────────────────────

        public readonly bool Equals(ChunkCoordinate other) => x == other.x && y == other.y;
        public override readonly bool Equals(object obj) => obj is ChunkCoordinate c && Equals(c);
        public override readonly int GetHashCode() => unchecked(x * 73856093 ^ y * 19349663);

        public static bool operator ==(ChunkCoordinate a, ChunkCoordinate b) => a.Equals(b);
        public static bool operator !=(ChunkCoordinate a, ChunkCoordinate b) => !a.Equals(b);

        // ──────────────────────────
        //  运算
        // ──────────────────────────

        public static ChunkCoordinate operator +(ChunkCoordinate a, ChunkCoordinate b)
            => new ChunkCoordinate(a.x + b.x, a.y + b.y);
        public static ChunkCoordinate operator -(ChunkCoordinate a, ChunkCoordinate b)
            => new ChunkCoordinate(a.x - b.x, a.y - b.y);
        public static ChunkCoordinate operator *(ChunkCoordinate a, int scalar)
            => new ChunkCoordinate(a.x * scalar, a.y * scalar);
        public static ChunkCoordinate operator *(int scalar, ChunkCoordinate a)
            => new ChunkCoordinate(a.x * scalar, a.y * scalar);

        // ──────────────────────────
        //  Unity 互操作
        // ──────────────────────────

        public static implicit operator Vector2Int(ChunkCoordinate c) => new Vector2Int(c.x, c.y);
        public static explicit operator ChunkCoordinate(Vector2Int v) => new ChunkCoordinate(v.x, v.y);
    }
}
