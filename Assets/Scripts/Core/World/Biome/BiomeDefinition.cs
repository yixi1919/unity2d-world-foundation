using System;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// 单个群系的地形参数定义。
    ///
    /// 所有高度参数以"世界 Block Y"为单位（绝对坐标）。
    /// HeightScale 为乘数作用于地形噪声 ([-1,1] 范围)，实际地表 Y = BaseHeight + noise * HeightScale。
    ///
    /// 使用方式:
    ///   BiomeTable.Forest.BaseHeight → 60f
    ///   BiomeTable.GetBlended(primaryBiome, blendTo, blendWeight) → 插值后的参数
    ///
    /// 扩展性:
    ///   后续可在此 struct 添加:
    ///   - VegetationConfig[] (树木/花草密度)
    ///   - StructureConfig[] (村庄/神庙权重)
    ///   - WeatherConfig (雨/雪概率)
    ///   - EnemySpawnConfig (敌人类型/权重)
    ///
    /// 为什么是 struct 而非 class:
    ///   - 值语义，栈分配，零 GC
    ///   - 只读数据（构造后不可变），天然线程安全
    ///   - BiomeTable 返回副本，调用方不可修改原始数据
    ///
    /// 为什么不是 ScriptableObject:
    ///   - ScriptableObject 在热路径上访问慢（native call）
    ///   - struct 值拷贝在插值场景更方便
    ///   - 可通过 Editor 工具从 ScriptableObject 生成此 struct 的初始化代码
    /// </summary>
    [Serializable]
    public struct BiomeDefinition
    {
        // ───────────────────────────────
        //  标识
        // ───────────────────────────────

        /// <summary>群系类型。</summary>
        public BiomeType Biome;

        /// <summary>群系名称（调试用）。</summary>
        public string Name;

        // ───────────────────────────────
        //  地形高度参数
        // ───────────────────────────────

        /// <summary>
        /// 地表基准高度（世界 Block Y）。
        /// 地形噪声采样后叠加此高度: surfaceY = BaseHeight + noise * HeightScale。
        ///
        /// 不同群系设不同 BaseHeight 实现"高原"和"盆地":
        ///   Mountain +30, Forest 0, Ocean -25
        /// </summary>
        public float BaseHeight;

        /// <summary>
        /// 地形起伏幅度（Block 数）。
        /// 实际地表 Y 偏移 = terrainNoise * HeightScale。
        ///
        /// 值越大地形越崎岖:
        ///   Mountain 40, Desert 8, Ocean 3
        /// </summary>
        public float HeightScale;

        /// <summary>
        /// 地形噪声频率乘数。1.0 = 默认频率。
        /// >1 产生更密集的起伏（Mountain），<1 产生更平缓的起伏（Desert）。
        /// </summary>
        public float FrequencyScale;

        // ───────────────────────────────
        //  Block 层定义（地表向下）
        // ───────────────────────────────

        /// <summary>地表 Block 类型（Grass, Sand, Snow, Stone）。</summary>
        public BlockType SurfaceBlock;

        /// <summary>地表之下的次级 Block 类型（Dirt, Sand, Ice）。</summary>
        public BlockType SubsurfaceBlock;

        /// <summary>次级层的厚度（Block 数）。</summary>
        public int SubsurfaceThickness;

        /// <summary>深层 Block 类型（通常为 Stone）。</summary>
        public BlockType DeepBlock;

        // ───────────────────────────────
        //  洞穴密度
        // ───────────────────────────────

        /// <summary>
        /// 洞穴密度乘数。1.0 = 默认。>1 = 更多洞穴，0 = 无洞穴。
        /// CavePass 读取此值调整 carving threshold。
        /// </summary>
        public float CaveDensityMod;

        // ───────────────────────────────
        //  预定义
        // ───────────────────────────────

        public static readonly BiomeDefinition Forest = new BiomeDefinition
        {
            Biome               = BiomeType.Forest,
            Name                = "Forest",
            BaseHeight          = 60f,
            HeightScale         = 20f,
            FrequencyScale      = 1.0f,
            SurfaceBlock        = BlockType.Grass,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 5,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.0f,
        };

        public static readonly BiomeDefinition Desert = new BiomeDefinition
        {
            Biome               = BiomeType.Desert,
            Name                = "Desert",
            BaseHeight          = 55f,
            HeightScale         = 10f,
            FrequencyScale      = 0.6f,
            SurfaceBlock        = BlockType.Sand,
            SubsurfaceBlock     = BlockType.Sand,
            SubsurfaceThickness = 12,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 0.7f,
        };

        public static readonly BiomeDefinition Snow = new BiomeDefinition
        {
            Biome               = BiomeType.Snow,
            Name                = "Snow",
            BaseHeight          = 75f,
            HeightScale         = 15f,
            FrequencyScale      = 0.8f,
            SurfaceBlock        = BlockType.Snow,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 4,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 0.8f,
        };

        public static readonly BiomeDefinition Mountain = new BiomeDefinition
        {
            Biome               = BiomeType.Mountain,
            Name                = "Mountain",
            BaseHeight          = 90f,
            HeightScale         = 45f,
            FrequencyScale      = 1.4f,
            SurfaceBlock        = BlockType.Stone,
            SubsurfaceBlock     = BlockType.Stone,
            SubsurfaceThickness = 0,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.3f,
        };

        public static readonly BiomeDefinition Corruption = new BiomeDefinition
        {
            Biome               = BiomeType.Corruption,
            Name                = "Corruption",
            BaseHeight          = 58f,
            HeightScale         = 18f,
            FrequencyScale      = 0.9f,
            SurfaceBlock        = BlockType.Dirt,  // 后续可替换为腐化草
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 5,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.5f,
        };

        public static readonly BiomeDefinition Mushroom = new BiomeDefinition
        {
            Biome               = BiomeType.Mushroom,
            Name                = "Mushroom",
            BaseHeight          = 65f,
            HeightScale         = 12f,
            FrequencyScale      = 0.7f,
            SurfaceBlock        = BlockType.Dirt,  // 后续可替换为蘑菇草
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 5,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.2f,
        };

        public static readonly BiomeDefinition Plains = new BiomeDefinition
        {
            Biome               = BiomeType.Plains,
            Name                = "Plains",
            BaseHeight          = 55f,
            HeightScale         = 8f,
            FrequencyScale      = 0.5f,
            SurfaceBlock        = BlockType.Grass,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 5,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.0f,
        };

        public static readonly BiomeDefinition Ocean = new BiomeDefinition
        {
            Biome               = BiomeType.Ocean,
            Name                = "Ocean",
            BaseHeight          = 30f,
            HeightScale         = 3f,
            FrequencyScale      = 0.3f,
            SurfaceBlock        = BlockType.Sand,
            SubsurfaceBlock     = BlockType.Sand,
            SubsurfaceThickness = 5,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 0.3f,
        };

        public static readonly BiomeDefinition Swamp = new BiomeDefinition
        {
            Biome               = BiomeType.Swamp,
            Name                = "Swamp",
            BaseHeight          = 50f,
            HeightScale         = 5f,
            FrequencyScale      = 0.4f,
            SurfaceBlock        = BlockType.Grass,
            SubsurfaceBlock     = BlockType.Clay,
            SubsurfaceThickness = 8,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.1f,
        };

        public static readonly BiomeDefinition Jungle = new BiomeDefinition
        {
            Biome               = BiomeType.Jungle,
            Name                = "Jungle",
            BaseHeight          = 62f,
            HeightScale         = 22f,
            FrequencyScale      = 1.1f,
            SurfaceBlock        = BlockType.Grass,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 6,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.4f,
        };

        public static readonly BiomeDefinition Tundra = new BiomeDefinition
        {
            Biome               = BiomeType.Tundra,
            Name                = "Tundra",
            BaseHeight          = 68f,
            HeightScale         = 12f,
            FrequencyScale      = 0.7f,
            SurfaceBlock        = BlockType.Snow,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 3,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 0.6f,
        };

        public static readonly BiomeDefinition Taiga = new BiomeDefinition
        {
            Biome               = BiomeType.Taiga,
            Name                = "Taiga",
            BaseHeight          = 70f,
            HeightScale         = 16f,
            FrequencyScale      = 0.9f,
            SurfaceBlock        = BlockType.Grass,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 4,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 0.8f,
        };

        public static readonly BiomeDefinition Savannah = new BiomeDefinition
        {
            Biome               = BiomeType.Savannah,
            Name                = "Savannah",
            BaseHeight          = 56f,
            HeightScale         = 9f,
            FrequencyScale      = 0.6f,
            SurfaceBlock        = BlockType.Grass,
            SubsurfaceBlock     = BlockType.Dirt,
            SubsurfaceThickness = 4,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 0.9f,
        };

        // ───────────────────────────────
        //  地下群系（未来使用）
        // ───────────────────────────────

        public static readonly BiomeDefinition Underground = new BiomeDefinition
        {
            Biome               = BiomeType.Underground,
            Name                = "Underground",
            BaseHeight          = 0f,
            HeightScale         = 0f,
            FrequencyScale      = 0f,
            SurfaceBlock        = BlockType.Dirt,
            SubsurfaceBlock     = BlockType.Stone,
            SubsurfaceThickness = 2,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.0f,
        };

        public static readonly BiomeDefinition DeepCavern = new BiomeDefinition
        {
            Biome               = BiomeType.DeepCavern,
            Name                = "Deep Cavern",
            BaseHeight          = 0f,
            HeightScale         = 0f,
            FrequencyScale      = 0f,
            SurfaceBlock        = BlockType.Stone,
            SubsurfaceBlock     = BlockType.Stone,
            SubsurfaceThickness = 0,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 1.5f,
        };

        public static readonly BiomeDefinition Hell = new BiomeDefinition
        {
            Biome               = BiomeType.Hell,
            Name                = "Hell",
            BaseHeight          = 0f,
            HeightScale         = 0f,
            FrequencyScale      = 0f,
            SurfaceBlock        = BlockType.Stone,
            SubsurfaceBlock     = BlockType.Stone,
            SubsurfaceThickness = 0,
            DeepBlock           = BlockType.Stone,
            CaveDensityMod      = 2.0f,
        };
    }
}
