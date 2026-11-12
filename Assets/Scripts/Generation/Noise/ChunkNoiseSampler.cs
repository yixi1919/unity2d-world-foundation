using RandomMap.Core;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// Chunk 噪声采样工具。
    ///
    /// 将 INoise2D 采样值填充到 FastGrid2D&lt;float&gt; 中。
    ///
    /// 关键设计 — Chunk 边界连续性:
    ///   噪声以世界绝对坐标 (BlockCoordinate) 采样，而不是 Chunk 局部坐标。
    ///   相邻 Chunk 的边界 Block 共享相同的世界坐标 → 噪声值连续。
    ///
    ///   正确: noise.Sample(blockWorldX * f, blockWorldY * f)
    ///   错误: noise.Sample(localX * f, localY * f)  ← 边界断裂
    ///
    /// 性能:
    ///   - 单次遍历，O(ChunkSizeX × ChunkSizeY)
    ///   - 直接写入 T[] 数组 (Span<T> 可选)
    ///   - 未来可迁移到 IJobParallelFor (每个 block 独立)
    /// </summary>
    public static class ChunkNoiseSampler
    {
        /// <summary>
        /// 对整个 Chunk 逐 Block 采样噪声，输出到 FastGrid2D。
        /// </summary>
        public static FastGrid2D<float> SampleChunk(
            ChunkCoordinate chunk,
            INoise2D noise,
            WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            int w = ws.ChunkSizeX;
            int h = ws.ChunkSizeY;
            var grid = new FastGrid2D<float>(w, h);

            // 此 Chunk 的原点 Block 坐标
            int originX = chunk.x * w;
            int originY = chunk.y * h;

            var raw = grid.Raw;
            for (int y = 0; y < h; y++)
            {
                int worldY = originY + y;
                int rowStart = y * w;
                for (int x = 0; x < w; x++)
                {
                    int worldX = originX + x;
                    raw[rowStart + x] = noise.Sample(worldX, worldY);
                }
            }

            return grid;
        }

        /// <summary>
        /// 对整个 Chunk 采样噪声，输出到已存在的 FastGrid2D（避免重新分配）。
        /// </summary>
        public static void SampleChunkInto(
            ChunkCoordinate chunk,
            INoise2D noise,
            FastGrid2D<float> output,
            WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            int w = ws.ChunkSizeX;
            int h = ws.ChunkSizeY;

            int originX = chunk.x * w;
            int originY = chunk.y * h;

            var raw = output.Raw;
            for (int y = 0; y < h; y++)
            {
                int worldY = originY + y;
                int rowStart = y * w;
                for (int x = 0; x < w; x++)
                {
                    int worldX = originX + x;
                    raw[rowStart + x] = noise.Sample(worldX, worldY);
                }
            }
        }

        /// <summary>
        /// 采样 01 版本 [0, 1]。
        /// </summary>
        public static FastGrid2D<float> SampleChunk01(
            ChunkCoordinate chunk,
            INoise2D noise,
            WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            int w = ws.ChunkSizeX;
            int h = ws.ChunkSizeY;
            var grid = new FastGrid2D<float>(w, h);

            int originX = chunk.x * w;
            int originY = chunk.y * h;

            var raw = grid.Raw;
            for (int y = 0; y < h; y++)
            {
                int worldY = originY + y;
                int rowStart = y * w;
                for (int x = 0; x < w; x++)
                {
                    int worldX = originX + x;
                    raw[rowStart + x] = noise.Sample01(worldX, worldY);
                }
            }

            return grid;
        }

        /// <summary>
        /// 批量采样：同时用多个噪声采样同一 Chunk。
        /// 单次遍历减少 cache miss。
        /// </summary>
        public static void SampleChunkMulti(
            ChunkCoordinate chunk,
            INoise2D[] noises,
            FastGrid2D<float>[] outputs,
            WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            int w = ws.ChunkSizeX;
            int h = ws.ChunkSizeY;
            int count = noises.Length;

            int originX = chunk.x * w;
            int originY = chunk.y * h;

            for (int y = 0; y < h; y++)
            {
                int worldY = originY + y;
                for (int x = 0; x < w; x++)
                {
                    int worldX = originX + x;
                    for (int n = 0; n < count; n++)
                    {
                        outputs[n].Raw[y * w + x] = noises[n].Sample(worldX, worldY);
                    }
                }
            }
        }

        /// <summary>
        /// 采样单个 Block 的噪声值（按需使用，避免每 block 调用）。
        /// 使用 world absolute 坐标以保证跨 Chunk 连续。
        /// </summary>
        public static float SampleBlock(
            BlockCoordinate block,
            INoise2D noise)
        {
            return noise.Sample(block.x, block.y);
        }

        /// <summary>
        /// 采样单个 Block 的 01 噪声值。
        /// </summary>
        public static float SampleBlock01(
            BlockCoordinate block,
            INoise2D noise)
        {
            return noise.Sample01(block.x, block.y);
        }
    }
}
