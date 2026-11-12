namespace RandomMap.Core
{
    /// <summary>
    /// 结构类型枚举。
    ///
    /// 每个值对应 StructureRegistry 中的一个 IStructureGenerator + StructurePlacementConfig。
    ///
    /// 为什么是 ushort 底层类型:
    ///   - 与 BlockType 保持一致风格
    ///   - 支持最多 65535 种结构类型
    ///   - byte 对齐，适合 NativeArray（Burst 迁移时）
    ///
    /// 扩展规则:
    ///   - 0-49: 小型装饰结构（cabin, ruin, statue）
    ///   - 50-99: 中型结构（dungeon entrance, arena, pyramid）
    ///   - 100-199: 大型结构（village, castle, temple complex）
    ///   - 200-255: 特殊/事件结构（world tree, meteor, boss arena）
    ///
    /// 已定义的值不可更改（存档兼容性）。
    /// </summary>
    public enum StructureType : ushort
    {
        /// <summary>未指定 / 未注册。</summary>
        None = 0,

        // ── 小型装饰 (1-9) ──
        SmallCabin        = 1,
        Ruin              = 2,
        DungeonEntrance   = 3,
        DesertShrine      = 4,
        SnowIgloo         = 5,
        Castle            = 101,
        Dungeon           = 102,

        // ── 未来预留 ──
        // Village         = 100,
        // Castle          = 101,
        // Temple          = 102,
        // WorldTree       = 200,
        // MeteorSite      = 201,
    }
}
