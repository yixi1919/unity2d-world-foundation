using System.Collections.Generic;
using System;
namespace RandomMap.Core
{
    /// <summary>
    /// 基于 Chebyshev 距离的 Chunk 优先级队列。
    ///
    /// 用于 WorldStreamingSystem：距玩家最近的 Chunk 优先生成。
    ///
    /// 实现：
    ///   - List + HashSet 双重存储：O(1) 去重，O(n log n) 惰性排序
    ///   - UpdateCenter 标记 dirty，仅在出队时排序（延迟重排）
    ///   - 预捕获 Comparison delegate，零 GC
    ///
    /// 线程安全：非线程安全。仅在主线程使用。
    /// </summary>
    public class ChunkPriorityQueue
    {
        // ───────────────────────────────
        //  存储
        // ───────────────────────────────

        readonly List<ChunkCoordinate> entries;
        readonly HashSet<ChunkCoordinate> presenceSet;

        // ───────────────────────────────
        //  排序状态
        // ───────────────────────────────

        ChunkCoordinate centerChunk;
        bool isDirty;

        // 捕获的 Comparison delegate（避免每次 Sort 分配）
        Comparison<ChunkCoordinate> distanceComparer;

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public int Count => entries.Count;
        public ChunkCoordinate Center => centerChunk;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public ChunkPriorityQueue(int initialCapacity = 64)
        {
            entries = new List<ChunkCoordinate>(initialCapacity);
            presenceSet = new HashSet<ChunkCoordinate>();
            distanceComparer = CompareDistance;
        }

        /// <summary>
        /// 入队一个 Chunk。已在队列中则忽略。O(1)。
        /// </summary>
        public void Enqueue(ChunkCoordinate chunk)
        {
            if (!presenceSet.Add(chunk))
                return;
            entries.Add(chunk);
            isDirty = true;
        }

        /// <summary>
        /// 出队距离中心最近的 Chunk。空时返回 false。
        /// O(1) 若已排序，O(n log n) 若 dirty。
        /// </summary>
        public bool TryDequeue(out ChunkCoordinate chunk)
        {
            if (entries.Count == 0)
            {
                chunk = default;
                return false;
            }

            EnsureSorted();

            // 从末尾取（最近的在末尾，避免 List 头部移除的 O(n) 移位）
            int lastIdx = entries.Count - 1;
            chunk = entries[lastIdx];
            entries.RemoveAt(lastIdx);
            presenceSet.Remove(chunk);
            return true;
        }

        /// <summary>
        /// 查看最近的 Chunk 但不移除。O(1) 若已排序。
        /// </summary>
        public bool TryPeek(out ChunkCoordinate chunk)
        {
            if (entries.Count == 0)
            {
                chunk = default;
                return false;
            }

            EnsureSorted();
            chunk = entries[entries.Count - 1];
            return true;
        }

        /// <summary>O(1) 存在检查。</summary>
        public bool Contains(ChunkCoordinate chunk)
            => presenceSet.Contains(chunk);

        /// <summary>移除指定的 Chunk。O(n)。</summary>
        public bool Remove(ChunkCoordinate chunk)
        {
            if (!presenceSet.Remove(chunk))
                return false;

            // 从 List 中查找并移除（用快 swap-remove 避免移位）
            for (int i = 0; i < entries.Count; i++)
            {
                if (entries[i] == chunk)
                {
                    int last = entries.Count - 1;
                    entries[i] = entries[last];
                    entries.RemoveAt(last);
                    isDirty = true;
                    return true;
                }
            }

            // 不应该走到这里（presenceSet 和 entries 同步）
            return false;
        }

        /// <summary>
        /// 更新中心点。若中心变化则标记 dirty（延迟重排）。
        /// </summary>
        public void UpdateCenter(ChunkCoordinate newCenter)
        {
            if (newCenter.Equals(centerChunk))
                return;
            centerChunk = newCenter;
            isDirty = true;
        }

        /// <summary>清空队列。</summary>
        public void Clear()
        {
            entries.Clear();
            presenceSet.Clear();
            isDirty = false;
        }

        // ───────────────────────────────
        //  内部
        // ───────────────────────────────

        void EnsureSorted()
        {
            if (!isDirty)
                return;

            // 按 Chebyshev 距离降序排列（最近的放末尾，方便 TryDequeue 取尾部）
            entries.Sort(distanceComparer);
            isDirty = false;
        }

        int CompareDistance(ChunkCoordinate a, ChunkCoordinate b)
        {
            int distA = a.ChebyshevDistance(centerChunk);
            int distB = b.ChebyshevDistance(centerChunk);
            // 降序：距离大的排前面，小的排末尾
            return distB.CompareTo(distA);
        }
    }
}
