namespace RandomMap.Runtime
{
    /// <summary>
    /// Block 邻居查询接口 — 用于 ChunkRenderer 面剔除与 autotiling。
    ///
    /// 面剔除逻辑：
    ///   对于每个 solid tile，查询其 4 个 cardinal 邻居。
    ///   若任一邻居为 Air → tile 有暴露面 → 生成 quad。
    ///   若全部 4 个邻居均为 solid → tile 被完全遮挡 → 跳过。
    ///
    /// Autotiling 逻辑（bitmask）：
    ///   对于每个 solid tile，查询 4 个 cardinal 邻居的 typeId。
    ///   邻居与当前 tile 同类型 → bit=1，不同类型 → bit=0。
    ///   4-bit mask 用于选择 atlas 中 16 种 variant 之一。
    ///
    /// 跨 Chunk 边界处理：
    ///   实现在 Chunk 边界外返回 false / typeId=0（= Air），
    ///   保守策略：边界 tile 的面向外的一侧始终渲染。
    ///   未来可换为 WorldData 感知实现，查询相邻 Chunk 的真实数据。
    /// </summary>
    public interface INeighborLookup
    {
        /// <summary>
        /// 检查绝对 Block 坐标处是否为 solid（非 Air）。
        /// 坐标超出已知范围时返回 false（安全默认：视为 Air，渲染暴露面）。
        /// </summary>
        /// <param name="blockX">绝对 Block X 坐标</param>
        /// <param name="blockY">绝对 Block Y 坐标</param>
        /// <returns>true = solid，false = air 或未知</returns>
        bool IsSolid(int blockX, int blockY);

        /// <summary>
        /// 获取绝对 Block 坐标处的 typeId。
        /// 用于 autotiling 同类型邻居比较。
        /// 坐标超出已知范围时返回 0（Air）。
        /// </summary>
        /// <param name="blockX">绝对 Block X 坐标</param>
        /// <param name="blockY">绝对 Block Y 坐标</param>
        /// <returns>typeId（0 = Air 或未知）</returns>
        ushort GetTypeId(int blockX, int blockY);
    }
}
