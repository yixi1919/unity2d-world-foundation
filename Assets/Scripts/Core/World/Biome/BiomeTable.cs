using System.Collections.Generic;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// 群系定义查找表 — 从 BiomeType 获取 BiomeDefinition，支持插值混合。
    ///
    /// 与 WorldDatabase 同为静态数据库。未来可迁移至 ScriptableObject。
    ///
    /// 使用:
    ///   BiomeDefinition def = BiomeTable.Get(BiomeType.Forest);
    ///   BiomeDefinition blended = BiomeTable.GetBlended(primary, blendTo, blendWeight);
    ///
    /// 线程安全: 只读查询，无锁。
    /// </summary>
    public static class BiomeTable
    {
        static readonly Dictionary<BiomeType, BiomeDefinition> definitions;
        static readonly BiomeDefinition fallback;

        static BiomeTable()
        {
            definitions = new Dictionary<BiomeType, BiomeDefinition>();
            Register(BiomeDefinition.Forest);
            Register(BiomeDefinition.Desert);
            Register(BiomeDefinition.Snow);
            Register(BiomeDefinition.Mountain);
            Register(BiomeDefinition.Corruption);
            Register(BiomeDefinition.Mushroom);
            Register(BiomeDefinition.Plains);
            Register(BiomeDefinition.Ocean);
            Register(BiomeDefinition.Swamp);
            Register(BiomeDefinition.Jungle);
            Register(BiomeDefinition.Tundra);
            Register(BiomeDefinition.Taiga);
            Register(BiomeDefinition.Savannah);
            Register(BiomeDefinition.Underground);
            Register(BiomeDefinition.DeepCavern);
            Register(BiomeDefinition.Hell);

            fallback = BiomeDefinition.Forest;
        }

        static void Register(BiomeDefinition def)
        {
            definitions[def.Biome] = def;
        }

        // ───────────────────────────────
        //  查询
        // ───────────────────────────────

        /// <summary>
        /// 获取指定群系的地形参数。未找到时返回 Forest 默认值。
        /// </summary>
        public static BiomeDefinition Get(BiomeType biome)
        {
            if (definitions.TryGetValue(biome, out var def))
                return def;
            Debug.LogWarning($"BiomeTable: 未找到 {biome} 的定义，使用 Forest 兜底。");
            return fallback;
        }

        /// <summary>
        /// 尝试获取。返回 false 表示该群系未定义。
        /// </summary>
        public static bool TryGet(BiomeType biome, out BiomeDefinition def)
            => definitions.TryGetValue(biome, out def);

        // ───────────────────────────────
        //  混合
        // ───────────────────────────────

        /// <summary>
        /// 对两个群系的地形参数进行线性插值。
        ///
        /// 插值规则:
        ///   - 数值参数 (BaseHeight, HeightScale, FrequencyScale, CaveDensityMod): lerp
        ///   - Block 类型 (SurfaceBlock, SubsurfaceBlock, DeepBlock): 使用主群系的
        ///   - SubsurfaceThickness: 使用主群系的
        ///   - 标识字段 (Biome, Name): 使用主群系的
        ///
        /// 为什么 Block 类型不混合:
        ///   在群系边界 lerp(Grass, Sand, 0.5) 没有意义。
        ///   实际效果: 地形高度平滑过渡，Block 类型在边界处切换。
        ///   由于地表高度在过渡区也是平滑的，视觉上不会有硬边。
        ///
        /// 性能: 纯栈变量，零分配。
        /// </summary>
        /// <param name="primary">主群系定义。</param>
        /// <param name="secondary">次群系定义（无混合时为 default）。</param>
        /// <param name="t">混合权重 [0,1]。0 = 纯主群系，1 = 纯次群系（实际在 BiomePass 中限制为 [0, 0.5]）。</param>
        public static BiomeDefinition Blend(BiomeDefinition primary, BiomeDefinition secondary, float t)
        {
            if (t <= 0f || secondary.Biome == BiomeType.None)
                return primary;
            if (t >= 1f)
                return secondary;

            return new BiomeDefinition
            {
                Biome          = primary.Biome,
                Name           = primary.Name,
                BaseHeight     = Mathf.Lerp(primary.BaseHeight,     secondary.BaseHeight,     t),
                HeightScale    = Mathf.Lerp(primary.HeightScale,    secondary.HeightScale,    t),
                FrequencyScale = Mathf.Lerp(primary.FrequencyScale, secondary.FrequencyScale, t),
                SurfaceBlock   = primary.SurfaceBlock,
                SubsurfaceBlock = primary.SubsurfaceBlock,
                SubsurfaceThickness = primary.SubsurfaceThickness,
                DeepBlock      = primary.DeepBlock,
                CaveDensityMod = Mathf.Lerp(primary.CaveDensityMod, secondary.CaveDensityMod, t),
            };
        }
    }
}
