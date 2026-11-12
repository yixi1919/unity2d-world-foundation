using System.Collections.Generic;
using RandomMap.Core;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// Chunk 级噪声缓存。
    ///
    /// 避免对同一 Chunk 重复采样噪声值。
    /// 每个 (noise, chunk) 组合缓存一份 FastGrid2D&lt;float&gt;。
    ///
    /// 工作方式:
    ///   1. 生成管线请求 Chunk 的噪声值
    ///   2. 缓存检查是否存在且有效
    ///   3. 如果缺失 → 采样整个 Chunk 的噪声 → 存入缓存
    ///   4. Chunk 卸载时 Invalidate
    ///
    /// 线程安全:
    ///   - 读取是线程安全的（只读 grid）
    ///   - 写入需外部同步（典型场景：生成线程写入后切到主线程读取）
    ///   - 对于多线程生成，每个线程持有自己的 TempNoiseCache
    /// </summary>
    public class NoiseCache
    {
        // ───────────────────────────────
        //  内部存储
        // ───────────────────────────────

        /// <summary>缓存 key 结构。</summary>
        readonly struct CacheKey
        {
            public readonly ChunkCoordinate Chunk;
            public readonly int NoiseHash; // 噪声配置的 hash

            public CacheKey(ChunkCoordinate chunk, int noiseHash)
            {
                Chunk     = chunk;
                NoiseHash = noiseHash;
            }

            public readonly bool Equals(CacheKey other)
                => Chunk == other.Chunk && NoiseHash == other.NoiseHash;

            public override readonly bool Equals(object obj)
                => obj is CacheKey k && Equals(k);

            public override readonly int GetHashCode()
                => Chunk.GetHashCode() ^ (NoiseHash * 397);
        }

        readonly Dictionary<CacheKey, FastGrid2D<float>> cache = new();

        // ───────────────────────────────
        //  API
        // ───────────────────────────────

        /// <summary>获取或采样。如果缓存命中直接返回，否则采样整个 Chunk。</summary>
        public FastGrid2D<float> GetOrSample(
            ChunkCoordinate chunk,
            INoise2D noise,
            int noiseConfigHash,
            WorldSettings settings)
        {
            var key = new CacheKey(chunk, noiseConfigHash);
            if (cache.TryGetValue(key, out var grid))
                return grid;

            grid = ChunkNoiseSampler.SampleChunk(chunk, noise, settings);
            cache[key] = grid;
            return grid;
        }

        /// <summary>检查是否已缓存。</summary>
        public bool IsCached(ChunkCoordinate chunk, int noiseConfigHash)
            => cache.ContainsKey(new CacheKey(chunk, noiseConfigHash));

        /// <summary>使某个 Chunk 的所有噪声缓存失效。</summary>
        public void InvalidateChunk(ChunkCoordinate chunk)
        {
            // 遍历查找（低频操作）
            var keysToRemove = new List<CacheKey>();
            foreach (var kv in cache)
                if (kv.Key.Chunk == chunk)
                    keysToRemove.Add(kv.Key);
            foreach (var key in keysToRemove)
                cache.Remove(key);
        }

        /// <summary>清空所有缓存。</summary>
        public void Clear() => cache.Clear();

        /// <summary>当前缓存数量。</summary>
        public int Count => cache.Count;

        /// <summary>
        /// 计算噪声配置的 hash，用于缓存 key。
        /// 相同参数的噪声应产生相同 hash。
        /// </summary>
        public static int ComputeConfigHash(NoiseParams p)
        {
            unchecked
            {
                int h = (int)p.Type;
                h = h * 397 ^ p.Seed;
                h = h * 397 ^ p.Frequency.GetHashCode();
                h = h * 397 ^ p.Octaves;
                h = h * 397 ^ p.Lacunarity.GetHashCode();
                h = h * 397 ^ p.Persistence.GetHashCode();
                return h;
            }
        }
    }
}
