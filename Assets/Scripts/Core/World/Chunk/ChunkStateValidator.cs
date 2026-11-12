using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// ChunkState 转换验证器。
    ///
    /// 使用预计算 bitmask 表实现 O(1) 转换检查，零分配。
    /// 非法转换在 Editor 下输出 warning。
    /// </summary>
    public static class ChunkStateValidator
    {
        // 每个 byte 的 bit i 表示从该状态到状态 i 是否合法
        static readonly byte[] ValidTransitions = new byte[8];

        static ChunkStateValidator()
        {
            Allow(ChunkState.Invalid,    ChunkState.Generating);
            Allow(ChunkState.Generating, ChunkState.Ready);
            Allow(ChunkState.Generating, ChunkState.Failed);
            Allow(ChunkState.Failed,     ChunkState.Generating);
            Allow(ChunkState.Ready,      ChunkState.Active);
            Allow(ChunkState.Ready,      ChunkState.Dirty);
            Allow(ChunkState.Ready,      ChunkState.Unloading);
            Allow(ChunkState.Ready,      ChunkState.Generating);
            Allow(ChunkState.Active,     ChunkState.Ready);
            Allow(ChunkState.Active,     ChunkState.Dirty);
            Allow(ChunkState.Active,     ChunkState.Unloading);
            Allow(ChunkState.Dirty,      ChunkState.Ready);
            Allow(ChunkState.Dirty,      ChunkState.Active);
            Allow(ChunkState.Dirty,      ChunkState.Unloading);
            Allow(ChunkState.Unloading,  ChunkState.Unloaded);
            Allow(ChunkState.Unloaded,   ChunkState.Generating);
        }

        static void Allow(ChunkState from, ChunkState to)
        {
            ValidTransitions[(int)from] |= (byte)(1 << (int)to);
        }

        /// <summary>检查 from→to 是否为合法转换。</summary>
        public static bool IsValidTransition(ChunkState from, ChunkState to)
        {
            int fi = (int)from;
            int ti = (int)to;
            if (fi >= ValidTransitions.Length || ti >= 8)
                return false;
            return (ValidTransitions[fi] & (1 << ti)) != 0;
        }

        /// <summary>
        /// 验证状态转换。合法时返回 (true, null)，非法时返回 (false, message)。
        /// 成功路径不分配字符串。
        /// </summary>
        public static bool TryValidate(ChunkState from, ChunkState to, out string error)
        {
            if (IsValidTransition(from, to))
            {
                error = null;
                return true;
            }
            error = $"非法状态转换: {from} → {to}";
            return false;
        }

        /// <summary>在 Editor 下对非法转换输出 warning。ChunkCoordinate 用于上下文信息。</summary>
        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public static void AssertValid(ChunkState from, ChunkState to, ChunkCoordinate context)
        {
            if (!TryValidate(from, to, out var error))
                Debug.LogWarning($"[ChunkState] {error} (chunk={context})");
        }
    }
}
