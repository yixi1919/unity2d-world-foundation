using System;
using System.Collections.Generic;

namespace RandomMap.Core
{
    /// <summary>
    /// 世界主数据容器。
    ///
    /// 持有所有已加载 Chunk，提供 Block 级和 Chunk 级的统一访问接口。
    ///
    /// 运行时状态：
    ///   - chunks:     当前已加载的 Chunk（在 LoadRadius 内）
    ///   - activeChunks: 当前已激活的 Chunk 子集（在 ActiveRadius 内）
    ///   - unloadedChunks: 已卸载但保留数据的 Chunk（未来存盘用）
    ///
    /// 设计要点：
    ///   - 纯数据类，无 UnityEngine 依赖（除 WorldSettings 配置引用）
    ///   - Dictionary&lt;ChunkCoordinate, ChunkData&gt; 存储（稀疏，支持 Streaming）
    ///   - 线程安全考量：读取可并发，写入由外部锁保护
    ///   - 所有查询返回明确结果（TryGet 模式），不抛异常
    ///
    /// 未来扩展：
    ///   - Chunk Streaming（基于玩家位置动态加载/卸载）
    ///   - 保存/加载（遍历 chunks 序列化）
    ///   - 多线程生成（后台线程生成 ChunkData，主线程 InsertChunk）
    /// </summary>
    public class WorldData
    {
        // ───────────────────────────────
        //  配置与边界
        // ───────────────────────────────

        readonly WorldSettings settings;
        readonly WorldBounds bounds;
        readonly Dictionary<BlockCoordinate, BlockData> playerEdits = new();
        readonly Dictionary<ChunkCoordinate, Dictionary<BlockCoordinate, BlockData>> editsByChunk = new();

        public WorldSettings Settings => settings;
        public WorldBounds Bounds     => bounds;
        public IReadOnlyDictionary<BlockCoordinate, BlockData> PlayerEdits => playerEdits;

        public void LoadPlayerEdit(BlockCoordinate position, BlockData block)
        {
            if (!bounds.Contains(position)) return;
            playerEdits[position] = block;
            var chunk = position.Chunk;
            if (!editsByChunk.TryGetValue(chunk, out var edits))
                editsByChunk[chunk] = edits = new Dictionary<BlockCoordinate, BlockData>();
            edits[position] = block;
        }

        public void ApplyPlayerEdits(ChunkData chunk)
        {
            if (!editsByChunk.TryGetValue(chunk.Position, out var edits)) return;
            foreach (var edit in edits)
                chunk.SetBlockAbsolute(edit.Key, edit.Value);
        }

        // ───────────────────────────────
        //  World-Level 数据
        // ───────────────────────────────

        /// <summary>
        /// 结构清单。StructureReservePass 在世界创建时填充。
        /// null 表示尚未执行结构预留。
        /// 后续只读，线程安全。
        /// </summary>
        public StructureManifest StructureManifest { get; set; }

        /// <summary>
        /// 世界级群系布局。WorldLayoutGenerator 在世界创建时填充。
        /// 定义宏观 biome 区域分布（Terraria 风格大区块）。
        /// null 表示尚未生成布局。
        /// 后续只读，线程安全。
        /// </summary>
        public WorldLayout Layout { get; set; }

        // ───────────────────────────────
        //  Chunk 存储
        // ───────────────────────────────

        /// <summary>
        /// 已加载的 Chunk 字典。
        /// Key: ChunkCoordinate
        /// Value: ChunkData（纯数据，可在后台线程生成后加入）
        /// </summary>
        readonly Dictionary<ChunkCoordinate, ChunkData> chunks;

        /// <summary>
        /// 已卸载但保留数据的 Chunk（未来存盘系统使用）。
        /// Chunk 离开 LoadRadius 后从 chunks 移入此处。
        /// </summary>
        readonly Dictionary<ChunkCoordinate, ChunkData> unloadedChunks;

        /// <summary>
        /// 当前已激活的 Chunk 集合（ActiveRadius 内的子集）。
        /// O(1) 查询某 Chunk 是否激活。
        /// </summary>
        readonly HashSet<ChunkCoordinate> activeChunks;

        // ───────────────────────────────
        //  事件（供渲染器/其他系统订阅）
        // ───────────────────────────────

        /// <summary>Chunk 被加载到世界时触发。</summary>
        public event Action<ChunkData> OnChunkAdded;

        /// <summary>Chunk 从世界移除时触发。</summary>
        public event Action<ChunkData> OnChunkRemoved;

        /// <summary>Block 被修改时触发。</summary>
        public event Action<BlockCoordinate, BlockData, BlockData> OnBlockChanged;
        //                                position    old       new

        /// <summary>Chunk 状态发生变化时触发。</summary>
        public event Action<ChunkCoordinate, ChunkState, ChunkState> OnChunkStateChanged;
        //                                chunk        old        new

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public WorldData(WorldSettings settings)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.bounds   = new WorldBounds(settings);
            this.chunks   = new Dictionary<ChunkCoordinate, ChunkData>(bounds.TotalChunks);
            this.unloadedChunks = new Dictionary<ChunkCoordinate, ChunkData>();
            this.activeChunks   = new HashSet<ChunkCoordinate>();
        }

        /// <summary>使用指定容量构造（预估同时加载的 Chunk 数）。</summary>
        public WorldData(WorldSettings settings, int initialChunkCapacity)
        {
            this.settings = settings ?? throw new ArgumentNullException(nameof(settings));
            this.bounds   = new WorldBounds(settings);
            this.chunks   = new Dictionary<ChunkCoordinate, ChunkData>(initialChunkCapacity);
            this.unloadedChunks = new Dictionary<ChunkCoordinate, ChunkData>();
            this.activeChunks   = new HashSet<ChunkCoordinate>();
        }

        // ───────────────────────────────
        //  Chunk 管理
        // ───────────────────────────────

        /// <summary>检查 Chunk 是否已加载。</summary>
        public bool IsChunkLoaded(ChunkCoordinate pos) => chunks.ContainsKey(pos);

        /// <summary>获取已加载的 Chunk。</summary>
        public bool TryGetChunk(ChunkCoordinate pos, out ChunkData chunk)
            => chunks.TryGetValue(pos, out chunk);

        /// <summary>获取 Chunk，如果不存在返回 null。</summary>
        public ChunkData GetChunkOrNull(ChunkCoordinate pos)
            => chunks.TryGetValue(pos, out var c) ? c : null;

        /// <summary>
        /// 插入已生成的 ChunkData 到世界中。
        /// 如果该位置已有 Chunk，旧 Chunk 会被替换并触发 OnChunkRemoved。
        /// 通常在生成管线完成后调用。
        /// 不自动激活 —— 由 WorldStreamingSystem 显式调用 ActivateChunk。
        /// </summary>
        public void InsertChunk(ChunkData chunk)
        {
            if (chunk == null) throw new ArgumentNullException(nameof(chunk));
            if (!bounds.ContainsChunk(chunk.Position))
                throw new ArgumentOutOfRangeException(
                    $"Chunk {chunk.Position} 超出世界边界 {bounds}");

            // 替换已存在的 Chunk
            if (chunks.TryGetValue(chunk.Position, out var oldChunk))
            {
                activeChunks.Remove(chunk.Position);
                OnChunkRemoved?.Invoke(oldChunk);
            }

            chunks[chunk.Position] = chunk;
            chunk.State = ChunkState.Ready;
            OnChunkAdded?.Invoke(chunk);
        }

        /// <summary>创建空 Chunk（全 Air）并插入。</summary>
        public ChunkData CreateEmptyChunk(ChunkCoordinate pos)
        {
            if (!bounds.ContainsChunk(pos))
                throw new ArgumentOutOfRangeException(
                    $"Chunk {pos} 超出世界边界 {bounds}");

            var chunk = new ChunkData(pos);
            chunk.State = ChunkState.Ready;
            chunk.Flags |= ChunkFlags.IsEmpty;

            if (chunks.TryGetValue(pos, out var oldChunk))
            {
                activeChunks.Remove(pos);
                OnChunkRemoved?.Invoke(oldChunk);
            }

            chunks[pos] = chunk;
            OnChunkAdded?.Invoke(chunk);
            return chunk;
        }

        /// <summary>获取或创建 Chunk（如果不存在则创建全 Air Chunk）。</summary>
        public ChunkData GetOrCreateChunk(ChunkCoordinate pos)
        {
            if (chunks.TryGetValue(pos, out var chunk))
                return chunk;
            return CreateEmptyChunk(pos);
        }

        /// <summary>
        /// 从世界中卸载 Chunk。
        /// 数据从 chunks 移至 unloadedChunks（保留供未来存盘）。
        /// 状态设置为 Unloaded，触发 OnChunkRemoved + OnChunkStateChanged 事件。
        /// </summary>
        public bool UnloadChunk(ChunkCoordinate pos)
        {
            if (!chunks.TryGetValue(pos, out var chunk))
                return false;

            ChunkState oldState = chunk.State;

            // 如果激活中，先从激活集合移除
            activeChunks.Remove(pos);

            // 设置过渡状态
            chunk.State = ChunkState.Unloading;

            // 从加载字典移到卸载字典
            chunks.Remove(pos);
            unloadedChunks[pos] = chunk;
            while(unloadedChunks.Count>System.Math.Max(0,UnloadedCacheLimit))
            {
                using var entries=unloadedChunks.GetEnumerator();
                entries.MoveNext();var discard=entries.Current.Key;
                unloadedChunks.Remove(discard);
            }

            chunk.State = ChunkState.Unloaded;

            OnChunkStateChanged?.Invoke(pos, oldState, ChunkState.Unloaded);
            OnChunkRemoved?.Invoke(chunk);
            return true;
        }

        // ───────────────────────────────
        //  Chunk 状态管理（供 WorldStreamingSystem）
        // ───────────────────────────────

        /// <summary>
        /// 设置 Chunk 状态。验证转换合法性，更新 activeChunks 集合，触发事件。
        /// 非法转换在 Editor 下输出 warning 并返回 false。
        /// </summary>
        public bool SetChunkState(ChunkCoordinate pos, ChunkState newState)
        {
            if (!chunks.TryGetValue(pos, out var chunk))
                return false;

            ChunkState oldState = chunk.State;

            if (!ChunkStateValidator.IsValidTransition(oldState, newState))
            {
                ChunkStateValidator.AssertValid(oldState, newState, pos);
                return false;
            }

            chunk.State = newState;

            // 维护 activeChunks 集合
            if (newState == ChunkState.Active)
                activeChunks.Add(pos);
            else if (oldState == ChunkState.Active)
                activeChunks.Remove(pos);

            OnChunkStateChanged?.Invoke(pos, oldState, newState);
            return true;
        }

        /// <summary>激活 Chunk（Ready/Dirty → Active）。</summary>
        public bool ActivateChunk(ChunkCoordinate pos)
            => SetChunkState(pos, ChunkState.Active);

        /// <summary>停用 Chunk（Active → Ready）。</summary>
        public bool DeactivateChunk(ChunkCoordinate pos)
            => SetChunkState(pos, ChunkState.Ready);

        /// <summary>Chunk 是否处于激活状态。</summary>
        public bool IsChunkActive(ChunkCoordinate pos) => activeChunks.Contains(pos);

        /// <summary>当前激活的 Chunk 数量。</summary>
        public int ActiveChunkCount => activeChunks.Count;

        /// <summary>获取已卸载的 ChunkData（供存盘系统），不将其重新激活。</summary>
        /// <summary>Bounded generated-data cache. Player edits live independently and are reapplied on regeneration.</summary>
        public int UnloadedCacheLimit { get; set; } = 256;
        public bool TryGetUnloadedChunk(ChunkCoordinate pos, out ChunkData chunk)
            => unloadedChunks.TryGetValue(pos, out chunk);

        /// <summary>恢复之前卸载的原始区块，保留玩家对其方块的修改。</summary>
        public bool RestoreUnloadedChunk(ChunkCoordinate pos)
        {
            if (chunks.ContainsKey(pos) || !unloadedChunks.TryGetValue(pos, out var chunk))
                return false;
            unloadedChunks.Remove(pos);
            chunk.State = ChunkState.Ready;
            chunks.Add(pos, chunk);
            OnChunkAdded?.Invoke(chunk);
            return true;
        }

        /// <summary>获取当前已加载 Chunk 数量。</summary>
        public int LoadedChunkCount => chunks.Count;

        // ───────────────────────────────
        //  Block 访问（通过 BlockCoordinate）
        // ───────────────────────────────

        /// <summary>安全获取 Block。如果 Chunk 未加载，返回 false。</summary>
        public bool TryGetBlock(BlockCoordinate pos, out BlockData block)
        {
            if (!bounds.Contains(pos))
            {
                block = default;
                return false;
            }

            pos.Decompose(out var chunkPos, out int localX, out int localY);

            if (!chunks.TryGetValue(chunkPos, out var chunk))
            {
                block = default;
                return false;
            }

            block = chunk.GetBlock(localX, localY);
            return true;
        }

        /// <summary>获取 Block 引用（需要先确保 Chunk 加载）。</summary>
        public ref BlockData GetBlockRef(BlockCoordinate pos)
        {
            pos.Decompose(out var chunkPos, out int localX, out int localY);
            return ref chunks[chunkPos].GetBlock(localX, localY);
        }

        /// <summary>
        /// 设置 Block 数据。
        /// 如果 Chunk 未加载，自动创建空 Chunk。
        /// 触发 OnBlockChanged 事件。
        /// </summary>
        public void SetBlock(BlockCoordinate pos, BlockData block)
        {
            if (!bounds.Contains(pos))
                throw new ArgumentOutOfRangeException(
                    $"Block {pos} 超出世界边界");

            pos.Decompose(out var chunkPos, out int localX, out int localY);
            var chunk = GetOrCreateChunk(chunkPos);

            BlockData oldBlock = chunk.GetBlock(localX, localY);
            chunk.SetBlock(localX, localY, block);
            LoadPlayerEdit(pos, block);
            OnBlockChanged?.Invoke(pos, oldBlock, block);
        }

        /// <summary>设置 Block（不触发事件，用于批量生成）。</summary>
        public void SetBlockSilent(BlockCoordinate pos, BlockData block)
        {
            if (!bounds.Contains(pos))
                throw new ArgumentOutOfRangeException(
                    $"Block {pos} 超出世界边界");

            pos.Decompose(out var chunkPos, out int localX, out int localY);
            var chunk = GetOrCreateChunk(chunkPos);
            chunk.Blocks[localX, localY] = block;
        }

        // ───────────────────────────────
        //  批量操作
        // ───────────────────────────────

        /// <summary>检查矩形区域内所有 Block 是否都存在（Chunk 已加载）。</summary>
        public bool IsRegionLoaded(BlockCoordinate min, BlockCoordinate max)
        {
            var minChunk = min.Chunk;
            var maxChunk = max.Chunk;

            for (int cy = minChunk.y; cy <= maxChunk.y; cy++)
                for (int cx = minChunk.x; cx <= maxChunk.x; cx++)
                    if (!chunks.ContainsKey(new ChunkCoordinate(cx, cy)))
                        return false;
            return true;
        }

        /// <summary>获取所有已加载 Chunk 的枚举。</summary>
        public IEnumerable<ChunkData> LoadedChunks
        {
            get
            {
                foreach (var kv in chunks)
                    yield return kv.Value;
            }
        }

        /// <summary>获取所有已卸载 Chunk 的枚举（存盘用）。</summary>
        public IEnumerable<ChunkData> UnloadedChunks
        {
            get
            {
                foreach (var kv in unloadedChunks)
                    yield return kv.Value;
            }
        }

        // ───────────────────────────────
        //  遍历
        // ───────────────────────────────

        /// <summary>对所有已加载 Chunk 执行操作。</summary>
        public void ForEachChunk(Action<ChunkData> action)
        {
            foreach (var kv in chunks)
                action(kv.Value);
        }

        /// <summary>对所有已加载 Chunk 中所有 Block 执行操作。</summary>
        public void ForEachBlock(Action<BlockCoordinate, BlockData> action)
        {
            foreach (var kv in chunks)
            {
                var chunk = kv.Value;
                var raw = chunk.Blocks.Raw;
                for (int i = 0; i < raw.Length; i++)
                {
                    int localX = i % chunk.Bounds.SizeX;
                    int localY = i / chunk.Bounds.SizeX;
                    var blockPos = chunk.Bounds.LocalToBlock(localX, localY);
                    action(blockPos, raw[i]);
                }
            }
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override string ToString()
            => $"WorldData[Chunks: {chunks.Count}/{bounds.TotalChunks}] [{settings.name}]";
    }
}
