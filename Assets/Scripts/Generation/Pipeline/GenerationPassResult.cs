using System;

namespace RandomMap.Generation
{
    /// <summary>
    /// Generation Pass 执行结果。
    ///
    /// 零分配（struct），含成功/跳过/失败三种状态。
    /// </summary>
    [Serializable]
    public struct GenerationPassResult : IEquatable<GenerationPassResult>
    {
        /// <summary>执行是否成功。</summary>
        public bool Success;

        /// <summary>是否跳过（条件不满足，非错误）。</summary>
        public bool Skipped;

        /// <summary>错误信息。仅 Success=false 时有效。</summary>
        public string ErrorMessage;

        // ───────────────────────────────
        //  工厂
        // ───────────────────────────────

        public static GenerationPassResult Ok => new GenerationPassResult
        {
            Success = true,
            Skipped = false,
            ErrorMessage = null,
        };

        public static GenerationPassResult Skip => new GenerationPassResult
        {
            Success = true,
            Skipped = true,
            ErrorMessage = null,
        };

        public static GenerationPassResult Fail(string message)
        {
            if (string.IsNullOrEmpty(message))
                throw new ArgumentNullException(nameof(message));
            return new GenerationPassResult
            {
                Success = false,
                Skipped = false,
                ErrorMessage = message,
            };
        }

        // ───────────────────────────────
        //  查询
        // ───────────────────────────────

        public readonly bool IsOk     => Success && !Skipped;
        public readonly bool IsSkip   => Success && Skipped;
        public readonly bool IsFailed => !Success;

        // ───────────────────────────────
        //  等于
        // ───────────────────────────────

        public readonly bool Equals(GenerationPassResult other)
            => Success == other.Success
            && Skipped == other.Skipped
            && ErrorMessage == other.ErrorMessage;

        public override readonly bool Equals(object obj)
            => obj is GenerationPassResult r && Equals(r);

        public override readonly int GetHashCode()
            => HashCode.Combine(Success, Skipped, ErrorMessage);

        public static bool operator ==(GenerationPassResult a, GenerationPassResult b) => a.Equals(b);
        public static bool operator !=(GenerationPassResult a, GenerationPassResult b) => !a.Equals(b);

        public override readonly string ToString()
        {
            if (IsFailed) return $"Fail: {ErrorMessage}";
            if (IsSkip)   return "Skip";
            return "Ok";
        }
    }
}
