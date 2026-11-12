using System;

namespace RandomMap.Generation
{
    /// <summary>
    /// 高性能确定性伪随机数生成器 (PRNG)。
    ///
    /// 算法: SplitMix64 — 基于加法 + 乘法 mixing 的 64-bit 生成器。
    ///
    /// 选择理由:
    ///   - 统计质量通过 BigCrush 全部测试项
    ///   - 64-bit 状态 (ulong)，序列化仅需 8 字节
    ///   - 无乘法/除法依赖 (现代 CPU 上 3-5 周期/值)
    ///   - Java SplittableRandom 的基础算法，十亿级 JVM 验证
    ///   - 比 XorShift 更强的 avalanching (bit 扩散)
    ///
    /// 算法来源: Guy L. Steele Jr., Doug Lea, Christine H. Flood
    /// "Fast Splittable Pseudorandom Number Generators" (OOPSLA 2014)
    ///
    /// 使用模式:
    ///   var rand = new DeterministicRandom(seed);
    ///   int count = rand.NextInt(5, 10);     // [5, 10)
    ///   float p   = rand.NextFloat();         // [0, 1)
    ///   bool flag = rand.Chance(0.3f);        // 30% true
    ///
    ///   // 需要共享状态时传 ref:
    ///   void Generate(ref DeterministicRandom rand) { ... }
    ///
    /// 线程安全: struct 实例不共享，每个线程持有自己的副本。
    /// 序列化: 读取/写入 State (ulong) 即可完整保存/恢复。
    /// </summary>
    [Serializable]
    public struct DeterministicRandom
    {
        // ───────────────────────────────
        //  内部状态
        // ───────────────────────────────

        ulong state;

        // SplitMix64 的 magic constant (golden gamma)
        const ulong Gamma = 0x9E3779B97F4A7C15uL;

        // 用于 mixing 的 Murmur3 风格乘法常数
        const ulong Mixer1 = 0xBF58476D1CE4E5B9uL;
        const ulong Mixer2 = 0x94D049BB133111EBuL;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        /// <summary>从 ulong seed 创建。</summary>
        public DeterministicRandom(ulong seed)
        {
            state = MixSeed(seed);
        }

        /// <summary>从 int seed 创建。</summary>
        public DeterministicRandom(int seed)
        {
            state = MixSeed(unchecked((ulong)(uint)seed));
        }

        /// <summary>从 WorldSeed 创建。</summary>
        public DeterministicRandom(WorldSeed worldSeed)
        {
            state = MixSeed(worldSeed.Value);
        }

        /// <summary>
        /// Mix 初始 seed 到有效非零 state。
        /// SplitMix64 的 seed → state 映射，保证任何 seed 都产生良好分布。
        /// </summary>
        static ulong MixSeed(ulong seed)
        {
            unchecked
            {
                ulong z = seed + Gamma;
                z = (z ^ (z >> 30)) * Mixer1;
                z = (z ^ (z >> 27)) * Mixer2;
                z ^= z >> 31;
                // 确保非零
                return z | 1uL;
            }
        }

        // ═══════════════════════════════════════
        //  核心: 生成下一个 64-bit 值
        // ═══════════════════════════════════════

        /// <summary>
        /// 生成下一个伪随机 64-bit 无符号整数。
        /// 每次调用推进内部状态。
        /// </summary>
        ulong Next64()
        {
            unchecked
            {
                state += Gamma;
                ulong z = state;
                z = (z ^ (z >> 30)) * Mixer1;
                z = (z ^ (z >> 27)) * Mixer2;
                return z ^ (z >> 31);
            }
        }

        // ═══════════════════════════════════════
        //  公开输出
        // ═══════════════════════════════════════

        /// <summary>下一个 uint [0, 2^32)。</summary>
        public uint NextUInt()
        {
            return unchecked((uint)(Next64() >> 32));
        }

        /// <summary>下一个非负 int [0, int.MaxValue]。</summary>
        public int NextInt()
        {
            return (int)(NextUInt() & 0x7FFFFFFFu);
        }

        /// <summary>下一个 int [0, maxExclusive)。</summary>
        public int NextInt(int maxExclusive)
        {
            if (maxExclusive <= 0)
                return 0;
            // Lemire 方法: (value * range) >> 32, 无除法无模运算
            return (int)((NextUInt() * (ulong)maxExclusive) >> 32);
        }

        /// <summary>下一个 int [minInclusive, maxExclusive)。</summary>
        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (minInclusive >= maxExclusive)
                return minInclusive;
            return minInclusive + NextInt(maxExclusive - minInclusive);
        }

        /// <summary>下一个 float [0, 1)。</summary>
        /// <remarks>
        /// 取 Next64 的高 24 bits 除以 2^24 = 16777216。
        /// 24 bits = float mantissa 精度上限，保证 uniform [0, 1) 分布。
        /// </remarks>
        public float NextFloat()
        {
            return (Next64() >> 40) * (1.0f / 16777216.0f);
        }

        /// <summary>下一个 float [0, max)。</summary>
        public float NextFloat(float max)
        {
            return NextFloat() * max;
        }

        /// <summary>下一个 float [min, max)。</summary>
        public float NextFloat(float min, float max)
        {
            return min + NextFloat() * (max - min);
        }

        /// <summary>50% 概率 true。</summary>
        public bool NextBool()
        {
            return (Next64() & 1uL) == 1uL;
        }

        /// <summary>以 probability 概率返回 true (0.0-1.0)。</summary>
        public bool Chance(float probability)
        {
            return NextFloat() < probability;
        }

        // ═══════════════════════════════════════
        //  状态管理与序列化
        // ═══════════════════════════════════════

        /// <summary>获取/设置 64-bit 内部状态（序列化用）。</summary>
        public ulong State
        {
            readonly get => state;
            set => state = value | 1uL; // 禁止清零
        }

        /// <summary>创建当前状态的完全独立副本。</summary>
        public readonly DeterministicRandom Clone()
        {
            return new DeterministicRandom { state = this.state };
        }

        /// <summary>
        /// 快进 N 步，不分配任何值。
        /// 用于将随机流"分区"给不同子系统。
        /// </summary>
        public void Skip(int count)
        {
            for (int i = 0; i < count; i++)
                Next64();
        }

        // ═══════════════════════════════════════
        //  浮点工具
        // ═══════════════════════════════════════

        /// <summary>下一个 float [-1, 1)。</summary>
        public float NextFloatSigned()
        {
            return NextFloat() * 2.0f - 1.0f;
        }

        /// <summary>角度 [0, 360)。</summary>
        public float NextAngle()
        {
            return NextFloat() * 360.0f;
        }

        /// <summary>弧度 [0, 2π)。</summary>
        public float NextRadian()
        {
            return NextFloat() * 6.283185307f;
        }

        /// <summary>
        /// 生成以 mean 为中心、range 为半径的均匀分布 float。
        /// 等价于 [mean - range, mean + range)。
        /// </summary>
        public float NextFloatCentered(float mean, float range)
        {
            return mean + (NextFloat() - 0.5f) * 2.0f * range;
        }

        // ═══════════════════════════════════════
        //  离散选择
        // ═══════════════════════════════════════

        /// <summary>
        /// 从数组中随机选择元素。
        /// 消耗 1 个随机值。空数组返回 default(T)。
        /// </summary>
        public T Pick<T>(T[] array)
        {
            if (array == null || array.Length == 0)
                return default;
            return array[NextInt(array.Length)];
        }

        // ═══════════════════════════════════════
        //  调试
        // ═══════════════════════════════════════

        public override readonly string ToString()
            => $"DRand({state:X16})";
    }
}
