using System;

namespace RandomMap.Core
{
    /// <summary>
    /// Block 实例级标志。
    ///
    /// 存储每个 Block 的运行时状态。类型固有属性（如 IsSolid）通过 WorldDatabase
    /// 从 BlockType 查表获取，不存储在此处。
    ///
    /// 使用 Flags byte 以节省内存。
    /// </summary>
    [Flags]
    public enum BlockFlags : byte
    {
        None = 0,

        /// <summary>由玩家放置（非自然生成）。影响掉落和拆除行为。</summary>
        PlayerPlaced = 1 << 0,

        /// <summary>已损坏 / 需要更新视觉。</summary>
        Damaged      = 1 << 1,

        /// <summary>可见（用于遮挡剔除优化，例如被完全包围的方块标记为不可见）。</summary>
        Visible      = 1 << 2,

        // bits 3-7 预留:
        //   bit 3: 通电状态 (Powered)
        //   bit 4: 激活状态 (Activated)
        //   bit 5: 被液体覆盖 (Submerged)
        //   bit 6: 根部 (Rooted — 植物根部附着)
        //   bit 7: 保留
    }
}
