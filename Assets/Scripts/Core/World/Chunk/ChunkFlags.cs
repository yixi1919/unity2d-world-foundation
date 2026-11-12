using System;

namespace RandomMap.Core
{
    /// <summary>
    /// Chunk 级标志。用于优化：跳过空 Chunk 的渲染、标记需要保存的 Chunk 等。
    /// </summary>
    [Flags]
    public enum ChunkFlags : byte
    {
        None = 0,

        /// <summary>Chunk 数据已更改，需要序列化保存。</summary>
        NeedsSave       = 1 << 0,

        /// <summary>需要重建渲染 Mesh。</summary>
        NeedsMeshRebuild = 1 << 1,

        /// <summary>包含液体（触发液体模拟）。</summary>
        HasLiquid       = 1 << 2,

        /// <summary>完全由 Air 组成（跳过渲染和碰撞）。</summary>
        IsEmpty         = 1 << 3,

        /// <summary>所有 Block 类型相同（渲染优化：可用单一大 Mesh）。</summary>
        IsUniform       = 1 << 4,

        // bits 5-7 预留
    }
}
