namespace RandomMap.Core
{
    /// <summary>
    /// 液体类型。
    ///
    /// 液体系统独立于固体 Block：液体存储在 BlockData 的 liquidId/liquidLevel 字段。
    /// 一个 Block 可以同时有固体和液体（例如：半浸没在水中的石头）。
    ///
    /// byte 底层类型，0 = None。
    /// </summary>
    public enum LiquidType : byte
    {
        None = 0,

        Water = 1,
        Lava  = 2,
        Oil   = 3,
        Acid  = 4,
    }
}
