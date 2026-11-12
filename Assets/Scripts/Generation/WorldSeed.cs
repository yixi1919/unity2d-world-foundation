using System;
using System.Threading;

namespace RandomMap.Generation
{
    /// <summary>
    /// 世界种子 — 不可变容器。
    ///
    /// 接受 int 或 string 输入，统一转为 64-bit 哈希种子。
    ///
    /// 用途:
    ///   - int seed:   直接使用，零开销 (如 12345678)
    ///   - string seed: 通过 SeedUtility.HashString64 转为稳定 ulong
    ///                  (如 "MyAwesomeWorld" → 固定 hash)
    ///
    /// 设计:
    ///   - readonly struct = 零分配，栈传递
    ///   - 同时保存原始字符串以便显示
    ///   - Randomize() 使用加密级随机源产生随机种子
    /// </summary>
    [Serializable]
    public readonly struct WorldSeed : IEquatable<WorldSeed>
    {
        // ───────────────────────────────
        //  数据
        // ───────────────────────────────

        /// <summary>64-bit 归一化种子。所有随机系统使用此值。</summary>
        public readonly ulong Value;

        /// <summary>原始 int 种子（当从 int 构造时）。</summary>
        public readonly int IntSeed;

        /// <summary>原始字符串种子（当从 string 构造时）。null 表示从 int 构造。</summary>
        public readonly string SeedString;

        /// <summary>是否有字符串种子。</summary>
        public readonly bool HasStringSeed => SeedString != null;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        /// <summary>从 int 构造。</summary>
        public WorldSeed(int seed)
        {
            IntSeed    = seed;
            SeedString = null;
            Value      = unchecked((ulong)(uint)seed);
        }

        /// <summary>从 string 构造。通过 FNV-1a 64-bit 稳定 hash。</summary>
        public WorldSeed(string seedString)
        {
            IntSeed    = unchecked((int)SeedUtility.HashString(seedString));
            SeedString = seedString;
            Value      = SeedUtility.HashString64(seedString);
        }

        /// <summary>从原始 ulong 构造（用于序列化恢复）。</summary>
        public WorldSeed(ulong value)
        {
            Value      = value;
            IntSeed    = unchecked((int)(uint)value);
            SeedString = null;
        }

        // ───────────────────────────────
        //  工厂
        // ───────────────────────────────

        static int saltCounter = unchecked((int)DateTime.UtcNow.Ticks);

        /// <summary>
        /// 生成随机种子。
        /// 使用 Environment.TickCount + 递增计数器 + 当前毫秒混合。
        /// 对于游戏开幕随机种子足够，非密码学用途。
        /// </summary>
        public static WorldSeed Randomize()
        {
            int tick = Environment.TickCount;
            int salt = System.Threading.Interlocked.Increment(ref saltCounter);
            int mixed = tick ^ (salt << 13) ^ (salt >> 19);
            return new WorldSeed(mixed);
        }

        // ───────────────────────────────
        //  等于
        // ───────────────────────────────

        public readonly bool Equals(WorldSeed other) => Value == other.Value;
        public override readonly bool Equals(object obj)
            => obj is WorldSeed ws && Equals(ws);
        public override readonly int GetHashCode() => Value.GetHashCode();

        public static bool operator ==(WorldSeed a, WorldSeed b) => a.Equals(b);
        public static bool operator !=(WorldSeed a, WorldSeed b) => !a.Equals(b);

        // ───────────────────────────────
        //  转换
        // ───────────────────────────────

        public static implicit operator WorldSeed(int seed) => new WorldSeed(seed);
        public static implicit operator WorldSeed(string seedString) => new WorldSeed(seedString);

        public override readonly string ToString()
        {
            return HasStringSeed
                ? $"WorldSeed(\"{SeedString}\" → {Value:X16})"
                : $"WorldSeed({IntSeed} → {Value:X16})";
        }
    }
}
