using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// 8 方向枚举。
    /// 在 2D 网格中，Y+ 为 North（上），X+ 为 East（右）。
    /// </summary>
    public enum Direction
    {
        North     = 0,
        NorthEast = 1,
        East      = 2,
        SouthEast = 3,
        South     = 4,
        SouthWest = 5,
        West      = 6,
        NorthWest = 7,
    }

    /// <summary>
    /// 方向系统的静态工具方法：
    /// 偏移向量、旋转、反向、角度转换、邻域遍历。
    /// </summary>
    public static class DirectionUtility
    {
        /// <summary>方向数量。</summary>
        public const int DirectionCount = 8;

        /// <summary>仅四 cardinal 方向。</summary>
        public const int CardinalCount = 4;

        // ──────────────────────────────────
        //  预计算偏移 — 避免每次分配
        // ──────────────────────────────────

        static readonly Vector2Int[] offsets = new Vector2Int[DirectionCount]
        {
            new Vector2Int( 0,  1), // North
            new Vector2Int( 1,  1), // NorthEast
            new Vector2Int( 1,  0), // East
            new Vector2Int( 1, -1), // SouthEast
            new Vector2Int( 0, -1), // South
            new Vector2Int(-1, -1), // SouthWest
            new Vector2Int(-1,  0), // West
            new Vector2Int(-1,  1), // NorthWest
        };

        static readonly Direction[] opposites = new Direction[DirectionCount]
        {
            Direction.South,     // North → South
            Direction.SouthWest, // NorthEast → SouthWest
            Direction.West,      // East → West
            Direction.NorthWest, // SouthEast → NorthWest
            Direction.North,     // South → North
            Direction.NorthEast, // SouthWest → NorthEast
            Direction.East,      // West → East
            Direction.SouthEast, // NorthWest → SouthEast
        };

        static readonly float[] angles = new float[DirectionCount]
        {
             90f, // North
             45f, // NorthEast
              0f, // East
            -45f, // SouthEast
            -90f, // South
           -135f, // SouthWest
            180f, // West  (or -180)
            135f, // NorthWest
        };

        static readonly Direction[] cardinals = new Direction[CardinalCount]
        {
            Direction.North,
            Direction.East,
            Direction.South,
            Direction.West,
        };

        static readonly Direction[] diagonals = new Direction[CardinalCount]
        {
            Direction.NorthEast,
            Direction.SouthEast,
            Direction.SouthWest,
            Direction.NorthWest,
        };

        // ──────────────────────────────────
        //  偏移
        // ──────────────────────────────────

        /// <summary>获取方向对应的整数偏移向量。</summary>
        public static Vector2Int GetOffset(Direction dir) => offsets[(int)dir];

        /// <summary>获取方向的浮点偏移向量（归一化后的对角线 = ~0.707）。</summary>
        public static Vector2 GetOffsetNormalized(Direction dir)
        {
            Vector2Int o = offsets[(int)dir];
            if (IsDiagonal(dir))
                return new Vector2(o.x * 0.70710678f, o.y * 0.70710678f);
            return new Vector2(o.x, o.y);
        }

        // ──────────────────────────────────
        //  关系
        // ──────────────────────────────────

        /// <summary>获取相反方向。</summary>
        public static Direction Opposite(Direction dir) => opposites[(int)dir];

        /// <summary>顺时针旋转 45° × steps。</summary>
        public static Direction RotateCW(Direction dir, int steps = 1)
        {
            int index = ((int)dir + steps) % DirectionCount;
            if (index < 0) index += DirectionCount;
            return (Direction)index;
        }

        /// <summary>逆时针旋转 45° × steps。</summary>
        public static Direction RotateCCW(Direction dir, int steps = 1)
        {
            return RotateCW(dir, -steps);
        }

        // ──────────────────────────────────
        //  分类
        // ──────────────────────────────────

        /// <summary>是否为 Cardinal 方向（上下左右）。</summary>
        public static bool IsCardinal(Direction dir)
        {
            return ((int)dir & 1) == 0; // 偶数索引 = cardinal
        }

        /// <summary>是否为对角线方向。</summary>
        public static bool IsDiagonal(Direction dir)
        {
            return ((int)dir & 1) == 1; // 奇数索引 = diagonal
        }

        // ──────────────────────────────────
        //  枚举
        // ──────────────────────────────────

        /// <summary>遍历全部 8 个方向。</summary>
        public static System.Collections.Generic.IEnumerable<Direction> AllDirections
        {
            get
            {
                for (int i = 0; i < DirectionCount; i++)
                    yield return (Direction)i;
            }
        }

        /// <summary>遍历 4 个 Cardinal 方向。</summary>
        public static System.Collections.Generic.IEnumerable<Direction> CardinalDirections
        {
            get
            {
                yield return Direction.North;
                yield return Direction.East;
                yield return Direction.South;
                yield return Direction.West;
            }
        }

        /// <summary>遍历 4 个对角线方向。</summary>
        public static System.Collections.Generic.IEnumerable<Direction> DiagonalDirections
        {
            get
            {
                yield return Direction.NorthEast;
                yield return Direction.SouthEast;
                yield return Direction.SouthWest;
                yield return Direction.NorthWest;
            }
        }

        // ──────────────────────────────────
        //  角度
        // ──────────────────────────────────

        /// <summary>获取方向对应的角度（度），East=0，逆时针为正。</summary>
        public static float GetAngle(Direction dir) => angles[(int)dir];

        /// <summary>从角度（度）获取最接近的方向。</summary>
        public static Direction FromAngle(float degrees)
        {
            // 归一化到 [0, 360)
            degrees = ((degrees % 360f) + 360f) % 360f;
            // 每 45° 一个方向，North 在 90°
            int index = Mathf.RoundToInt(degrees / 45f) % DirectionCount;
            return (Direction)index;
        }

        /// <summary>从偏移向量获取方向（四舍五入到最近方向）。</summary>
        public static Direction FromOffset(Vector2Int offset)
        {
            if (offset == Vector2Int.zero)
                return Direction.North; // 默认

            float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
            return FromAngle(angle);
        }
    }
}
