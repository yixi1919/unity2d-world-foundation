using System;

namespace RandomMap.Core
{
    /// <summary>
    /// Chunk 群系缓存 — 每列的 Primary/Secondary BiomeType + 噪声值 + 混合信息。
    ///
    /// BiomePass 填充，后续 Pass O(1) 查询。
    ///
    /// Primary/Secondary hierarchy (Terraria-style):
    ///   PrimaryBiomes[lx]  = 宏观骨架群系（Forest, Snow, Desert, Jungle, Corruption, Ocean）
    ///   SecondaryBiomes[lx] = 局部子群系 pocket（Plains, Savannah, Taiga, Swamp 等）
    ///                        BiomeType.None 表示该列无子群系
    ///   Biomes[lx]         = 有效群系：Secondary 优先，否则 Primary（下游 Pass 直接读此数组）
    ///
    /// 数据含义：
    ///   Biomes[lx]       = 该列的有效群系（Secondary ?? Primary）
    ///   NoiseValues[lx]  = 该列采样的原始噪声值（调试可视化 + 混合计算）
    ///   BlendTo[lx]      = 混合目标群系（BiomeType.None 表示无需混合）
    ///   BlendWeights[lx] = 混合权重 [0, 0.5]（0 = 纯主群系，0.5 = 边界完全混合）
    ///
    /// 混合信息由 BiomePass 预计算，TerrainPass 直接读取。
    /// 混合仅使用 Primary 群系边界（Secondary 是局部 pocket，不需要跨 biome 混合）。
    ///
    /// 内存：
    ///   默认 ChunkSizeX=32 → 约 224 bytes。
    ///   10000 个已加载 Chunk → 约 2.2 MB。可忽略。
    /// </summary>
    public sealed class ChunkBiomeData
    {
        /// <summary>每列有效群系（Secondary ?? Primary）。索引 = localX。BiomeType.None 表示未分配。</summary>
        public readonly BiomeType[] Biomes;

        /// <summary>每列宏观 Primary 群系。索引 = localX。</summary>
        public readonly BiomeType[] PrimaryBiomes;

        /// <summary>每列 Secondary 子群系。BiomeType.None 表示无子群系。</summary>
        public readonly BiomeType[] SecondaryBiomes;

        /// <summary>每列原始噪声值。索引 = localX。未分配时为 0。</summary>
        public readonly float[] NoiseValues;

        /// <summary>混合目标群系。BiomeType.None 表示无混合。</summary>
        public readonly BiomeType[] BlendTo;

        /// <summary>混合权重 [0, 0.5]。0 = 纯主群系。</summary>
        public readonly float[] BlendWeights;

        /// <summary>Chunk 宽度（== 所有数组的 Length）。</summary>
        public int Length => Biomes.Length;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public ChunkBiomeData(int chunkSizeX)
        {
            Biomes          = new BiomeType[chunkSizeX];
            PrimaryBiomes   = new BiomeType[chunkSizeX];
            SecondaryBiomes = new BiomeType[chunkSizeX];
            NoiseValues     = new float[chunkSizeX];
            BlendTo         = new BiomeType[chunkSizeX];
            BlendWeights    = new float[chunkSizeX];
            Clear();
        }

        // ───────────────────────────────
        //  操作
        // ───────────────────────────────

        /// <summary>所有列重置为 None/0。</summary>
        public void Clear()
        {
            Array.Fill(Biomes,          BiomeType.None);
            Array.Fill(PrimaryBiomes,   BiomeType.None);
            Array.Fill(SecondaryBiomes, BiomeType.None);
            Array.Fill(NoiseValues,     0f);
            Array.Fill(BlendTo,         BiomeType.None);
            Array.Fill(BlendWeights,    0f);
        }

        /// <summary>获取 localX 处的群系。</summary>
        public BiomeType GetBiome(int localX) => Biomes[localX];

        /// <summary>获取 localX 处的噪声值。</summary>
        public float GetNoiseValue(int localX) => NoiseValues[localX];

        /// <summary>获取 localX 处的混合信息。</summary>
        public (BiomeType blendTo, float weight) GetBlendInfo(int localX)
            => (BlendTo[localX], BlendWeights[localX]);

        /// <summary>
        /// ref 索引器 —— 允许 BiomePass 直接写入而无方法调用开销。
        /// </summary>
        public ref BiomeType this[int localX] => ref Biomes[localX];

        public override string ToString()
            => $"ChunkBiomeData[len={Length}]";
    }
}
