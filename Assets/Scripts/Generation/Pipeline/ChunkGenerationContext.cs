using System;
using RandomMap.Core;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation
{
    /// <summary>
    /// Chunk 生成上下文。
    ///
    /// 包含单个 Chunk 在一次 Pass 执行期间需要的所有数据和工具方法。
    ///
    /// 设计：
    ///   - 可变 struct（ref 传递避免复制），包含 ChunkData 引用（class）
    ///   - 提供 CreateRandom() 和 SampleNoise() 便利方法
    ///   - 每个 Pass 执行前由 Pipeline 重新构建此 struct
    ///
    /// 线程安全：
    ///   - 每个 Chunk 有独立的 context 和 ChunkData
    ///   - 多个 Chunk 可并行生成，互不干扰
    /// </summary>
    public struct ChunkGenerationContext
    {
        // ───────────────────────────────
        //  场景数据（由 Pipeline 填充）
        // ───────────────────────────────

        /// <summary>世界种子。</summary>
        public WorldSeed WorldSeed;

        /// <summary>当前 Chunk 坐标。</summary>
        public ChunkCoordinate Chunk;

        /// <summary>世界配置引用。</summary>
        public WorldSettings Settings;

        /// <summary>
        /// 当前 Chunk 的数据容器。
        /// 所有 Pass 原地修改此 ChunkData.Blocks。
        /// </summary>
        public ChunkData ChunkData;

        /// <summary>当前执行的 Pass 索引（0-based）。</summary>
        public int PassIndex;

        /// <summary>当前执行的 Pass ID。</summary>
        public uint PassId;

        /// <summary>总 Pass 数量。</summary>
        public int TotalPasses;

        // ───────────────────────────────
        //  派生属性
        // ───────────────────────────────

        /// <summary>Chunk 尺寸 X。</summary>
        public readonly int SizeX => Settings.ChunkSizeX;

        /// <summary>Chunk 尺寸 Y。</summary>
        public readonly int SizeY => Settings.ChunkSizeY;

        /// <summary>Chunk 原点 Block 坐标 X。</summary>
        public readonly int OriginX => Chunk.x * SizeX;

        /// <summary>Chunk 原点 Block 坐标 Y。</summary>
        public readonly int OriginY => Chunk.y * SizeY;

        /// <summary>生成进度 0.0-1.0。</summary>
        public readonly float Progress
            => TotalPasses > 0 ? (float)(PassIndex + 1) / TotalPasses : 1f;

        // ───────────────────────────────
        //  Block 访问
        // ───────────────────────────────

        /// <summary>通过局部坐标获取 Block 的 ref 引用。</summary>
        public ref BlockData GetBlock(int localX, int localY)
            => ref ChunkData.GetBlock(localX, localY);

        /// <summary>通过绝对坐标获取 Block 的 ref 引用。</summary>
        public ref BlockData GetBlockAbsolute(int blockX, int blockY)
        {
            int lx = blockX - OriginX;
            int ly = blockY - OriginY;
            return ref ChunkData.GetBlock(lx, ly);
        }

        /// <summary>通过绝对 BlockCoordinate 获取 Block 的 ref 引用。</summary>
        public ref BlockData GetBlockAbsolute(BlockCoordinate block)
            => ref GetBlockAbsolute(block.x, block.y);

        /// <summary>局部坐标是否在 Chunk 范围内。</summary>
        public readonly bool IsInBounds(int localX, int localY)
            => (uint)localX < (uint)SizeX && (uint)localY < (uint)SizeY;

        // ───────────────────────────────
        //  随机
        // ───────────────────────────────

        /// <summary>
        /// 为此 (Chunk, Pass) 创建确定性随机生成器。
        /// 相同 (world seed, chunk, passId) 永远返回相同序列。
        /// </summary>
        public readonly DeterministicRandom CreateRandom()
        {
            return ChunkRandom.Create(WorldSeed, Chunk, PassId);
        }

        /// <summary>
        /// 为此 Chunk 内的特定 Feature 创建确定性随机生成器。
        /// 不同 Feature 的随机流完全独立。
        /// </summary>
        public readonly DeterministicRandom CreateFeatureRandom(uint featureSalt)
        {
            return ChunkRandom.CreateFeature(WorldSeed, Chunk, PassId, featureSalt);
        }

        /// <summary>
        /// 为此 Block 位置创建确定性随机生成器（位置级）。
        /// Feature 的微观细节（形状/大小）应使用此方法。
        /// </summary>
        public readonly DeterministicRandom CreatePositionalRandom(
            WorldSeed worldSeed, int blockX, int blockY, uint featureSalt)
        {
            return ChunkRandom.CreatePositional(worldSeed, blockX, blockY, featureSalt);
        }

        // ───────────────────────────────
        //  噪声采样
        // ───────────────────────────────

        /// <summary>
        /// 在绝对世界坐标 (blockX, blockY) 处采样噪声。
        /// 保证 Chunk 边界连续性。
        /// </summary>
        public readonly float SampleNoise(INoise2D noise, int blockX, int blockY)
        {
            return noise.Sample(blockX, blockY);
        }

        public readonly float SampleNoise01(INoise2D noise, int blockX, int blockY)
        {
            return noise.Sample01(blockX, blockY);
        }

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        /// <summary>
        /// 创建上下文（通常由 Pipeline 调用）。
        /// </summary>
        public ChunkGenerationContext(
            WorldSeed worldSeed,
            ChunkCoordinate chunk,
            WorldSettings settings,
            ChunkData chunkData,
            int passIndex,
            uint passId,
            int totalPasses)
        {
            WorldSeed   = worldSeed;
            Chunk       = chunk;
            Settings    = settings;
            ChunkData   = chunkData;
            PassIndex   = passIndex;
            PassId      = passId;
            TotalPasses = totalPasses;
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override readonly string ToString()
            => $"GenCtx({Chunk}, pass={PassIndex}/{TotalPasses}, id={PassId})";
    }
}
