using System;

namespace RandomMap.Core
{
    /// <summary>
    /// 2D Grid 的 1D 索引计算工具。
    ///
    /// 将 (x, y) 坐标映射到扁平数组索引，行优先（row-major）。
    /// 所有方法均为静态、零分配，供 FastGrid2D 和其他系统使用。
    ///
    /// 布局：
    ///   y=0: [0][1][2]...[width-1]
    ///   y=1: [w][w+1]...[2w-1]
    ///   ...
    ///
    ///   flatIndex = y * width + x
    ///   x = flatIndex % width
    ///   y = flatIndex / width
    /// </summary>
    public static class GridIndexer
    {
        /// <summary>(x, y) → 一维索引。</summary>
        public static int ToIndex(int x, int y, int width) => y * width + x;

        /// <summary>一维索引 → x。</summary>
        public static int ToX(int index, int width) => index % width;

        /// <summary>一维索引 → y。</summary>
        public static int ToY(int index, int width) => index / width;

        /// <summary>一维索引 → (x, y)。</summary>
        public static void ToXY(int index, int width, out int x, out int y)
        {
            x = index % width;
            y = index / width;
        }

        /// <summary>2D 网格的单元格总数。</summary>
        public static int TotalCells(int width, int height) => width * height;

        /// <summary>(x, y) 是否在 [0, width) × [0, height) 内。</summary>
        public static bool IsInBounds(int x, int y, int width, int height)
        {
            return (uint)x < (uint)width && (uint)y < (uint)height;
        }

        /// <summary>clamp (x, y) 到有效范围。</summary>
        public static void Clamp(ref int x, ref int y, int width, int height)
        {
            x = Math.Clamp(x, 0, width  - 1);
            y = Math.Clamp(y, 0, height - 1);
        }

        /// <summary>获取行（y 固定）在数组中的起始索引。</summary>
        public static int RowStart(int y, int width) => y * width;

        /// <summary>获取行（y 固定）在数组中的结束索引（exclusive）。</summary>
        public static int RowEnd(int y, int width) => (y + 1) * width;
    }
}
