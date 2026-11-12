using System;
using System.Collections.Generic;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// Block 坐标 — 世界中某个 Tile/Block 的绝对整数位置。
    ///
    /// 这是世界中最主要的离散坐标类型：
    ///   - 全世界的每个格子都有唯一的 BlockCoordinate
    ///   - 可分解为 (ChunkCoordinate, localTileX, localTileY)
    ///   - 是确定性随机、寻路、Tile 查询的基础坐标
    /// </summary>
    [System.Serializable]
    public struct BlockCoordinate : IEquatable<BlockCoordinate>
    {
        public int x;
        public int y;

        // ──────────────────────────
        //  构造
        // ──────────────────────────

        public BlockCoordinate(int x, int y)
        {
            this.x = x;
            this.y = y;
        }

        public static BlockCoordinate zero => new BlockCoordinate(0, 0);
        public static BlockCoordinate one  => new BlockCoordinate(1, 1);

        // ──────────────────────────
        //  Chunk 分解
        // ──────────────────────────

        /// <summary>此 Block 所属的 Chunk 坐标。</summary>
        public readonly ChunkCoordinate Chunk
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new ChunkCoordinate(
                    WorldMath.FloorDiv(x, ws.ChunkSizeX),
                    WorldMath.FloorDiv(y, ws.ChunkSizeY));
            }
        }

        /// <summary>此 Block 在其 Chunk 内的局部 X 坐标（[0, ChunkSizeX)）。</summary>
        public readonly int TileX
        {
            get
            {
                var ws = WorldSettings.Instance;
                return WorldMath.Mod(x, ws.ChunkSizeX);
            }
        }

        /// <summary>此 Block 在其 Chunk 内的局部 Y 坐标（[0, ChunkSizeY)）。</summary>
        public readonly int TileY
        {
            get
            {
                var ws = WorldSettings.Instance;
                return WorldMath.Mod(y, ws.ChunkSizeY);
            }
        }

        /// <summary>分解为 (Chunk, 局部 Tile 坐标)。</summary>
        public readonly void Decompose(out ChunkCoordinate chunk, out int localX, out int localY)
        {
            chunk = Chunk;
            localX = TileX;
            localY = TileY;
        }

        /// <summary>从 Chunk 坐标和局部 Tile 坐标合成 BlockCoordinate。</summary>
        public static BlockCoordinate Compose(ChunkCoordinate chunk, int localX, int localY)
        {
            var ws = WorldSettings.Instance;
            return new BlockCoordinate(
                chunk.x * ws.ChunkSizeX + localX,
                chunk.y * ws.ChunkSizeY + localY);
        }

        // ──────────────────────────
        //  世界空间
        // ──────────────────────────

        /// <summary>Block 中心在世界空间中的位置。</summary>
        public readonly Vector2 CenterWorld
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new Vector2(
                    (x + 0.5f) * ws.TileSize,
                    (y + 0.5f) * ws.TileSize);
            }
        }

        /// <summary>Block 左下角在世界空间中的位置。</summary>
        public readonly Vector2 MinWorld
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new Vector2(x * ws.TileSize, y * ws.TileSize);
            }
        }

        /// <summary>Block 右上角在世界空间中的位置。</summary>
        public readonly Vector2 MaxWorld
        {
            get
            {
                var ws = WorldSettings.Instance;
                return new Vector2((x + 1) * ws.TileSize, (y + 1) * ws.TileSize);
            }
        }

        // ──────────────────────────
        //  相邻
        // ──────────────────────────

        /// <summary>获取指定方向的相邻 Block。</summary>
        public readonly BlockCoordinate GetNeighbor(Direction dir)
        {
            Vector2Int offset = DirectionUtility.GetOffset(dir);
            return new BlockCoordinate(x + offset.x, y + offset.y);
        }

        /// <summary>获取偏移后的 Block。</summary>
        public readonly BlockCoordinate Offset(int dx, int dy)
            => new BlockCoordinate(x + dx, y + dy);

        /// <summary>获取 4/8 邻居（过滤在世界范围内的）。</summary>
        public readonly IEnumerable<BlockCoordinate> GetNeighbors(
            bool includeDiagonals = false,
            bool filterInBounds = true)
        {
            var ws = WorldSettings.Instance;
            if (includeDiagonals)
            {
                foreach (var dir in DirectionUtility.AllDirections)
                {
                    var n = GetNeighbor(dir);
                    if (!filterInBounds || WorldMath.IsBlockInBounds(n, ws))
                        yield return n;
                }
            }
            else
            {
                foreach (var dir in DirectionUtility.CardinalDirections)
                {
                    var n = GetNeighbor(dir);
                    if (!filterInBounds || WorldMath.IsBlockInBounds(n, ws))
                        yield return n;
                }
            }
        }

        // ──────────────────────────
        //  距离
        // ──────────────────────────

        /// <summary>切比雪夫距离（允许斜向移动时为真实距离）。</summary>
        public readonly int ChebyshevDistance(BlockCoordinate other)
        {
            int dx = Math.Abs(x - other.x);
            int dy = Math.Abs(y - other.y);
            return dx > dy ? dx : dy;
        }

        /// <summary>曼哈顿距离（仅 cardinal 移动）。</summary>
        public readonly int ManhattanDistance(BlockCoordinate other)
        {
            return Math.Abs(x - other.x) + Math.Abs(y - other.y);
        }

        /// <summary>到原点的切比雪夫距离。</summary>
        public readonly int ChebyshevMagnitude => WorldMath.ChebyshevMagnitude(x, y);

        // ──────────────────────────
        //  序列化
        // ──────────────────────────

        public readonly string ToKey() => $"{x}_{y}";

        public override readonly string ToString() => $"Block({x}, {y})";

        // ──────────────────────────
        //  相等
        // ──────────────────────────

        public readonly bool Equals(BlockCoordinate other) => x == other.x && y == other.y;
        public override readonly bool Equals(object obj) => obj is BlockCoordinate c && Equals(c);
        public override readonly int GetHashCode() => unchecked(x * 73856093 ^ y * 19349663);

        public static bool operator ==(BlockCoordinate a, BlockCoordinate b) => a.Equals(b);
        public static bool operator !=(BlockCoordinate a, BlockCoordinate b) => !a.Equals(b);

        // ──────────────────────────
        //  运算
        // ──────────────────────────

        public static BlockCoordinate operator +(BlockCoordinate a, BlockCoordinate b)
            => new BlockCoordinate(a.x + b.x, a.y + b.y);
        public static BlockCoordinate operator -(BlockCoordinate a, BlockCoordinate b)
            => new BlockCoordinate(a.x - b.x, a.y - b.y);
        public static BlockCoordinate operator *(BlockCoordinate a, int scalar)
            => new BlockCoordinate(a.x * scalar, a.y * scalar);
        public static BlockCoordinate operator *(int scalar, BlockCoordinate a)
            => new BlockCoordinate(a.x * scalar, a.y * scalar);

        // ──────────────────────────
        //  Unity 互操作
        // ──────────────────────────

        public static implicit operator Vector2Int(BlockCoordinate b) => new Vector2Int(b.x, b.y);
        public static implicit operator Vector2(BlockCoordinate b) => new Vector2(b.x, b.y);
        public static explicit operator BlockCoordinate(Vector2Int v) => new BlockCoordinate(v.x, v.y);
    }
}
