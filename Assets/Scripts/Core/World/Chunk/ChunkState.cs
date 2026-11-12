namespace RandomMap.Core
{
    /// <summary>
    /// Chunk 生命周期状态。
    ///
    /// 状态转换:
    ///   Invalid   → Generating   (generation requested)
    ///   Generating → Ready       (all passes completed)
    ///   Generating → Failed      (pass failed, retries exhausted)
    ///   Failed    → Generating   (manual retry)
    ///   Ready     → Active       (player entered ActiveRadius)
    ///   Active    → Ready        (player left ActiveRadius, still in LoadRadius)
    ///   Ready     → Dirty        (block modified by gameplay)
    ///   Dirty     → Ready        (re-render complete)
    ///   Ready     → Unloading    (player left LoadRadius)
    ///   Active    → Unloading    (player left LoadRadius, implicit deactivation)
    ///   Dirty     → Unloading    (player left LoadRadius, saves first)
    ///   Unloading → Unloaded     (unload complete, data preserved or discarded)
    ///   Unloaded  → Generating   (chunk re-enters LoadRadius, regeneration)
    /// </summary>
    public enum ChunkState : byte
    {
        /// <summary>不存在或未被初始化。</summary>
        Invalid = 0,

        /// <summary>正在后台生成数据。</summary>
        Generating = 1,

        /// <summary>数据已就绪，等待渲染器拾取。</summary>
        Ready = 2,

        /// <summary>渲染器已挂载，正常运行中。</summary>
        Active = 3,

        /// <summary>数据已修改，需要重新渲染/保存。</summary>
        Dirty = 4,

        /// <summary>正在从内存中卸载。</summary>
        Unloading = 5,

        /// <summary>已卸载，ChunkData 可选保留用于存盘。重新进入 LoadRadius 时从 Generating 重新开始。</summary>
        Unloaded = 6,

        /// <summary>生成失败且无法恢复。Chunk 不包含有效数据。</summary>
        Failed = 7,
    }
}
