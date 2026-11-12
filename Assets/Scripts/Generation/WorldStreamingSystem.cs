using System.Collections.Generic;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Generation
{
    /// <summary>
    /// Chunk Streaming 运行时管理器 — 基于玩家位置动态加载/激活/卸载 Chunk。
    ///
    /// 纯 C# 类，不依赖 MonoBehaviour。每帧从外部 Tick（由 WorldGenerationTester 或游戏模式调用）。
    ///
    /// 半径定义：
    ///   LoadRadius   — Chunk 存在 + mesh 存在 + collision 存在
    ///   ActiveRadius — vegetation/entity/spawn/runtime simulation 启用
    ///   必须满足 ActiveRadius ≤ LoadRadius
    ///
    /// 每帧 Update 五步：
    ///   1. UpdatePlayerChunk  — 世界坐标转 ChunkCoordinate，与上帧相同则直接返回
    ///   2. CalculateDiffs     — 重建半径集合，Diff 新旧→四列表
    ///   3. ProcessActivation  — 离开 ActiveRadius→Deactivate，进入→Activate
    ///   4. ProcessGeneration  — 优先级队列出队，RequestChunk（最近优先）
    ///   5. ProcessUnloads     — 离开 LoadRadius→UnloadChunk
    ///
    /// 线程安全：仅在主线程调用 Update。
    /// 异步兼容：生成通过 GenerationPipeline.RequestChunk 入队，GenerateNextBatch 在 Update 末调用。
    /// </summary>
    public class WorldStreamingSystem
    {
        // ───────────────────────────────
        //  引用
        // ───────────────────────────────

        readonly WorldData world;
        readonly GenerationPipeline pipeline;
        readonly WorldSettings settings;

        // ───────────────────────────────
        //  配置
        // ───────────────────────────────

        int loadRadius;
        int activeRadius;
        int maxGenerationsPerFrame;

        public int LoadRadius => loadRadius;
        public int ActiveRadius => activeRadius;
        public int MaxGenerationsPerFrame
        {
            get => maxGenerationsPerFrame;
            set => maxGenerationsPerFrame = value;
        }

        // ───────────────────────────────
        //  玩家追踪
        // ───────────────────────────────

        ChunkCoordinate currentPlayerChunk;
        ChunkCoordinate lastProcessedChunk;
        bool playerChunkChangedThisFrame;

        /// <summary>
        /// 标记是否已经过至少一次 Update，用于区分"首帧必须加载"
        /// 和"玩家未移动则跳过"两种场景。
        ///
        /// 修复：currentPlayerChunk 默认值是 (0,0)，如果玩家恰好在 (0,0)，
        /// 首帧 UpdatePlayerChunk 返回 false 导致永远不会加载任何 Chunk。
        /// </summary>
        bool hasInitialUpdate;

        public ChunkCoordinate PlayerChunk => currentPlayerChunk;

        // ───────────────────────────────
        //  Chunk 集合（当前帧的半径内 Chunk）
        // ───────────────────────────────

        readonly HashSet<ChunkCoordinate> chunksInLoadRadius;
        readonly HashSet<ChunkCoordinate> chunksInActiveRadius;

        // ───────────────────────────────
        //  优先级队列
        // ───────────────────────────────

        readonly ChunkPriorityQueue pendingGeneration;

        // ───────────────────────────────
        //  预分配 work lists（零 GC 复用）
        // ───────────────────────────────

        readonly List<ChunkCoordinate> newlyInRadius;
        readonly List<ChunkCoordinate> newlyInActiveRadius;
        readonly List<ChunkCoordinate> leftActiveRadius;
        readonly List<ChunkCoordinate> leftLoadRadius;

        // ───────────────────────────────
        //  事件
        // ───────────────────────────────

        public event System.Action<ChunkCoordinate> OnChunkActivated;
        public event System.Action<ChunkCoordinate> OnChunkDeactivated;
        public event System.Action<ChunkCoordinate> OnChunkUnloaded;
        public event System.Action<ChunkCoordinate> OnChunkQueuedForGeneration;

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public int PendingGenerationCount => pendingGeneration.Count;
        public int LoadRadiusChunkCount => chunksInLoadRadius.Count;
        public int ActiveRadiusChunkCount => chunksInActiveRadius.Count;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public WorldStreamingSystem(
            WorldData world,
            GenerationPipeline pipeline,
            int loadRadius = 8,
            int activeRadius = 4,
            int maxGenerationsPerFrame = 2)
        {
            this.world = world ?? throw new System.ArgumentNullException(nameof(world));
            this.pipeline = pipeline ?? throw new System.ArgumentNullException(nameof(pipeline));
            this.settings = world.Settings;

            if (activeRadius > loadRadius)
                throw new System.ArgumentException(
                    $"ActiveRadius({activeRadius}) 必须 ≤ LoadRadius({loadRadius})");

            this.loadRadius = loadRadius;
            this.activeRadius = activeRadius;
            this.maxGenerationsPerFrame = maxGenerationsPerFrame;

            int capacity = (2 * loadRadius + 1) * (2 * loadRadius + 1);
            chunksInLoadRadius = new HashSet<ChunkCoordinate>();
            chunksInActiveRadius = new HashSet<ChunkCoordinate>();
            pendingGeneration = new ChunkPriorityQueue(capacity);

            newlyInRadius = new List<ChunkCoordinate>(capacity);
            newlyInActiveRadius = new List<ChunkCoordinate>(capacity);
            leftActiveRadius = new List<ChunkCoordinate>(capacity);
            leftLoadRadius = new List<ChunkCoordinate>(capacity);
        }

        // ═══════════════════════════════════════
        //  Update — 每帧调用一次
        // ═══════════════════════════════════════

        /// <summary>
        /// 主更新入口。每帧调用一次。
        /// playerWorldPosition: 玩家世界空间位置 (Vector2)。
        /// </summary>
        public void Update(Vector2 playerWorldPosition)
        {
            // Step 1: 更新玩家 Chunk 坐标
            bool chunkChanged = UpdatePlayerChunk(playerWorldPosition);

            if (chunkChanged)
            {
                // Step 2: 计算半径集合差异（仅在玩家跨 Chunk 时执行）
                CalculateDifferences();

                // Step 3: 处理激活/停用（仅在跨 Chunk 时有新差异）
                ProcessActivationChanges();

                // Step 5: 处理卸载（仅在跨 Chunk 时有 leftLoadRadius）
                ProcessUnloads();
            }

            // Step 4: 处理生成队列 —— 必须每帧执行！
            // 原因：maxGenerationsPerFrame 限制了每帧入队数量，
            // 若只在玩家跨 Chunk 时执行，剩余 chunk 会永远卡在 pendingGeneration 里。
            ProcessGenerationQueue();
        }

        // ═══════════════════════════════════════
        //  Step 1: 玩家位置 → ChunkCoordinate
        // ═══════════════════════════════════════

        /// <summary>
        /// 转换链：worldPos → BlockCoordinate(FloorToInt(world/TileSize)) → ChunkCoordinate(FloorDiv(block, ChunkSize))
        ///
        /// 关键点：
        ///   - WorldToBlock 使用 FloorToInt（向负无穷取整），保证负坐标正确
        ///   - BlockToChunk 使用 FloorDiv（数学 floor 除法），C# 的 / 向零取整不适用于负数
        ///   - 二者组合后，同一个 worldPos 始终映射到同一个 chunk，无抖动
        ///   - chunk 边界位于 block 的整数倍位置（worldPos = n * ChunkSize * TileSize）
        /// </summary>
        bool UpdatePlayerChunk(Vector2 worldPos)
        {
            var block = WorldMath.WorldToBlock(worldPos, settings);
            var chunk = WorldMath.BlockToChunk(block, settings);

            // 首帧：无论 chunk 是否与默认值 (0,0) 相同，都必须执行初始化
            if (!hasInitialUpdate)
            {
                hasInitialUpdate = true;
                currentPlayerChunk = chunk;
                playerChunkChangedThisFrame = true;

                // DISABLED: minimal diagnosis mode

                


                pendingGeneration.UpdateCenter(chunk);
                return true;
            }

            if (chunk.Equals(currentPlayerChunk))
            {
                playerChunkChangedThisFrame = false;
                return false;
            }

            // DISABLED: minimal diagnosis mode






            currentPlayerChunk = chunk;
            playerChunkChangedThisFrame = true;

            // 玩家跨 Chunk 移动 → 更新队列排序中心
            pendingGeneration.UpdateCenter(chunk);

            return true;
        }

        // ═══════════════════════════════════════
        //  Step 2: 半径集合差异
        // ═══════════════════════════════════════

        void CalculateDifferences()
        {
            // 保存旧集合
            var oldLoadSet = new HashSet<ChunkCoordinate>(chunksInLoadRadius);
            var oldActiveSet = new HashSet<ChunkCoordinate>(chunksInActiveRadius);

            // 重建新集合
            chunksInLoadRadius.Clear();
            chunksInActiveRadius.Clear();
            CollectChunksInRadius(currentPlayerChunk, loadRadius, chunksInLoadRadius);
            CollectChunksInRadius(currentPlayerChunk, activeRadius, chunksInActiveRadius);

            // 清空 work lists
            newlyInRadius.Clear();
            newlyInActiveRadius.Clear();
            leftActiveRadius.Clear();
            leftLoadRadius.Clear();

            // Diff
            DiffSets(oldLoadSet, chunksInLoadRadius, newlyInRadius, leftLoadRadius);
            DiffSets(oldActiveSet, chunksInActiveRadius, newlyInActiveRadius, leftActiveRadius);

            // 将新进入 LoadRadius 的 Chunk 加入生成队列
            for (int i = 0; i < newlyInRadius.Count; i++)
            {
                var c = newlyInRadius[i];
                if (world.Bounds.ContainsChunk(c) && !world.IsChunkLoaded(c) && !world.RestoreUnloadedChunk(c))
                    pendingGeneration.Enqueue(c);
            }

            lastProcessedChunk = currentPlayerChunk;
        }

        // ═══════════════════════════════════════
        //  Step 3: 激活/停用
        // ═══════════════════════════════════════

        void ProcessActivationChanges()
        {
            // 离开 ActiveRadius 但仍在 LoadRadius → 停用
            for (int i = 0; i < leftActiveRadius.Count; i++)
            {
                var c = leftActiveRadius[i];
                if (chunksInLoadRadius.Contains(c) && world.IsChunkActive(c))
                {
                    world.DeactivateChunk(c);
                    OnChunkDeactivated?.Invoke(c);
                }
            }

            // 进入 ActiveRadius → 激活
            for (int i = 0; i < newlyInActiveRadius.Count; i++)
            {
                var c = newlyInActiveRadius[i];
                if (!world.IsChunkActive(c) && world.ActivateChunk(c))
                    OnChunkActivated?.Invoke(c);
            }
        }

        // ═══════════════════════════════════════
        //  Step 4: 生成队列
        // ═══════════════════════════════════════

        void ProcessGenerationQueue()
        {
            int processed = 0;
            int maxActive = 4; // 与 GenerationConfig 默认值一致

            while (processed < maxGenerationsPerFrame && pendingGeneration.Count > 0)
            {
                // 检查 Pipeline 容量
                if (pipeline.ActiveCount >= maxActive)
                    break;

                if (!pendingGeneration.TryDequeue(out var chunk))
                    break;

                // 可能已在管线完成（GenerateNextBatch 插入），跳过
                if (world.IsChunkLoaded(chunk))
                    continue;

                pipeline.RequestChunk(chunk);
                OnChunkQueuedForGeneration?.Invoke(chunk);
                processed++;
            }
        }

        // ═══════════════════════════════════════
        //  Step 5: 卸载
        // ═══════════════════════════════════════

        void ProcessUnloads()
        {
            for (int i = 0; i < leftLoadRadius.Count; i++)
            {
                var c = leftLoadRadius[i];

                // 如果还在激活集合中，先停用
                if (world.IsChunkActive(c))
                {
                    world.DeactivateChunk(c);
                    OnChunkDeactivated?.Invoke(c);
                }

                // 从生成队列移除（边缘情况：已入队但尚未生成，玩家已离开）
                pendingGeneration.Remove(c);
                pipeline.CancelPending(c);

                // 卸载
                if (world.IsChunkLoaded(c))
                {
                    world.UnloadChunk(c);
                    OnChunkUnloaded?.Invoke(c);
                }
            }
        }

        // ═══════════════════════════════════════
        //  Chunk 坐标数学
        // ═══════════════════════════════════════

        /// <summary>
        /// 收集以 center 为中心、Chebyshev radius 内所有 Chunk。
        /// 不检查 WorldBounds（支持无限坐标）。
        /// </summary>
        static void CollectChunksInRadius(
            ChunkCoordinate center, int radius, HashSet<ChunkCoordinate> result)
        {
            for (int cy = center.y - radius; cy <= center.y + radius; cy++)
                for (int cx = center.x - radius; cx <= center.x + radius; cx++)
                    result.Add(new ChunkCoordinate(cx, cy));
        }

        /// <summary>
        /// 集合差异：added = newSet - oldSet，removed = oldSet - newSet。
        /// </summary>
        static void DiffSets(
            HashSet<ChunkCoordinate> oldSet,
            HashSet<ChunkCoordinate> newSet,
            List<ChunkCoordinate> added,
            List<ChunkCoordinate> removed)
        {
            foreach (var item in newSet)
                if (!oldSet.Contains(item))
                    added.Add(item);

            foreach (var item in oldSet)
                if (!newSet.Contains(item))
                    removed.Add(item);
        }

        // ═══════════════════════════════════════
        //  调试可视化
        // ═══════════════════════════════════════

        /// <summary>绘制 Load/Active radius 线框（由 DebugWorldRenderer 调用）。</summary>
        public void DrawRadiusGizmos()
        {
            if (settings == null) return;

            float chunkWorldW = settings.ChunkSizeX * settings.TileSize;
            float chunkWorldH = settings.ChunkSizeY * settings.TileSize;

            // Load radius — 蓝色线框
            float lr = loadRadius;
            float lx0 = (currentPlayerChunk.x - lr) * chunkWorldW;
            float lx1 = (currentPlayerChunk.x + lr + 1) * chunkWorldW;
            float ly0 = (currentPlayerChunk.y - lr) * chunkWorldH;
            float ly1 = (currentPlayerChunk.y + lr + 1) * chunkWorldH;

            Gizmos.color = new Color(0f, 0.5f, 1f, 0.3f);
            DrawWireRect(lx0, ly0, lx1, ly1);

            // Active radius — 绿色线框
            float ar = activeRadius;
            float ax0 = (currentPlayerChunk.x - ar) * chunkWorldW;
            float ax1 = (currentPlayerChunk.x + ar + 1) * chunkWorldW;
            float ay0 = (currentPlayerChunk.y - ar) * chunkWorldH;
            float ay1 = (currentPlayerChunk.y + ar + 1) * chunkWorldH;

            Gizmos.color = new Color(0f, 1f, 0f, 0.2f);
            DrawWireRect(ax0, ay0, ax1, ay1);
        }

        static void DrawWireRect(float x0, float y0, float x1, float y1)
        {
            Vector3 bl = new Vector3(x0, y0, -0.5f);
            Vector3 br = new Vector3(x1, y0, -0.5f);
            Vector3 tr = new Vector3(x1, y1, -0.5f);
            Vector3 tl = new Vector3(x0, y1, -0.5f);
            Gizmos.DrawLine(bl, br);
            Gizmos.DrawLine(br, tr);
            Gizmos.DrawLine(tr, tl);
            Gizmos.DrawLine(tl, bl);
        }

        public override string ToString()
            => $"WorldStreaming[player={currentPlayerChunk}, loadR={loadRadius}, activeR={activeRadius}, " +
               $"loaded={world.LoadedChunkCount}, active={world.ActiveChunkCount}, pending={pendingGeneration.Count}]";
    }
}
