using System;

namespace RandomMap.Core
{
    /// <summary>
    /// 结构放置参数。
    ///
    /// 每个 StructureType 对应一个配置，存储在 StructureRegistry 中。
    /// StructureReservePass 读取这些参数来决定候选点位和放置规则。
    ///
    /// 为什么噪声阈值映射到放置概率:
    ///   对结构候选点 (candidateX, candidateY)，计算 placementNoise。
    ///   若 placementNoise > Threshold → 放置；否则跳过。
    ///   Threshold 0.9 = 稀疏（只有噪声极值处放置），0.3 = 密集。
    ///
    /// 为什么 minSpacing ≠ grid cell size:
    ///   minSpacing 是两座结构之间的最小距离（用于 overlap 后处理），
    ///   gridSpacing 是候选网格的间距（决定了候选点的密度）。
    ///   通常 gridSpacing < minSpacing，候选点多但只有少数通过 noise threshold。
    ///
    /// Priority 的作用:
    ///   高 Priority 结构先放置，占据的包围盒被预留。
    ///   低 Priority 结构不能与已放置结构重叠。
    ///   例如: Temple(100) > Village(50) > Cabin(10) > Ruin(0)
    /// </summary>
    [Serializable]
    public struct StructurePlacementConfig
    {
        /// <summary>结构类型（自引用，便于配置自描述）。</summary>
        public StructureType Type;

        /// <summary>
        /// 候选网格间距（Block 数）。候选点以 gridSpacing 为间隔均匀分布在世界上。
        /// 例如 120 表示每 120 blocks 产生一个候选点。
        /// 实际放置与否由 noise threshold + biome 约束决定。
        /// </summary>
        public float GridSpacing;

        /// <summary>
        /// 噪声阈值 [0, 1]。候选点的 placement noise 需超过此值才放置。
        /// 0.8+: 非常稀有。0.5: 中等密度。0.2: 密集。
        /// </summary>
        public float Threshold;

        /// <summary>
        /// 结构尺寸范围（Block 数）。实际尺寸由 seed 在范围内随机确定。
        /// 为什么是范围: 避免所有 Cabin 都是 7×5 的整齐重复感。
        /// </summary>
        public int MinWidth, MaxWidth;
        public int MinHeight, MaxHeight;

        /// <summary>放置 Priority。高 Priority 结构先放置（可以先占用包围盒）。</summary>
        public int Priority;

        /// <summary>
        /// 允许放置的群系列表。若为空则允许所有群系。
        /// StructureReservePass 通过采样群系噪声来确定候选点所属群系。
        /// </summary>
        public BiomeType[] AllowedBiomes;

        /// <summary>
        /// 是否要求放置在地表。若为 true，结构 Y 坐标由地表高度决定。
        /// 若为 false，Y 坐标由 GridSpacing 和噪声决定（如地下结构）。
        /// </summary>
        public bool PlaceOnSurface;

        /// <summary>
        /// 结构中心相对于地表的偏移（Block 数）。正数 = 在地表之上。
        /// 仅在 PlaceOnSurface=true 时有意义。
        /// 例如 SmallCabin: offset=-2（地基在地表下方 2 格）
        /// </summary>
        public int SurfaceOffsetY;

        /// <summary>该类型在一个世界中的最大实例数。-1 表示无限制。</summary>
        public int MaxInstances;
        public bool UseBottomAnchor;
        public int UndergroundY;
        public int MinDistanceFromOrigin;
        public int Clearance;
        public int AnchorX;
        public int AnchorY;

        public static StructurePlacementConfig FixedTemplate(StructureType type, int width, int height, bool surface)
        {
            return new StructurePlacementConfig
            {
                Type = type, GridSpacing = surface ? 700f : 900f,
                Threshold = 0f, MinWidth = width, MaxWidth = width,
                MinHeight = height, MaxHeight = height,
                Priority = type == StructureType.Dungeon ? 110 : 100,
                PlaceOnSurface = surface, UseBottomAnchor = true,
                UndergroundY = -180, MinDistanceFromOrigin = 300,
                Clearance = 20, MaxInstances = 1
            };
        }

        // ───────────────────────────────
        //  预定义
        // ───────────────────────────────

        public static readonly StructurePlacementConfig SmallCabin = new StructurePlacementConfig
        {
            Type           = StructureType.SmallCabin,
            GridSpacing    = 160f,
            Threshold      = 0.75f,
            MinWidth       = 5,  MaxWidth  = 9,
            MinHeight      = 4,  MaxHeight = 6,
            Priority       = 10,
            AllowedBiomes  = new[] { BiomeType.Forest, BiomeType.Plains, BiomeType.Taiga },
            PlaceOnSurface = true,
            SurfaceOffsetY = -2,
            MaxInstances   = -1,
        };

        public static readonly StructurePlacementConfig Ruin = new StructurePlacementConfig
        {
            Type           = StructureType.Ruin,
            GridSpacing    = 200f,
            Threshold      = 0.65f,
            MinWidth       = 4,  MaxWidth  = 12,
            MinHeight      = 3,  MaxHeight = 8,
            Priority       = 5,
            AllowedBiomes  = new[] { BiomeType.Forest, BiomeType.Desert, BiomeType.Snow,
                                     BiomeType.Plains, BiomeType.Savannah },
            PlaceOnSurface = true,
            SurfaceOffsetY = -1,
            MaxInstances   = -1,
        };

        public static readonly StructurePlacementConfig DungeonEntrance = new StructurePlacementConfig
        {
            Type           = StructureType.DungeonEntrance,
            GridSpacing    = 500f,
            Threshold      = 0.85f,
            MinWidth       = 6,  MaxWidth  = 10,
            MinHeight      = 4,  MaxHeight = 8,
            Priority       = 50,
            AllowedBiomes  = new[] { BiomeType.Forest, BiomeType.Mountain, BiomeType.Desert,
                                     BiomeType.Corruption },
            PlaceOnSurface = true,
            SurfaceOffsetY = 0,
            MaxInstances   = 3,
        };

        public static readonly StructurePlacementConfig DesertShrine = new StructurePlacementConfig
        {
            Type           = StructureType.DesertShrine,
            GridSpacing    = 250f,
            Threshold      = 0.7f,
            MinWidth       = 3,  MaxWidth  = 5,
            MinHeight      = 3,  MaxHeight = 5,
            Priority       = 8,
            AllowedBiomes  = new[] { BiomeType.Desert },
            PlaceOnSurface = true,
            SurfaceOffsetY = 0,
            MaxInstances   = -1,
        };

        public static readonly StructurePlacementConfig SnowIgloo = new StructurePlacementConfig
        {
            Type           = StructureType.SnowIgloo,
            GridSpacing    = 180f,
            Threshold      = 0.7f,
            MinWidth       = 4,  MaxWidth  = 7,
            MinHeight      = 3,  MaxHeight = 5,
            Priority       = 10,
            AllowedBiomes  = new[] { BiomeType.Snow, BiomeType.Tundra },
            PlaceOnSurface = true,
            SurfaceOffsetY = -1,
            MaxInstances   = -1,
        };
    }
}
