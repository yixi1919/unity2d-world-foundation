namespace RandomMap.Generation
{
    /// <summary>
    /// Chunk 生成阶段。
    ///
    /// 与 ChunkState（数据生命周期）的关系：
    ///   GenerationStage.Queued/Generating → ChunkState.Generating
    ///   GenerationStage.Ready              → ChunkState.Ready   (插入 WorldData 后)
    ///   GenerationStage.Failed             → ChunkState.Invalid  (需重试或跳过)
    /// </summary>
    public enum GenerationStage : byte
    {
        /// <summary>未创建或已被清理。</summary>
        Invalid = 0,

        /// <summary>已进入生成队列，等待工作线程拾取。</summary>
        Queued = 1,

        /// <summary>正在执行 Pass 序列。</summary>
        Generating = 2,

        /// <summary>所有 Pass 完成，数据就绪。</summary>
        Ready = 3,

        /// <summary>生成失败（可重试或放弃）。</summary>
        Failed = 4,
    }
}
