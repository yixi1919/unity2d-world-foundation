using RandomMap.Core;

namespace RandomMap.Generation
{
    /// <summary>
    /// Chunk Random 工厂。
    ///
    /// 从 (world seed, chunk 坐标, pass id) 派生独立确定性 PRNG。
    /// 所有 Create* 方法都是纯函数 — 相同输入永远返回相同 DeterministicRandom 初始状态。
    ///
    /// 设计原则 (Deterministic Random Pipeline):
    ///
    ///   1. Chunk 级随机: Create(worldSeed, chunk, passId)
    ///      → 每个 (chunk × pass) 有独立随机流
    ///      → 不同 Chunk 生成互不影响
    ///      → 不同 Pass 生成互不影响
    ///
    ///   2. Feature 级随机: CreateFeature(worldSeed, chunk, passId, featureSalt)
    ///      → 每个 feature 类型在 Chunk 内的"宏观决策"(数量/位置)
    ///        使用从 chunk seed + featureSalt 派生的独立流
    ///      → 新增 feature 类型不影响已有 feature
    ///
    ///   3. 位置级随机: CreatePositional(worldSeed, blockX, blockY, featureSalt)
    ///      → feature 在具体坐标上的"形状/大小"使用位置派生 seed
    ///      → 树的位置决定树的形状，不受其他树的随机消耗影响
    ///      → 改变 feature 数量不影响已存在 feature 的形状
    ///
    ///   4. 层级关系:
    ///      worldSeed
    ///        └─→ ChunkRandom.Create           → ChunkRand     (chunk+pass 级)
    ///             ├─→ ChunkRandom.CreateFeature → FeatureRand  (feature 级)
    ///             │    └─→ CreatePositional      → PositionRand (位置级)
    ///             └─→ ChunkRandom.CreatePositional  → PositionRand (直接位置级)
    ///
    /// 线程安全: 所有方法为纯函数，无共享状态，天然线程安全。
    /// </summary>
    public static class ChunkRandom
    {
        // ═══════════════════════════════════════
        //  Chunk 级 (per chunk × pass)
        // ═══════════════════════════════════════

        /// <summary>
        /// 创建 (worldSeed, chunk, passId) 的独立 PRNG。
        ///
        /// 用于 Chunk 内的"宏观决策":
        ///   - 本 Chunk 有多少个矿脉?
        ///   - 本 Chunk 矿脉在哪些局部坐标?
        ///   - 本 Chunk 有多少棵树?
        ///
        /// 等效调用返回完全相同状态的 DeterministicRandom。
        /// </summary>
        public static DeterministicRandom Create(
            uint worldSeed,
            int chunkX, int chunkY,
            uint passId)
        {
            ulong seed = SeedUtility.HashChunkCoord(chunkX, chunkY, worldSeed);
            seed = SeedUtility.Combine(seed, passId);
            return new DeterministicRandom(seed);
        }

        /// <summary>ChunkCoordinate 版本。</summary>
        public static DeterministicRandom Create(
            uint worldSeed,
            ChunkCoordinate chunk,
            uint passId)
        {
            return Create(worldSeed, chunk.x, chunk.y, passId);
        }

        /// <summary>WorldSeed 版本。</summary>
        public static DeterministicRandom Create(
            WorldSeed worldSeed,
            int chunkX, int chunkY,
            uint passId)
        {
            return Create((uint)worldSeed.Value, chunkX, chunkY, passId);
        }

        /// <summary>WorldSeed + ChunkCoordinate 版本。</summary>
        public static DeterministicRandom Create(
            WorldSeed worldSeed,
            ChunkCoordinate chunk,
            uint passId)
        {
            return Create((uint)worldSeed.Value, chunk.x, chunk.y, passId);
        }

        // ═══════════════════════════════════════
        //  Feature 级 (per chunk × pass × feature)
        // ═══════════════════════════════════════

        /// <summary>
        /// 创建某 feature 类型在此 Chunk 内的独立 PRNG。
        ///
        /// 从 (worldSeed + chunk + pass + featureSalt) 派生，隔离于其他 feature。
        /// 用于 feature 的"宏观决策"：
        ///   - 铁矿石在此 Chunk 中的矿脉数量和位置
        ///   - 树木在此 Chunk 中的数量和位置
        ///
        /// 保证：新增 feature 类型不影响已有 feature 的随机结果。
        /// </summary>
        public static DeterministicRandom CreateFeature(
            uint worldSeed,
            int chunkX, int chunkY,
            uint passId,
            uint featureSalt)
        {
            ulong seed = SeedUtility.HashChunkCoord(chunkX, chunkY, worldSeed);
            seed = SeedUtility.Combine(seed, passId);
            seed = SeedUtility.Combine(seed, featureSalt);
            return new DeterministicRandom(seed);
        }

        /// <summary>WorldSeed + ChunkCoordinate 版本。</summary>
        public static DeterministicRandom CreateFeature(
            WorldSeed worldSeed,
            ChunkCoordinate chunk,
            uint passId,
            uint featureSalt)
        {
            return CreateFeature((uint)worldSeed.Value, chunk.x, chunk.y, passId, featureSalt);
        }

        // ═══════════════════════════════════════
        //  位置级 (per world position × feature)
        // ═══════════════════════════════════════

        /// <summary>
        /// 创建完全由世界坐标决定的独立 PRNG。
        ///
        /// 用于 feature 的"微观细节"：
        ///   - 某棵树有多高？分枝多少？
        ///   - 某矿脉在 Block(342, 178) 处半径多大？
        ///
        /// 关键保证：同一坐标同一 feature 永远生成相同形状，
        /// 即使该坐标上是否存在 feature 由父级随机数决定。
        /// 这使得"feature 的形状"与"feature 是否在此位置生成"解耦。
        /// </summary>
        public static DeterministicRandom CreatePositional(
            WorldSeed worldSeed,
            int blockX, int blockY,
            uint featureSalt)
        {
            ulong seed = SeedUtility.HashBlockCoord(blockX, blockY, (uint)worldSeed.Value, featureSalt);
            return new DeterministicRandom(seed);
        }

        /// <summary>WorldSeed + BlockCoordinate 版本。</summary>
        public static DeterministicRandom CreatePositional(
            WorldSeed worldSeed,
            BlockCoordinate block,
            uint featureSalt)
        {
            return CreatePositional((uint)worldSeed.Value, block.x, block.y, featureSalt);
        }

        public static DeterministicRandom CreatePositional(
    uint worldSeed,
    int blockX,
    int blockY,
    uint featureSalt)
        {
            ulong seed = SeedUtility.HashBlockCoord(
                blockX,
                blockY,
                worldSeed,
                featureSalt);

            return new DeterministicRandom(seed);
        }
        // ═══════════════════════════════════════
        //  从父随机派生 (推进父状态)
        // ═══════════════════════════════════════

        /// <summary>
        /// 从父 PRNG 消费随机值派生子 PRNG。
        ///
        /// 这会推进 parent 的状态 (消耗 2 个 uint 作为新 seed)。
        /// 适用于：父 PRNG 决定"创建 N 个 Features"后，
        /// 每个 Feature 从父 PRNG 获取独立的初始化 seed。
        ///
        /// 注意：此方法修改 parent 状态。
        ///       调用顺序改变会改变所有子 random。
        ///       用于确定性要求不严格的场景。
        /// </summary>
        public static DeterministicRandom Fork(ref DeterministicRandom parent)
        {
            uint a = parent.NextUInt();
            uint b = parent.NextUInt();
            ulong seed = ((ulong)a << 32) | b;
            return new DeterministicRandom(seed);
        }

        /// <summary>
        /// 从父 PRNG 派生，不推进父状态。
        /// 使用额外的 salt 而不是消费父随机值，保证从同一父状态多次调用返回相同子 PRNG。
        /// </summary>
        public static DeterministicRandom ForkStatic(
            DeterministicRandom parent,
            uint salt)
        {
            ulong seed = SeedUtility.Combine(parent.State, salt);
            return new DeterministicRandom(seed);
        }

        // ═══════════════════════════════════════
        //  噪声种子
        // ═══════════════════════════════════════

        /// <summary>
        /// 为噪声函数生成位置种子。
        /// 用于从 (worldSeed, blockX, blockY, noiseType) 派生噪声偏移。
        /// </summary>
        public static uint GetNoiseSeed(
            uint worldSeed,
            int blockX, int blockY,
            uint noiseType)
        {
            return unchecked((uint)SeedUtility.HashBlockCoord(
                blockX, blockY, worldSeed, noiseType));
        }

        /// <summary>获取 Chunk 级噪声种子。</summary>
        public static uint GetNoiseSeedChunk(
            uint worldSeed,
            int chunkX, int chunkY,
            uint noiseType)
        {
            ulong hash = SeedUtility.HashChunkCoord(chunkX, chunkY, worldSeed);
            return unchecked((uint)SeedUtility.Combine(hash, noiseType));
        }
    }
}
