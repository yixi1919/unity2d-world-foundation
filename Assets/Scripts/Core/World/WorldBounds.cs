using System;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// 世界边界定义。
    ///
    /// 从 WorldSettings 派生，提供 Block 和 Chunk 级别的范围查询。
    /// </summary>
    [Serializable]
    public readonly struct WorldBounds : IEquatable<WorldBounds>
    {
        // ── Block 范围 ──
        public readonly int BlockMinX;
        public readonly int BlockMinY;
        public readonly int BlockMaxX; // Exclusive
        public readonly int BlockMaxY; // Exclusive

        // ── Chunk 范围 ──
        public readonly int ChunkMinX;
        public readonly int ChunkMinY;
        public readonly int ChunkMaxX; // Exclusive
        public readonly int ChunkMaxY; // Exclusive

        // ── World 空间 ──
        public readonly float WorldMinX;
        public readonly float WorldMinY;
        public readonly float WorldMaxX;
        public readonly float WorldMaxY;

        // ── Chunk 尺寸 ──
        public readonly int ChunkSizeX;
        public readonly int ChunkSizeY;
        public readonly float TileSize;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public WorldBounds(WorldSettings ws)
        {
            ChunkSizeX = ws.ChunkSizeX;
            ChunkSizeY = ws.ChunkSizeY;
            TileSize   = ws.TileSize;

            if (ws.CenterWorld)
            {
                // 世界原点居中：Chunk 范围 [-halfW, +halfW), Block 范围以 (0,0) 为中心
                ChunkMinX = -ws.WorldWidthInChunks  / 2;
                ChunkMinY = -ws.WorldHeightInChunks / 2;
                ChunkMaxX = ChunkMinX + ws.WorldWidthInChunks;
                ChunkMaxY = ChunkMinY + ws.WorldHeightInChunks;

                int halfBlockW = ws.WorldWidthInBlocks  / 2;
                int halfBlockH = ws.WorldHeightInBlocks / 2;
                BlockMinX = -halfBlockW;
                BlockMinY = -halfBlockH;
                BlockMaxX = BlockMinX + ws.WorldWidthInBlocks;
                BlockMaxY = BlockMinY + ws.WorldHeightInBlocks;

                WorldMinX = BlockMinX * TileSize;
                WorldMinY = BlockMinY * TileSize;
                WorldMaxX = BlockMaxX * TileSize;
                WorldMaxY = BlockMaxY * TileSize;
            }
            else
            {
                BlockMinX = 0;
                BlockMinY = 0;
                BlockMaxX = ws.WorldWidthInBlocks;
                BlockMaxY = ws.WorldHeightInBlocks;

                ChunkMinX = 0;
                ChunkMinY = 0;
                ChunkMaxX = ws.WorldWidthInChunks;
                ChunkMaxY = ws.WorldHeightInChunks;

                WorldMinX = 0f;
                WorldMinY = 0f;
                WorldMaxX = ws.WorldWidthInUnits;
                WorldMaxY = ws.WorldHeightInUnits;
            }
        }

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public int BlockWidth   => BlockMaxX - BlockMinX;
        public int BlockHeight  => BlockMaxY - BlockMinY;
        public int ChunkWidth   => ChunkMaxX - ChunkMinX;
        public int ChunkHeight  => ChunkMaxY - ChunkMinY;
        public int TotalChunks  => ChunkWidth * ChunkHeight;
        public int TotalBlocks  => BlockWidth * BlockHeight;

        // ───────────────────────────────
        //  Block 级包含检测
        // ───────────────────────────────

        public readonly bool Contains(BlockCoordinate block)
        {
            return (uint)(block.x - BlockMinX) < (uint)BlockWidth
                && (uint)(block.y - BlockMinY) < (uint)BlockHeight;
        }

        public readonly bool Contains(int blockX, int blockY)
        {
            return (uint)(blockX - BlockMinX) < (uint)BlockWidth
                && (uint)(blockY - BlockMinY) < (uint)BlockHeight;
        }

        public readonly BlockCoordinate ClampBlock(BlockCoordinate block)
        {
            return new BlockCoordinate(
                Math.Clamp(block.x, BlockMinX, BlockMaxX - 1),
                Math.Clamp(block.y, BlockMinY, BlockMaxY - 1));
        }

        // ───────────────────────────────
        //  Chunk 级包含检测
        // ───────────────────────────────

        public readonly bool ContainsChunk(ChunkCoordinate chunk)
        {
            return (uint)(chunk.x - ChunkMinX) < (uint)ChunkWidth
                && (uint)(chunk.y - ChunkMinY) < (uint)ChunkHeight;
        }

        public readonly ChunkCoordinate ClampChunk(ChunkCoordinate chunk)
        {
            return new ChunkCoordinate(
                Math.Clamp(chunk.x, ChunkMinX, ChunkMaxX - 1),
                Math.Clamp(chunk.y, ChunkMinY, ChunkMaxY - 1));
        }

        // ───────────────────────────────
        //  World 空间包含检测
        // ───────────────────────────────

        public readonly bool ContainsWorld(Vector2 worldPos)
        {
            return worldPos.x >= WorldMinX && worldPos.x < WorldMaxX
                && worldPos.y >= WorldMinY && worldPos.y < WorldMaxY;
        }

        public readonly bool ContainsWorld(WorldCoordinate worldPos)
        {
            return worldPos.x >= WorldMinX && worldPos.x < WorldMaxX
                && worldPos.y >= WorldMinY && worldPos.y < WorldMaxY;
        }

        // ───────────────────────────────
        //  遍历
        // ───────────────────────────────

        /// <summary>遍历所有 Chunk 坐标。</summary>
        public readonly System.Collections.Generic.IEnumerable<ChunkCoordinate> ChunkCoordinates
        {
            get
            {
                for (int cy = ChunkMinY; cy < ChunkMaxY; cy++)
                    for (int cx = ChunkMinX; cx < ChunkMaxX; cx++)
                        yield return new ChunkCoordinate(cx, cy);
            }
        }

        // ───────────────────────────────
        //  相等
        // ───────────────────────────────

        public readonly bool Equals(WorldBounds other)
        {
            return BlockMinX == other.BlockMinX
                && BlockMinY == other.BlockMinY
                && BlockMaxX == other.BlockMaxX
                && BlockMaxY == other.BlockMaxY;
        }

        public override readonly bool Equals(object obj) => obj is WorldBounds b && Equals(b);
        public override readonly int GetHashCode()
            => HashCode.Combine(BlockMinX, BlockMinY, BlockMaxX, BlockMaxY);

        public static bool operator ==(WorldBounds a, WorldBounds b) => a.Equals(b);
        public static bool operator !=(WorldBounds a, WorldBounds b) => !a.Equals(b);

        public override readonly string ToString()
            => $"WorldBounds[Blocks:({BlockMinX},{BlockMinY})-({BlockMaxX},{BlockMaxY}), Chunks:{ChunkWidth}x{ChunkHeight}]";
    }
}
