using RandomMap.Core;

namespace RandomMap.Runtime
{
    /// <summary>
    /// 跨 Chunk 邻居查询 — 用于 ChunkRenderer 的精确面剔除与 autotiling。
    ///
    /// 与 ChunkLocalLookup 的区别：
    ///   ChunkLocalLookup   — Chunk 边界外一律返回 Air（保守渲染 → 空心方框）
    ///   WorldDataNeighborLookup — 查询 WorldData 中相邻已加载 Chunk 的真实 block 数据
    ///
    /// 查询策略：
    ///   1. 若坐标在当前 Chunk 内 → 直接数组访问（O(1)）
    ///   2. 若坐标在其他 Chunk → BlockToChunk → WorldData.TryGetChunk → 查该 Chunk 的 block（O(1)）
    ///   3. 若对应 Chunk 未加载 → 返回 0/Air（保守：边界处仍渲染面）
    ///
    /// 性能：
    ///   每 tile 最多 4 次邻居查询。大部分邻居在当前 Chunk（快速路径），
    ///   只有 Chunk 边界 tile 需要 WorldData 字典查找。
    ///   对于 32x32 Chunk，边界 tile 最多 ~124 个，每个 1-2 次字典查找 = ~200 次/Chunk。
    /// </summary>
    public class WorldDataNeighborLookup : INeighborLookup
    {
        readonly WorldData worldData;
        readonly ChunkData currentChunk;
        readonly BlockData[] currentBlocks;
        readonly int chunkW;
        readonly int chunkH;
        readonly ChunkBounds currentBounds;

        public WorldDataNeighborLookup(WorldData worldData, ChunkData currentChunk)
        {
            this.worldData = worldData;
            this.currentChunk = currentChunk;
            this.currentBlocks = currentChunk.Blocks.Raw;
            this.chunkW = currentChunk.Bounds.SizeX;
            this.chunkH = currentChunk.Bounds.SizeY;
            this.currentBounds = currentChunk.Bounds;
        }

        /// <summary>
        /// 检查绝对 Block 坐标处是否为 solid。
        /// 跨 Chunk 查询：若相邻 Chunk 已加载，使用其真实数据。
        /// </summary>
        public bool IsSolid(int blockX, int blockY)
        {
            return GetTypeId(blockX, blockY) != 0;
        }

        /// <summary>
        /// 获取绝对 Block 坐标处的 typeId。
        /// 先查当前 Chunk（快速路径），再查 WorldData 中其他 Chunk。
        /// </summary>
        public ushort GetTypeId(int blockX, int blockY)
        {
            // 快速路径：当前 Chunk 内
            if (currentBounds.Contains(new BlockCoordinate(blockX, blockY)))
            {
                int lx = blockX - currentBounds.BlockMinX;
                int ly = blockY - currentBounds.BlockMinY;
                return currentBlocks[ly * chunkW + lx].typeId;
            }

            // 跨 Chunk 查询：BlockToChunk → WorldData
            int cx = WorldMath.FloorDiv(blockX, chunkW);
            int cy = WorldMath.FloorDiv(blockY, chunkH);
            var chunkPos = new ChunkCoordinate(cx, cy);

            if (worldData.TryGetChunk(chunkPos, out var neighborChunk))
            {
                var nb = neighborChunk.Bounds;
                int lx = blockX - nb.BlockMinX;
                int ly = blockY - nb.BlockMinY;

                // 防御：坐标应在邻居 Chunk 范围内
                if (lx >= 0 && lx < nb.SizeX && ly >= 0 && ly < nb.SizeY)
                    return neighborChunk.Blocks.Raw[ly * nb.SizeX + lx].typeId;
            }

            // Chunk 未加载 → 保守策略：视为 Air
            return 0;
        }
    }
}
