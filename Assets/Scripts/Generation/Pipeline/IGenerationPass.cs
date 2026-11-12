namespace RandomMap.Generation
{
    /// <summary>
    /// 生成 Pass 接口。
    ///
    /// 每个 IGenerationPass 代表世界生成流程中的一步（地形/洞穴/矿石/装饰...）。
    ///
    /// Pass 执行约定：
    ///   - Execute 原地修改 ctx.ChunkData.Blocks（不返回新数据）
    ///   - 所有随机通过 ctx 提供的工具获取（保证确定性）
    ///   - 成功返回 GenerationPassResult.Ok
    ///   - 可恢复错误返回 GenerationPassResult.Fail（触发重试）
    ///   - 条件跳过返回 GenerationPassResult.Skip（Chunk 已全部为 Air 时跳过装饰等）
    ///
    /// 实现可以是 class 或 struct。struct 实现存入 List&lt;IGenerationPass&gt; 时会产生装箱，
    /// 但这是一次性开销（Pipeline 构建时），不在热路径上。
    ///
    /// Pass 应设计为无共享状态：
    ///   - 所有可变状态在 ctx 中
    ///   - 多个线程可同时执行同一 Pass 的不同 Chunk
    /// </summary>
    public interface IGenerationPass
    {
        /// <summary>Pass 名称（用于调试和日志）。</summary>
        string Name { get; }

        /// <summary>
        /// Pass 标识 ID。对应 GenerationPassSeed 中的常量。
        /// 用于从 world seed + chunk 派生此 pass 的确定性随机。
        /// </summary>
        uint PassId { get; }

        /// <summary>
        /// 执行顺序。Pipeline 按 Order 升序执行。
        /// 同 Order 的 Pass 顺序未定义（未来可用于并行化）。
        ///
        /// 推荐范围：
        ///   0-9:    基础地形
        ///   10-19:  生物群系/气候
        ///   20-29:  洞穴/地下结构
        ///   30-39:  矿脉/资源
        ///   40-49:  液体
        ///   50-59:  大型结构
        ///   60-69:  装饰/细节
        ///   70-79:  后处理/光照
        /// </summary>
        int Order { get; }

        /// <summary>
        /// 执行此 Pass。
        ///
        /// 参数:
        ///   ctx — 包含 ChunkData、WorldSeed、坐标、工具方法的上下文。
        ///
        /// 返回:
        ///   Ok:     Pass 成功完成，修改了 ChunkData
        ///   Fail:   Pass 执行失败（附带错误信息），Chunk 标记为 Failed 可重试
        ///   Skip:   Pass 选择跳过（如装饰 Pass 跳过全 Air Chunk）
        /// </summary>
        GenerationPassResult Execute(ref ChunkGenerationContext ctx);
    }
}
