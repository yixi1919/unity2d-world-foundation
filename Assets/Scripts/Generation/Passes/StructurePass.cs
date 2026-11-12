using RandomMap.Core;

namespace RandomMap.Generation.Passes
{
    // ═══════════════════════════════════════
    //  StructurePass
    // ═══════════════════════════════════════

    /// <summary>
    /// 结构生成 Pass — 将 StructureManifest 中与此 Chunk 相交的结构实例写入 Block。
    ///
    /// 执行时机：Order=400（Terrain/Cave/Ore/Surface/Grass 之后）。
    ///
    /// 职责：
    ///   1. 查询 StructureManifest.GetForChunk(ctx.Chunk) 获取相交结构
    ///   2. 若无相交结构 → 直接返回 Ok（快速路径，大多数 chunk 无结构）
    ///   3. 对每个结构实例调用 IStructureGenerator.Generate(ref ctx, instance)
    ///   4. 生成器负责只写当前 chunk 范围内的 block
    ///
    /// 为什么 Order=400：
    ///   - TerrainPass(10) 先生成基础地形
    ///   - CavePass(100) 再挖洞
    ///   - GrassPass(350) 放置地表 block
    ///   - StructurePass(400) 最后放置结构（覆盖所有之前的 block）
    ///   这样结构可以挖入山体（覆盖 Stone），也可以建在地表（覆盖 Grass）。
    ///
    /// 为什么是 readonly struct：
    ///   - 唯一字段是 StructureManifest 引用（class，只读）
    ///   - struct 装箱开销在 Pipeline 构建时（一次性），不在热路径
    ///
    /// Chunk 边界处理：
    ///   结构可能跨越多个 chunk。StructurePass 在每个 chunk 中独立运行。
    ///   IStructureGenerator.Generate 通过 GetChunkIntersection 确定
    ///   本 chunk 负责结构中的哪一部分。相邻 chunk 使用相同的 instance.Seed，
    ///   因此边界处 block 一致（deterministic）。
    ///
    /// 线程安全：
    ///   - StructureManifest 只读
    ///   - ctx 只在当前 chunk 内写入
    ///   - generator 无共享状态
    ///   - 不同 chunk 可并行执行 StructurePass
    /// </summary>
    public readonly struct StructurePass : IGenerationPass
    {
        // ───────────────────────────────
        //  不可变状态
        // ───────────────────────────────

        /// <summary>世界结构清单（只读，线程安全）。</summary>
        readonly StructureManifest manifest;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public StructurePass(StructureManifest manifest)
        {
            this.manifest = manifest;
        }

        // ═══════════════════════════════════════
        //  IGenerationPass
        // ═══════════════════════════════════════

        public string Name   => "Structure";
        public uint   PassId => GenerationPassSeed.Structure;
        public int    Order  => 400;

        /// <summary>
        /// 执行结构生成。零分配（若 chunk 无结构）。
        /// </summary>
        public GenerationPassResult Execute(ref ChunkGenerationContext ctx)
        {
            if (manifest == null)
                return GenerationPassResult.Ok;

            // ── 快速路径：无结构相交的 chunk 直接跳过 ──
            int count = manifest.CountForChunk(ctx.Chunk);
            if (count == 0)
                return GenerationPassResult.Ok;

            var structures = manifest.GetForChunk(ctx.Chunk);
            for (int i = 0; i < structures.Count; i++)
            {
                var instance = structures[i];
                var generator = instance.Template != null
                    ? new RandomMap.Generation.Structure.Generators.TemplateStructureGenerator(null)
                    : StructureRegistry.GetGenerator(instance.Type);
                generator.Generate(ref ctx, instance);
            }

            return GenerationPassResult.Ok;
        }

        public override readonly string ToString()
            => $"StructurePass(manifest={manifest?.TotalCount ?? 0} structures)";
    }
}
