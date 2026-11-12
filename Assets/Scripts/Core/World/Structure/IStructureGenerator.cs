using RandomMap.Generation;

namespace RandomMap.Core
{
    /// <summary>
    /// 结构生成器接口 — 将 StructureInstance 的 Chunk Slice 写入 ChunkData。
    ///
    /// 由 StructurePass 调用，对每个与当前 chunk 相交的结构实例调用一次。
    ///
    /// 约定:
    ///   - Generate 只写当前 chunk 范围内的 block（通过 ctx.GetBlock(lx, ly)改写）
    ///   - 生成器调用 StructureBoundingBox.GetChunkIntersection 获取局部坐标迭代范围
    ///   - 生成器不查询邻居 chunk（保证无 chunk 间依赖）
    ///   - 所有随机性从 instance.Seed 派生（保证 deterministic）
    ///   - 生成器可以覆盖已有 block（Order=400 > TerrainPass=10）
    ///   - 生成器可以读取已有 block 来判断地形（例如放置地基）
    ///
    /// 为什么是接口而非 delegate:
    ///   - 每个结构类型需要不同的生成逻辑（几百行代码）
    ///   - 接口支持模块化组织（每个结构一个 .cs 文件）
    ///   - StructureRegistry 通过 Type 索引到对应的 generator
    ///
    /// 为什么 Generate 参数是 ref ctx + instance 而非 context wrapper:
    ///   - 保持与 Pass.Execute(ref ChunkGenerationContext) 一致的风格
    ///   - 避免额外的 context 对象分配（零 GC）
    ///   - 生成器内可直接使用 ctx.GetBlock/ctx.IsInBounds 等方法
    ///
    /// 线程安全:
    ///   - 生成器实现应为无状态（readonly struct 或 static class）
    ///   - 不同 chunk 的 ctx 完全独立
    ///   - 同一 chunk 的多个结构实例可串行生成（顺序无影响）
    /// </summary>
    public interface IStructureGenerator
    {
        /// <summary>此生成器对应的结构类型。</summary>
        StructureType Type { get; }

        /// <summary>
        /// 生成结构在当前 chunk 内的 slice。
        ///
        /// 实现步骤:
        ///   1. instance.Bounds.GetChunkIntersection(ctx.ChunkData.Bounds, out ...)
        ///      获取需要生成的局部坐标范围
        ///   2. 若无交集 → 直接返回（正常情况：结构跨多个 chunk）
        ///   3. 遍历局部坐标范围，根据 instance.Seed 决定每个位置的 block 类型
        ///   4. 通过 ctx.GetBlock(lx, ly) 写入 ChunkData
        ///
        /// 参数:
        ///   ctx — 当前 chunk 的生成上下文（提供 block 读写 + 坐标转换）
        ///   instance — 待生成的结构实例（含 type, bounds, seed, instanceIndex）
        /// </summary>
        void Generate(ref ChunkGenerationContext ctx, StructureInstance instance);
    }
}
