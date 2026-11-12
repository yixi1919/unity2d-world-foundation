namespace RandomMap.Core
{
    /// <summary>
    /// 世界中的 Block 类型。
    ///
    /// 使用 ushort 作为底层类型以支持最多 65535 种 Block。
    /// 0 = Air（空），始终为默认值。
    ///
    /// 范围规划：
    ///   0:        Air
    ///   1-99:     基础地形 (Stone, Dirt, Grass, Sand...)
    ///   10-19:    矿石
    ///   20-29:    建筑方块
    ///   30-39:    植物
    ///   40-49:    功能方块
    ///   100-65535: 预留（数据驱动扩展 / 模组）
    /// </summary>
    public enum BlockType : ushort
    {
        // ── 空 ──
        Air = 0,

        // ── 基础地形 (1-9) ──
        Stone      = 1,
        Dirt       = 2,
        Grass      = 3,
        Sand       = 4,
        Clay       = 5,
        Snow       = 6,
        Ice        = 7,
        Gravel     = 8,

        // ── 矿石 (10-19) ──
        IronOre    = 10,
        CopperOre  = 11,
        CoalOre    = 12,
        GoldOre    = 13,
        DiamondOre = 14,

        // ── 建筑 (20-29) ──
        Wood       = 20,
        Planks     = 21,
        Brick      = 22,
        StoneBrick = 23,
        Glass      = 24,

        // ── 植物 (30-39) ──
        GrassPlant = 30,
        FlowerRed  = 31,
        FlowerBlue = 32,
        Bush       = 33,
        TreeTrunk  = 34,
        TreeLeaves = 35,
        Cactus     = 36,

        // ── 功能 (40-49) ──
        CraftingTable = 40,
        Furnace       = 41,
        Chest         = 42,
        Door          = 43,
        Torch         = 44,
    }
}
