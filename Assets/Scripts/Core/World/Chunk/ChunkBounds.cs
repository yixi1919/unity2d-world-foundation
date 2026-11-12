using System;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// Chunk 边界定义。
    ///
    /// 封装一个 Chunk 覆盖的 Block 范围，提供包含检测和范围查询。
    /// 由 WorldSettings 决定 Chunk 尺寸，因此所有计算引用 WorldSettings.Instance。
    /// </summary>
    [Serializable]
    public readonly struct ChunkBounds : IEquatable<ChunkBounds>
    {
        public readonly ChunkCoordinate Chunk;
        public readonly int BlockMinX;
        public readonly int BlockMinY;
        public readonly int BlockMaxX; // Exclusive
        public readonly int BlockMaxY; // Exclusive

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public ChunkBounds(ChunkCoordinate chunk)
        {
            var ws = WorldSettings.Instance;
            Chunk     = chunk;
            BlockMinX = chunk.x * ws.ChunkSizeX;
            BlockMinY = chunk.y * ws.ChunkSizeY;
            BlockMaxX = BlockMinX + ws.ChunkSizeX;
            BlockMaxY = BlockMinY + ws.ChunkSizeY;
        }

        public ChunkBounds(ChunkCoordinate chunk, WorldSettings settings)
        {
            Chunk     = chunk;
            BlockMinX = chunk.x * settings.ChunkSizeX;
            BlockMinY = chunk.y * settings.ChunkSizeY;
            BlockMaxX = BlockMinX + settings.ChunkSizeX;
            BlockMaxY = BlockMinY + settings.ChunkSizeY;
        }

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public int SizeX => BlockMaxX - BlockMinX;
        public int SizeY => BlockMaxY - BlockMinY;

        /// <summary>Chunk 中包含的 Block 总数。</summary>
        public int BlockCount => SizeX * SizeY;

        // ───────────────────────────────
        //  包含检测
        // ───────────────────────────────

        /// <summary>Block 坐标是否在此 Chunk 范围内。</summary>
        public readonly bool Contains(BlockCoordinate block)
        {
            return block.x >= BlockMinX && block.x < BlockMaxX
                && block.y >= BlockMinY && block.y < BlockMaxY;
        }

        /// <summary>局部坐标 (localX, localY) 是否有效。</summary>
        public readonly bool ContainsLocal(int localX, int localY)
        {
            return (uint)localX < (uint)SizeX && (uint)localY < (uint)SizeY;
        }

        /// <summary>Block 坐标是否在此 Chunk 范围内（快速 uint 比较）。</summary>
        public readonly bool ContainsFast(BlockCoordinate block)
        {
            return (uint)(block.x - BlockMinX) < (uint)SizeX
                && (uint)(block.y - BlockMinY) < (uint)SizeY;
        }

        // ───────────────────────────────
        //  局部坐标转换
        // ───────────────────────────────

        /// <summary>Block → Chunk 局部坐标（不检查边界）。</summary>
        public readonly int BlockToLocalX(int blockX) => blockX - BlockMinX;
        public readonly int BlockToLocalY(int blockY) => blockY - BlockMinY;

        /// <summary>局部坐标 → Block 坐标。</summary>
        public readonly BlockCoordinate LocalToBlock(int localX, int localY)
            => new BlockCoordinate(BlockMinX + localX, BlockMinY + localY);

        // ───────────────────────────────
        //  遍历
        // ───────────────────────────────

        /// <summary>遍历此 Chunk 内的所有 BlockCoordinate。</summary>
        public readonly System.Collections.Generic.IEnumerable<BlockCoordinate> BlockCoordinates
        {
            get
            {
                for (int y = BlockMinY; y < BlockMaxY; y++)
                    for (int x = BlockMinX; x < BlockMaxX; x++)
                        yield return new BlockCoordinate(x, y);
            }
        }

        // ───────────────────────────────
        //  相等
        // ───────────────────────────────

        public readonly bool Equals(ChunkBounds other) => Chunk == other.Chunk;
        public override readonly bool Equals(object obj) => obj is ChunkBounds b && Equals(b);
        public override readonly int GetHashCode() => Chunk.GetHashCode();
        public static bool operator ==(ChunkBounds a, ChunkBounds b) => a.Equals(b);
        public static bool operator !=(ChunkBounds a, ChunkBounds b) => !a.Equals(b);

        public override readonly string ToString()
            => $"ChunkBounds({Chunk}) [{BlockMinX}-{BlockMaxX}, {BlockMinY}-{BlockMaxY}]";
    }
}
