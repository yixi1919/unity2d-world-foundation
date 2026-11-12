using System;

namespace RandomMap.Core
{
    /// <summary>
    /// 结构包围盒 — 世界 Block 坐标空间的轴对齐矩形。
    ///
    /// BlockMaxX / BlockMaxY 为 Exclusive（与 ChunkBounds 一致），
    /// 即结构占据的 Block 范围为 [MinX, MaxX) × [MinY, MaxY)。
    ///
    /// 为什么独立于 ChunkBounds:
    ///   ChunkBounds 与 ChunkSize 强绑定，通过 WorldSettings 构造。
    ///   StructureBoundingBox 是完全独立的世界空间矩形，
    ///   不需要 WorldSettings 即可存在。
    ///
    /// 线程安全: 不可变 struct，纯数据。
    /// </summary>
    [Serializable]
    public readonly struct StructureBoundingBox : IEquatable<StructureBoundingBox>
    {
        public readonly int MinX;
        public readonly int MinY;
        public readonly int MaxX; // Exclusive
        public readonly int MaxY; // Exclusive

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public StructureBoundingBox(int minX, int minY, int maxX, int maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        /// <summary>
        /// 以 (centerX, centerY) 为中心创建包围盒。
        /// 宽度和高度会被钳制为非负。
        /// </summary>
        public static StructureBoundingBox FromCenter(int centerX, int centerY, int halfW, int halfH)
        {
            int hw = halfW > 0 ? halfW : 0;
            int hh = halfH > 0 ? halfH : 0;
            return new StructureBoundingBox(
                centerX - hw, centerY - hh,
                centerX + hw + 1, centerY + hh + 1);
        }

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public int Width  => MaxX - MinX;
        public int Height => MaxY - MinY;
        public int CenterX => (MinX + MaxX) / 2;
        public int CenterY => (MinY + MaxY) / 2;
        public bool IsValid => MaxX > MinX && MaxY > MinY;

        // ───────────────────────────────
        //  碰撞检测
        // ───────────────────────────────

        /// <summary>是否与另一包围盒重叠（含边界接触）。</summary>
        public readonly bool Overlaps(StructureBoundingBox other)
        {
            return MinX < other.MaxX && MaxX > other.MinX
                && MinY < other.MaxY && MaxY > other.MinY;
        }

        /// <summary>是否与 ChunkBounds 重叠。</summary>
        public readonly bool Overlaps(ChunkBounds chunk)
        {
            return MinX < chunk.BlockMaxX && MaxX > chunk.BlockMinX
                && MinY < chunk.BlockMaxY && MaxY > chunk.BlockMinY;
        }

        /// <summary>是否包含指定世界坐标点。</summary>
        public readonly bool Contains(int blockX, int blockY)
        {
            return (uint)(blockX - MinX) < (uint)Width
                && (uint)(blockY - MinY) < (uint)Height;
        }

        // ───────────────────────────────
        //  Chunk 交集
        // ───────────────────────────────

        /// <summary>
        /// 计算本包围盒与 Chunk 的交集（局部坐标）。
        ///
        /// 返回 true 表示有交集，out 参数为交集在 chunk 局部坐标中的范围。
        /// localMinX/MaxX 为 inclusive，localMaxX/MaxY 为 exclusive。
        ///
        /// 为什么需要这个方法:
        ///   StructurePass 需要知道"结构的哪一部分落在当前 chunk 内"，
        ///   以便只生成这一部分的 block。
        ///   每个 StructureGenerator 调用此方法确定迭代范围。
        /// </summary>
        public readonly bool GetChunkIntersection(
            ChunkBounds chunk,
            out int localMinX, out int localMinY,
            out int localMaxX, out int localMaxY)
        {
            // 计算世界空间交集
            int worldMinX = MinX > chunk.BlockMinX ? MinX : chunk.BlockMinX;
            int worldMinY = MinY > chunk.BlockMinY ? MinY : chunk.BlockMinY;
            int worldMaxX = MaxX < chunk.BlockMaxX ? MaxX : chunk.BlockMaxX;
            int worldMaxY = MaxY < chunk.BlockMaxY ? MaxY : chunk.BlockMaxY;

            if (worldMinX >= worldMaxX || worldMinY >= worldMaxY)
            {
                localMinX = localMinY = localMaxX = localMaxY = 0;
                return false;
            }

            // 世界坐标 → chunk 局部坐标
            localMinX = worldMinX - chunk.BlockMinX;
            localMinY = worldMinY - chunk.BlockMinY;
            localMaxX = worldMaxX - chunk.BlockMinX;
            localMaxY = worldMaxY - chunk.BlockMinY;
            return true;
        }

        // ───────────────────────────────
        //  相等
        // ───────────────────────────────

        public readonly bool Equals(StructureBoundingBox other)
            => MinX == other.MinX && MinY == other.MinY
            && MaxX == other.MaxX && MaxY == other.MaxY;

        public override readonly bool Equals(object obj)
            => obj is StructureBoundingBox b && Equals(b);

        public override readonly int GetHashCode()
            => unchecked(MinX * 73856093 ^ MinY * 19349663 ^ MaxX * 83492791 ^ MaxY);

        public static bool operator ==(StructureBoundingBox a, StructureBoundingBox b) => a.Equals(b);
        public static bool operator !=(StructureBoundingBox a, StructureBoundingBox b) => !a.Equals(b);

        public override readonly string ToString()
            => $"StructBB([{MinX},{MinY}]→[{MaxX},{MaxY}]) {Width}×{Height}";
    }
}
