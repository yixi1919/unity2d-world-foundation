namespace RandomMap.Generation
{
    /// <summary>
    /// Generation Pass 种子常量。
    ///
    /// 每个生成 pass 有独立的数值标识，用于从 world seed + chunk 派生独立的随机流。
    /// 不同 pass 之间随机序列完全隔离。
    ///
    /// 使用方式:
    ///   var rand = ChunkRandom.Create(worldSeed, chunk, GenerationPassSeed.Terrain);
    ///
    /// 扩展规则:
    ///   - 新 feature 的 salt 添加到对应 pass 区域内
    ///   - 新 feature salt 不影响已有 feature 的随机结果
    ///   - pass id 一旦定义不可更改（否则破坏存档兼容性）
    /// </summary>
    public static class GenerationPassSeed
    {
        // ═══════════════════════════════════════
        //  核心 Pass
        // ═══════════════════════════════════════

        /// <summary>地形生成: 高度图、基础方块填充。</summary>
        public const uint Terrain = 1;

        /// <summary>洞穴/隧道生成。</summary>
        public const uint Cave = 2;

        /// <summary>矿石矿脉生成。</summary>
        public const uint Ore = 3;

        /// <summary>大型结构: 村庄、地牢、神庙。</summary>
        public const uint Structure = 4;

        /// <summary>装饰: 树、花、草、石头。</summary>
        public const uint Decoration = 5;

        /// <summary>生物群系映射。</summary>
        public const uint Biome = 6;

        /// <summary>液体: 湖泊、河流。</summary>
        public const uint Liquid = 7;

        /// <summary>地表分析: 建立 SurfaceData 缓存。</summary>
        public const uint Surface = 8;

        /// <summary>地表修饰: Dirt→Grass。</summary>
        public const uint Grass = 9;

        /// <summary>蠕虫隧道挖掘: 基于 Perlin 方向场的相关随机游走。</summary>
        public const uint WormDigger = 10;

        /// <summary>元胞自动机平滑: 对洞穴/隧道执行 B/S 规则迭代平滑。</summary>
        public const uint CellularAutomata = 11;

        // ═══════════════════════════════════════
        //  Feature Salt — Ore Pass
        // ═══════════════════════════════════════

        public const uint IronVein   = 101;
        public const uint CopperVein = 102;
        public const uint CoalVein   = 103;
        public const uint GoldVein   = 104;
        public const uint DiamondVein = 105;

        // ═══════════════════════════════════════
        //  Feature Salt — Decoration Pass
        // ═══════════════════════════════════════

        public const uint Tree       = 201;
        public const uint Cactus     = 202;
        public const uint GrassTuft  = 203;
        public const uint Flower     = 204;
        public const uint Rock       = 205;
        public const uint Bush       = 206;
        public const uint Mushroom   = 207;

        // ═══════════════════════════════════════
        //  Feature Salt — Structure Pass
        // ═══════════════════════════════════════

        public const uint Village    = 301;
        public const uint Dungeon    = 302;
        public const uint Temple     = 303;
        public const uint Ruins      = 304;

        // ═══════════════════════════════════════
        //  特征点 Salt（跨 pass 使用）
        // ═══════════════════════════════════════

        /// <summary>特征位置候选点生成。</summary>
        public const uint CandidatePoint = 501;

        /// <summary>噪声偏移种子。</summary>
        public const uint NoiseOffset = 601;
    }
}
