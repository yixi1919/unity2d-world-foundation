using System;
using RandomMap.Core;

namespace RandomMap.Generation
{
    /// <summary>
    /// Chunk 生成任务。
    ///
    /// 封装一个 Chunk 的生成生命周期，被 Pipeline 管理和调度。
    ///
    /// 状态流转：
    ///   Queued → Generating → Ready
    ///                       → Failed → Queued (retry)
    ///
    /// 线程安全：
    ///   - Stage/PassIndex/ErrorMessage 的修改需由 Pipeline 控制
    ///   - ChunkData 仅在 Generating 阶段由单个工作线程访问
    /// </summary>
    public class GenerationJob
    {
        // ───────────────────────────────
        //  标识
        // ───────────────────────────────

        /// <summary>唯一 ID（用于跟踪）。</summary>
        public readonly int JobId;

        /// <summary>目标 Chunk 坐标。</summary>
        public readonly ChunkCoordinate Chunk;

        // ───────────────────────────────
        //  状态
        // ───────────────────────────────

        /// <summary>当前生成阶段。</summary>
        public GenerationStage Stage { get; internal set; }

        /// <summary>当前正在执行的 Pass 索引（-1 表示未开始）。</summary>
        public int CurrentPassIndex { get; internal set; }

        /// <summary>已跳过的 Pass 数量。</summary>
        public int SkippedPassCount { get; internal set; }

        /// <summary>失败信息（仅 Stage=Failed 时有效）。</summary>
        public string ErrorMessage { get; internal set; }

        /// <summary>请求重试次数。</summary>
        public int RetryCount { get; internal set; }

        /// <summary>最大重试次数。</summary>
        public const int MaxRetries = 3;

        // ───────────────────────────────
        //  时间
        // ───────────────────────────────

        /// <summary>创建时间戳。</summary>
        public float CreatedTime { get; internal set; }

        /// <summary>开始生成时间戳。</summary>
        public float StartedTime { get; internal set; }

        /// <summary>完成时间戳。</summary>
        public float CompletedTime { get; internal set; }

        /// <summary>总耗时（秒），仅 Ready 后有效。</summary>
        public float Duration => CompletedTime - StartedTime;

        // ───────────────────────────────
        //  数据
        // ───────────────────────────────

        /// <summary>生成的 ChunkData（Generating 及之后阶段有效）。</summary>
        public ChunkData ChunkData { get; internal set; }

        // ───────────────────────────────
        //  查询
        // ───────────────────────────────

        public bool IsFinished  => Stage == GenerationStage.Ready;
        public bool IsFailed    => Stage == GenerationStage.Failed;
        public bool IsQueued    => Stage == GenerationStage.Queued;
        public bool IsGenerating => Stage == GenerationStage.Generating;
        public bool CanRetry    => IsFailed && RetryCount < MaxRetries;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        static int nextJobId;

        public GenerationJob(ChunkCoordinate chunk, float time)
        {
            JobId           = System.Threading.Interlocked.Increment(ref nextJobId);
            Chunk           = chunk;
            Stage           = GenerationStage.Queued;
            CurrentPassIndex = -1;
            SkippedPassCount = 0;
            ErrorMessage    = null;
            RetryCount      = 0;
            CreatedTime     = time;
            StartedTime     = 0f;
            CompletedTime   = 0f;
            ChunkData       = null;
        }

        // ───────────────────────────────
        //  内部方法（由 Pipeline 调用）
        // ───────────────────────────────

        internal void BeginGeneration(float time)
        {
            Stage       = GenerationStage.Generating;
            StartedTime = time;
        }

        internal void Complete(float time)
        {
            Stage         = GenerationStage.Ready;
            CompletedTime = time;
            ErrorMessage  = null;
        }

        internal void MarkFailed(string error, float time)
        {
            Stage         = GenerationStage.Failed;
            CompletedTime = time;
            ErrorMessage  = error;
        }

        internal void Retry(float time)
        {
            RetryCount++;
            Stage           = GenerationStage.Queued;
            CurrentPassIndex = -1;
            SkippedPassCount = 0;
            ErrorMessage    = null;
            CompletedTime   = 0f;
        }

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override string ToString()
            => $"Job#{JobId}({Chunk}) [{Stage}] pass={CurrentPassIndex}";
    }
}
