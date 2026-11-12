using System;

namespace RandomMap.Core
{
    /// <summary>
    /// 单个 Chunk 的数据容器。
    ///
    /// 持有此 Chunk 内所有 BlockData 的 2D 网格，以及 Chunk 级别的元数据。
    ///
    /// 设计要点：
    ///   - 纯数据类，不继承 MonoBehaviour（可跨线程创建/修改）。
    ///   - FastGrid2D&lt;BlockData&gt; 提供 ref 访问，零拷贝修改 Block。
    ///   - Flags 字段支持流式优化（跳过空 Chunk 渲染等）。
    ///   - State 字段跟踪生命周期，供生成管线和渲染器使用。
    /// </summary>
    public class ChunkData
    {
        // ───────────────────────────────
        //  核心数据
        // ───────────────────────────────

        /// <summary>此 Chunk 的坐标。</summary>
        public readonly ChunkCoordinate Position;

        /// <summary>此 Chunk 在世界中的边界。</summary>
        public readonly ChunkBounds Bounds;

        /// <summary>Block 数据网格 [ChunkSizeX × ChunkSizeY]。</summary>
        public readonly FastGrid2D<BlockData> Blocks;

        /// <summary>
        /// 地表缓存。SurfacePass 填充，后续 Pass（GrassPass/TreePass/SpawnPass）读取。
        /// null 表示尚未执行 SurfacePass。
        /// </summary>
        public ChunkSurfaceData SurfaceData { get; set; }

        /// <summary>
        /// 群系缓存。BiomePass 填充，后续 Pass（GrassPass/TreePass/SpawnPass）读取。
        /// null 表示尚未执行 BiomePass。
        /// </summary>
        public ChunkBiomeData BiomeData { get; set; }

        // ───────────────────────────────
        //  状态与标志
        // ───────────────────────────────

        /// <summary>Chunk 生命周期状态。</summary>
        public ChunkState State;

        /// <summary>Chunk 标志位。</summary>
        public ChunkFlags Flags;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public ChunkData(ChunkCoordinate position)
        {
            var ws = WorldSettings.Instance;
            Position = position;
            Bounds   = new ChunkBounds(position, ws);
            Blocks   = new FastGrid2D<BlockData>(ws.ChunkSizeX, ws.ChunkSizeY);
            State    = ChunkState.Invalid;
            Flags    = ChunkFlags.NeedsMeshRebuild;
        }

        /// <summary>
        /// 使用预填充的 BlockData 数组构造（用于多线程生成管线）。
        /// 调用方负责确保 array 长度 == ChunkSizeX * ChunkSizeY。
        /// </summary>
        public ChunkData(ChunkCoordinate position, BlockData[] prebuiltBlocks)
        {
            var ws = WorldSettings.Instance;
            Position = position;
            Bounds   = new ChunkBounds(position, ws);
            Blocks   = new FastGrid2D<BlockData>(ws.ChunkSizeX, ws.ChunkSizeY, prebuiltBlocks);
            State    = ChunkState.Ready;
            Flags    = ChunkFlags.NeedsMeshRebuild;
        }

        // ───────────────────────────────
        //  Block 访问（通过局部坐标）
        // ───────────────────────────────

        /// <summary>获取 Block 的 ref 引用（可原地修改字段）。</summary>
        public ref BlockData GetBlock(int localX, int localY) => ref Blocks[localX, localY];

        /// <summary>设置 Block 数据并标记 Dirty。</summary>
        public void SetBlock(int localX, int localY, BlockData block)
        {
            Blocks[localX, localY] = block;
            MarkDirty();
        }

        /// <summary>安全获取，越界返回 Air。</summary>
        public BlockData GetBlockSafe(int localX, int localY)
        {
            return Blocks.GetSafe(localX, localY);
        }

        // ───────────────────────────────
        //  Block 访问（通过绝对 BlockCoordinate）
        // ───────────────────────────────

        /// <summary>通过绝对坐标获取 Block 的 ref 引用。</summary>
        public ref BlockData GetBlockAbsolute(BlockCoordinate block)
        {
            int lx = block.x - Bounds.BlockMinX;
            int ly = block.y - Bounds.BlockMinY;
            return ref Blocks[lx, ly];
        }

        /// <summary>通过绝对坐标设置 Block。</summary>
        public void SetBlockAbsolute(BlockCoordinate block, BlockData data)
        {
            int lx = block.x - Bounds.BlockMinX;
            int ly = block.y - Bounds.BlockMinY;
            Blocks[lx, ly] = data;
            MarkDirty();
        }

        // ───────────────────────────────
        //  标志操作
        // ───────────────────────────────

        /// <summary>标记为已修改（需要重新渲染和保存）。</summary>
        public void MarkDirty()
        {
            Flags |= ChunkFlags.NeedsSave | ChunkFlags.NeedsMeshRebuild;
            if (State == ChunkState.Active || State == ChunkState.Ready)
                State = ChunkState.Dirty;
        }

        public bool HasFlag(ChunkFlags flag) => (Flags & flag) != 0;
        public void SetFlag(ChunkFlags flag)   => Flags |= flag;
        public void ClearFlag(ChunkFlags flag) => Flags &= ~flag;

        // ───────────────────────────────
        //  快查（无分配）
        // ───────────────────────────────

        /// <summary>遍历所有 Block 并检查是否全为 Air（更新 IsEmpty 标志）。</summary>
        public void RefreshEmptyFlag()
        {
            var raw = Blocks.Raw;
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i].typeId != 0 || raw[i].wallId != 0)
                {
                    Flags &= ~ChunkFlags.IsEmpty;
                    return;
                }
            }
            Flags |= ChunkFlags.IsEmpty;
        }

        /// <summary>遍历所有 Block 并检查是否所有 typeId 相同（更新 IsUniform 标志）。</summary>
        public void RefreshUniformFlag()
        {
            var raw = Blocks.Raw;
            if (raw.Length == 0) return;

            ushort firstType = raw[0].typeId;
            for (int i = 1; i < raw.Length; i++)
            {
                if (raw[i].typeId != firstType)
                {
                    Flags &= ~ChunkFlags.IsUniform;
                    return;
                }
            }
            Flags |= ChunkFlags.IsUniform;
        }

        /// <summary>检查是否包含液体（更新 HasLiquid 标志）。</summary>
        public void RefreshLiquidFlag()
        {
            var raw = Blocks.Raw;
            for (int i = 0; i < raw.Length; i++)
            {
                if (raw[i].liquidId != 0)
                {
                    Flags |= ChunkFlags.HasLiquid;
                    return;
                }
            }
            Flags &= ~ChunkFlags.HasLiquid;
        }

        /// <summary>一次性刷新所有优化标志。</summary>
        public void RefreshAllFlags()
        {
            bool empty   = true;
            bool uniform = true;
            bool liquid  = false;

            var raw = Blocks.Raw;
            if (raw.Length > 0)
            {
                ushort firstType = raw[0].typeId;
                for (int i = 0; i < raw.Length; i++)
                {
                    if (raw[i].typeId != 0 || raw[i].wallId != 0)
                        empty = false;
                    if (raw[i].typeId != firstType)
                        uniform = false;
                    if (raw[i].liquidId != 0)
                        liquid = true;

                    // 早期退出：全部条件已确定
                    if (!empty && !uniform && liquid)
                        break;
                }
            }

            if (empty)   Flags |= ChunkFlags.IsEmpty;   else Flags &= ~ChunkFlags.IsEmpty;
            if (uniform) Flags |= ChunkFlags.IsUniform; else Flags &= ~ChunkFlags.IsUniform;
            if (liquid)  Flags |= ChunkFlags.HasLiquid; else Flags &= ~ChunkFlags.HasLiquid;
        }

        // ───────────────────────────────
        //  序列化
        // ───────────────────────────────

        public override string ToString()
            => $"ChunkData({Position}) [{State}] [{Flags}]";
    }
}
