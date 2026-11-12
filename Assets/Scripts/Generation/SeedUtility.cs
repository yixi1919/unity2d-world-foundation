namespace RandomMap.Generation
{
    /// <summary>
    /// 确定性 Hash / Seed 工具。
    ///
    /// 所有方法跨平台稳定（不依赖 System.String.GetHashCode, 不依赖硬件, 不依赖 CLR 版本）。
    ///
    /// 算法基础: FNV-1a 和 Murmur3 的混合变体，使用 unchecked 运算确保所有平台上溢出行为一致。
    ///
    /// 用途:
    ///   - 从字符串生成种子 (HashString)
    ///   - 组合多个整数为一个种子 (Hash 重载)
    ///   - 从 Chunk 坐标推导种子 (HashChunkCoord)
    ///   - 从 Block 坐标推导种子 (HashBlockCoord)
    /// </summary>
    public static class SeedUtility
    {
        // ═══════════════════════════════════════
        //  稳定字符串 Hash
        // ═══════════════════════════════════════

        /// <summary>
        /// 稳定字符串 → uint hash。
        /// 使用 FNV-1a 算法。同一输入在所有平台产生相同输出。
        /// 空字符串返回 0。
        /// </summary>
        public static uint HashString(string s)
        {
            if (string.IsNullOrEmpty(s))
                return 0u;

            unchecked
            {
                uint hash = 2166136261u; // FNV offset basis
                foreach (char c in s)
                {
                    hash ^= c;
                    hash *= 16777619u; // FNV prime
                }
                return hash;
            }
        }

        /// <summary>
        /// 稳定字符串 → ulong hash (64-bit)。
        /// 对 FNV-1a 的 64-bit 变体。
        /// </summary>
        public static ulong HashString64(string s)
        {
            if (string.IsNullOrEmpty(s))
                return 0uL;

            unchecked
            {
                ulong hash = 14695981039346656037uL; // FNV-1a 64-bit offset basis
                foreach (char c in s)
                {
                    hash ^= c;
                    hash *= 1099511628211uL; // FNV-1a 64-bit prime
                }
                return hash;
            }
        }

        // ═══════════════════════════════════════
        //  整数 Hash 组合
        // ═══════════════════════════════════════

        /// <summary>双 int → uint。使用 avalanching 乘法保证 bit 扩散。</summary>
        public static uint Hash(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B9u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= (uint)b * 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>三 int → uint。</summary>
        public static uint Hash(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B9u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= (uint)b * 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                h ^= (uint)c * 0x9E3779B9u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>四 int → uint。</summary>
        public static uint Hash(int a, int b, int c, int d)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B9u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= (uint)b * 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                h ^= (uint)c * 0x9E3779B9u;
                h = (h ^ (h >> 16)) * 0x85EBCA6Bu;
                h ^= (uint)d * 0x9E3779B9u;
                h = (h ^ (h >> 13)) * 0xC2B2AE35u;
                h ^= h >> 16;
                return h;
            }
        }

        // ═══════════════════════════════════════
        //  Chunk / Block 坐标 Hash
        // ═══════════════════════════════════════

        /// <summary>
        /// Chunk 坐标 → ulong seed。
        /// 组合 world seed + chunk 坐标产生唯一确定性 seed。
        /// 不同的 (cx, cy) 产生高度差异的 64-bit 种子。
        /// </summary>
        public static ulong HashChunkCoord(int chunkX, int chunkY, uint worldSeed)
        {
            unchecked
            {
                ulong h = worldSeed;
                h ^= (ulong)chunkX * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9uL;
                h ^= (ulong)chunkY * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBuL;
                h ^= h >> 31;
                return h;
            }
        }

        /// <summary>
        /// Block 坐标 → ulong seed。
        /// 从 world seed + block 坐标推导独立种子，用于基于位置的 feature 随机。
        /// </summary>
        public static ulong HashBlockCoord(int blockX, int blockY, WorldSeed worldSeed)
        {
            unchecked
            {
                ulong h = worldSeed.Value;
                h ^= (ulong)blockX * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9uL;
                h ^= (ulong)blockY * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBuL;
                h ^= h >> 31;
                return h;
            }
        }

        /// <summary>
        /// 带 salt 的 Block 坐标 Hash。
        /// salt 用于区分同一位置的多个 feature（如 树 vs 花 vs 矿脉）。
        /// </summary>
        public static ulong HashBlockCoord(int blockX, int blockY, uint worldSeed, uint featureSalt)
        {
            unchecked
            {
                ulong h = worldSeed;
                h ^= (ulong)blockX * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9uL;
                h ^= (ulong)blockY * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBuL;
                h ^= (ulong)featureSalt * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9uL;
                h ^= h >> 31;
                return h;
            }
        }

        /// <summary>
        /// 组合已有 seed 与 salt，产生新的独立 seed。
        /// 常用于从 parent random 派生子 random。
        /// </summary>
        public static ulong Combine(ulong baseSeed, uint salt)
        {
            unchecked
            {
                ulong h = baseSeed;
                h ^= salt * 0x9E3779B97F4A7C15uL;
                h = (h ^ (h >> 30)) * 0xBF58476D1CE4E5B9uL;
                h = (h ^ (h >> 27)) * 0x94D049BB133111EBuL;
                h ^= h >> 31;
                return h;
            }
        }
    }
}
