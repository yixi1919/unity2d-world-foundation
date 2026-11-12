using System;
using System.Collections.Generic;
using RandomMap.Core;

namespace RandomMap.Generation
{
    /// <summary>
    /// 世界生成流水线 — Chunk 生成的总调度器。
    ///
    /// 职责:
    ///   - 管理 IGenerationPass 列表（按 Order 排序）
    ///   - 管理生成队列（Queue&lt;GenerationJob&gt;）
    ///   - 调度同步/异步生成
    ///   - 处理 Pass 失败和重试
    ///   - 将完成的 ChunkData 插入 WorldData
    ///
    /// 使用方式:
    ///
    ///   1. 同步生成（初始世界/编辑器工具）:
    ///      pipeline.GenerateSync(chunkCoord);
    ///
    ///   2. 协程异步生成（运行时流式加载）:
    ///      pipeline.RequestChunk(chunkCoord);
    ///      yield return pipeline.GenerateNextBatch();
    ///
    ///   3. 多线程生成（未来）:
    ///      pipeline.RequestChunk(chunkCoord);
    ///      pipeline.GenerateParallel();
    ///
    /// 线程安全:
    ///   - RequestChunk: 可从任意线程调用（锁保护队列）
    ///   - GenerateNextBatch: 从主线程调用（负责插入 WorldData）
    ///   - 单 Chunk 的 Pass 序列本身可在后台线程执行
    /// </summary>
    public class GenerationPipeline
    {
        // ───────────────────────────────
        //  配置
        // ───────────────────────────────

        readonly WorldSettings settings;
        readonly WorldData world;
        readonly WorldSeed worldSeed;
        readonly int maxConcurrentJobs;

        /// <summary>世界配置。</summary>
        public WorldSettings Settings => settings;

        /// <summary>目标世界。</summary>
        public WorldData World => world;

        /// <summary>世界种子。</summary>
        public WorldSeed WorldSeed => worldSeed;

        // ───────────────────────────────
        //  Pass 注册
        // ───────────────────────────────

        /// <summary>已注册的 Pass 列表（按 Order 排序）。</summary>
        readonly List<IGenerationPass> passes = new();

        /// <summary>Pass 总数。</summary>
        public int PassCount => passes.Count;

        /// <summary>获取已注册的 Pass（只读）。</summary>
        public IReadOnlyList<IGenerationPass> Passes => passes;

        // ───────────────────────────────
        //  队列
        // ───────────────────────────────

        /// <summary>待生成的 Chunk 队列。</summary>
        readonly Queue<GenerationJob> pendingJobs = new();

        /// <summary>正在生成的任务。</summary>
        readonly HashSet<GenerationJob> activeJobs = new();

        /// <summary>已完成的任务缓存（供 PollResults 消费）。</summary>
        readonly Queue<GenerationJob> completedJobs = new();

        /// <summary>pendingJobs 中的 Chunk 坐标集合（O(1) 去重）。</summary>
        readonly HashSet<ChunkCoordinate> pendingChunkSet = new();

        /// <summary>activeJobs 中的 Chunk 坐标集合（O(1) 去重）。</summary>
        readonly HashSet<ChunkCoordinate> activeChunkSet = new();

        readonly object queueLock = new();

        // ───────────────────────────────
        //  事件
        // ───────────────────────────────

        /// <summary>Chunk 生成完成并已插入 WorldData。</summary>
        public event Action<GenerationJob> OnChunkGenerated;

        /// <summary>Chunk 生成失败。</summary>
        public event Action<GenerationJob> OnChunkFailed;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public GenerationPipeline(WorldSettings settings, WorldData world, WorldSeed worldSeed)
        {
            this.settings  = settings ?? throw new ArgumentNullException(nameof(settings));
            this.world     = world ?? throw new ArgumentNullException(nameof(world));
            this.worldSeed = worldSeed;
            this.maxConcurrentJobs = 4; // 默认最大并发
        }

        // ═══════════════════════════════════════
        //  Pass 管理
        // ═══════════════════════════════════════

        /// <summary>
        /// 注册一个生成 Pass。
        /// Pass 按 Order 自动排序。
        /// 在开始生成之前调用（注册所有 Pass）。
        /// </summary>
        public void RegisterPass(IGenerationPass pass)
        {
            if (pass == null) throw new ArgumentNullException(nameof(pass));

            // 检查重复 PassId
            foreach (var p in passes)
            {
                if (p.PassId == pass.PassId)
                    throw new ArgumentException(
                        $"PassId={pass.PassId} 已注册 ({p.Name})。" +
                        "每个 Pass 须有唯一 PassId。");
            }

            passes.Add(pass);

            // 按 Order 排序（稳定排序以保持同 Order 的注册顺序）
            passes.Sort((a, b) => a.Order.CompareTo(b.Order));
        }

        /// <summary>移除所有已注册的 Pass。</summary>
        public void ClearPasses() => passes.Clear();

        // ═══════════════════════════════════════
        //  Chunk 请求
        // ═══════════════════════════════════════

        /// <summary>
        /// 请求生成一个 Chunk。
        /// 如果 Chunk 已在队列或正生成中，忽略。
        /// 线程安全。O(1) 去重。
        /// </summary>
        public GenerationJob RequestChunk(ChunkCoordinate chunk)
        {
            lock (queueLock)
            {
                // O(1) 去重检查
                if (pendingChunkSet.Contains(chunk) || activeChunkSet.Contains(chunk))
                    return null;

                // 检查是否已在 WorldData 中（已生成完成）
                if (world.IsChunkLoaded(chunk) || world.TryGetUnloadedChunk(chunk, out _))
                    return null;
            }

            var job = new GenerationJob(chunk, UnityEngine.Time.time);
            lock (queueLock)
            {
                pendingJobs.Enqueue(job);
                pendingChunkSet.Add(chunk);
            }
            return job;
        }

        /// <summary>
        /// 请求生成 Chunk 矩形区域。
        /// </summary>
        public void RequestChunkRect(ChunkCoordinate min, ChunkCoordinate max)
        {
            for (int cy = min.y; cy <= max.y; cy++)
            for (int cx = min.x; cx <= max.x; cx++)
                RequestChunk(new ChunkCoordinate(cx, cy));
        }

        public void CancelPending(ChunkCoordinate chunk)
        {
            lock (queueLock)
            {
                if (!pendingChunkSet.Remove(chunk)) return;
                int count = pendingJobs.Count;
                for (int i = 0; i < count; i++)
                {
                    var job = pendingJobs.Dequeue();
                    if (!job.Chunk.Equals(chunk)) pendingJobs.Enqueue(job);
                }
            }
        }

        /// <summary>待生成 Chunk 数量。</summary>
        public int PendingCount { get { lock (queueLock) return pendingJobs.Count; } }

        /// <summary>正在生成的 Chunk 数量。</summary>
        public int ActiveCount { get { lock (queueLock) return activeJobs.Count; } }

        /// <summary>Pipeline 是否可以接受更多生成请求。</summary>
        public bool CanAcceptMore
        {
            get { lock (queueLock) return activeJobs.Count < maxConcurrentJobs; }
        }

        // ═══════════════════════════════════════
        //  同步生成（Editor / 初始世界）
        // ═══════════════════════════════════════

        /// <summary>
        /// 同步生成单个 Chunk。
        /// 创建 ChunkData → 执行全部 Pass → 插入 WorldData。
        /// 完成后立即返回。错误通过异常抛出。
        /// </summary>
        public ChunkData GenerateSync(ChunkCoordinate chunk)
        {
            if (passes.Count == 0)
                throw new InvalidOperationException(
                    "没有注册任何 IGenerationPass。请先调用 RegisterPass()。");

            // 创建 ChunkData
            var chunkData = new ChunkData(chunk);
            chunkData.State = ChunkState.Generating;

            // 逐个 Pass 执行
            for (int i = 0; i < passes.Count; i++)
            {
                var pass = passes[i];
                var ctx = new ChunkGenerationContext(
                    worldSeed, chunk, settings, chunkData,
                    i, pass.PassId, passes.Count);

                GenerationPassResult result;
                try
                {
                    result = pass.Execute(ref ctx);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"Pass '{pass.Name}' (id={pass.PassId}) 在 Chunk{chunk} 抛出异常: {ex.Message}", ex);
                }

                if (result.IsFailed)
                {
                    throw new InvalidOperationException(
                        $"Pass '{pass.Name}' (id={pass.PassId}) 在 Chunk{chunk} 失败: {result.ErrorMessage}");
                }
                // Skip 是正常情况，继续下一个 Pass
            }

            world.ApplyPlayerEdits(chunkData);
            // 刷新优化标志
            chunkData.RefreshAllFlags();
            chunkData.State = ChunkState.Ready;

            // 插入世界
            world.InsertChunk(chunkData);

            return chunkData;
        }

        /// <summary>
        /// 同步生成矩形区域。
        /// 仅在 Editor / 初始世界加载时使用。
        /// </summary>
        public void GenerateRectSync(ChunkCoordinate min, ChunkCoordinate max)
        {
            for (int cy = min.y; cy <= max.y; cy++)
            for (int cx = min.x; cx <= max.x; cx++)
                GenerateSync(new ChunkCoordinate(cx, cy));
        }

        // ═══════════════════════════════════════
        //  协程式异步生成（运行时流式）
        // ═══════════════════════════════════════

        /// <summary>
        /// 生成队列中的下一个 Chunk，并插入 WorldData。
        /// 每帧调用一次以限制 CPU 占用。
        /// 返回 true 表示仍有 pending 任务。
        ///
        /// 典型用法：
        ///   while (pipeline.GenerateNextBatch())
        ///       yield return null;
        /// </summary>
        public bool GenerateNextBatch(int maxPerFrame = 1)
        {
            int processed = 0;

            while (processed < maxPerFrame)
            {
                GenerationJob job;
                lock (queueLock)
                {
                    if (pendingJobs.Count == 0)
                        return false;
                    job = pendingJobs.Dequeue();
                    pendingChunkSet.Remove(job.Chunk);
                    activeJobs.Add(job);
                    activeChunkSet.Add(job.Chunk);
                }

                job.BeginGeneration(UnityEngine.Time.time);

                try
                {
                    var chunkData = new ChunkData(job.Chunk);
                    chunkData.State = ChunkState.Generating;
                    job.ChunkData = chunkData;

                    bool failed = false;
                    string failReason = null;

                    for (int i = 0; i < passes.Count; i++)
                    {
                        var pass = passes[i];
                        job.CurrentPassIndex = i;

                        var ctx = new ChunkGenerationContext(
                            worldSeed, job.Chunk, settings, chunkData,
                            i, pass.PassId, passes.Count);

                        try
                        {
                            var result = pass.Execute(ref ctx);

                            if (result.IsSkip)
                            {
                                job.SkippedPassCount++;
                                continue;
                            }

                            if (result.IsFailed)
                            {
                                failed = true;
                                failReason = result.ErrorMessage;
                                break;
                            }
                        }
                        catch (Exception ex)
                        {
                            failed = true;
                            failReason = $"Pass '{pass.Name}' 异常: {ex.Message}";
                            break;
                        }
                    }

                    if (failed)
                    {
                        job.MarkFailed(failReason, UnityEngine.Time.time);
                        OnChunkFailed?.Invoke(job);
                    }
                    else
                    {
                        world.ApplyPlayerEdits(chunkData);
                        chunkData.RefreshAllFlags();
                        chunkData.State = ChunkState.Ready;
                        job.Complete(UnityEngine.Time.time);

                        world.InsertChunk(chunkData);
                        OnChunkGenerated?.Invoke(job);
                    }
                }
                catch (Exception ex)
                {
                    job.MarkFailed(ex.Message, UnityEngine.Time.time);
                    OnChunkFailed?.Invoke(job);
                }

                lock (queueLock)
                {
                    activeJobs.Remove(job);
                    activeChunkSet.Remove(job.Chunk);
                }

                processed++;
            }

            lock (queueLock)
            {
                return pendingJobs.Count > 0;
            }
        }

        /// <summary>
        /// 重置失败 Chunk 并重新入队（可自动重试）。
        /// 对每个失败 Job，若 RetryCount &lt; MaxRetries，重新入队。
        /// </summary>
        public int RetryFailedJobs()
        {
            int retried = 0;
            lock (queueLock)
            {
                // 收集失败任务
                var failedJobs = new List<GenerationJob>();
                foreach (var job in activeJobs)
                    if (job.IsFailed && job.CanRetry)
                        failedJobs.Add(job);

                foreach (var job in failedJobs)
                {
                    job.Retry(UnityEngine.Time.time);
                    pendingJobs.Enqueue(job);
                    pendingChunkSet.Add(job.Chunk);
                    activeJobs.Remove(job);
                    activeChunkSet.Remove(job.Chunk);
                    retried++;
                }
            }
            return retried;
        }

        // ═══════════════════════════════════════
        //  状态查询
        // ═══════════════════════════════════════

        /// <summary>Pipeline 是否空闲（无 pending、无 active）。</summary>
        public bool IsIdle
        {
            get
            {
                lock (queueLock)
                    return pendingJobs.Count == 0 && activeJobs.Count == 0;
            }
        }

        /// <summary>总任务数（pending + active）。</summary>
        public int TotalJobCount
        {
            get
            {
                lock (queueLock)
                    return pendingJobs.Count + activeJobs.Count;
            }
        }

        // ═══════════════════════════════════════
        //  调试
        // ═══════════════════════════════════════

        public override string ToString()
            => $"Pipeline[{passes.Count}passes, pending={PendingCount}, active={ActiveCount}]";
    }
}
