namespace RandomMap.Core
{
    /// <summary>
    /// 墙壁类型。Wall 与 Block 独立：同一 Block 可以同时有 BlockType 和 WallType。
    /// 例如：BlockType=Air + WallType=StoneWall = 一面独立的石墙（没有地面方块）。
    ///
    /// 使用 byte 作为底层类型（最多 256 种墙壁）。
    /// 0 = None。
    /// </summary>
    public enum WallType : byte
    {
        None = 0,

        // ── 基础墙壁 ──
        StoneWall     = 1,
        WoodWall      = 2,
        BrickWall     = 3,
        PlanksWall    = 4,
        GlassWall     = 5,
        DirtWall      = 6,

        // ── 矿石墙壁 ──
        IronWall      = 10,
        CopperWall    = 11,
        CoalWall      = 12,
        GoldWall      = 13,

        // ── 功能性 ──
        Fence         = 20,
    }
}
