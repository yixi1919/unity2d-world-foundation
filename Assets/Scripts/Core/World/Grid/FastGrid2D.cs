using System;
using System.Collections;
using System.Collections.Generic;

namespace RandomMap.Core
{
    /// <summary>
    /// 高性能 2D 网格容器。
    ///
    /// 内部使用 1D 数组存储，支持 ref 返回以原地修改 struct 元素。
    ///
    /// 设计要点：
    ///   - T[] 连续内存 → CPU cache 友好
    ///   - ref T 索引器 → 直接修改 struct 字段无需复制
    ///   - 导出 Span / Raw array → 与 Job System / Burst 集成
    ///   - 泛型无约束 → 可用于 BlockData, BiomeType, float, int 等
    ///
    /// 使用示例:
    ///   var grid = new FastGrid2D&lt;BlockData&gt;(32, 32);
    ///   grid[5, 10].typeId = (ushort)BlockType.Stone;  // ref 返回, 原地修改
    ///   var span = grid.AsSpan();  // 批量操作
    /// </summary>
    public class FastGrid2D<T> : IEnumerable<T>
    {
        T[] data;

        // ───────────────────────────────
        //  属性
        // ───────────────────────────────

        public readonly int Width;
        public readonly int Height;
        public readonly int Length; // Width * Height

        /// <summary>底层 T[] 的直接引用。谨慎修改。</summary>
        public T[] Raw => data;

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public FastGrid2D(int width, int height)
        {
            if (width <= 0)  throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));

            Width  = width;
            Height = height;
            Length = width * height;
            data   = new T[Length];
        }

        /// <summary>创建并用指定值填充。</summary>
        public FastGrid2D(int width, int height, T fillValue) : this(width, height)
        {
            Fill(fillValue);
        }

        /// <summary>从已有数组包装（不复制，直接引用）。</summary>
        public FastGrid2D(int width, int height, T[] existingArray)
        {
            if (existingArray == null)
                throw new ArgumentNullException(nameof(existingArray));
            if (existingArray.Length != width * height)
                throw new ArgumentException($"Array length {existingArray.Length} != {width * height}");

            Width  = width;
            Height = height;
            Length = width * height;
            data   = existingArray;
        }

        // ───────────────────────────────
        //  访问器
        // ───────────────────────────────

        /// <summary>ref 索引器 — 支持原地修改 struct 字段。</summary>
        public ref T this[int x, int y] => ref data[y * Width + x];

        /// <summary>通过 flat index 访问。</summary>
        public ref T AtFlat(int index) => ref data[index];

        /// <summary>ref 返回访问器。</summary>
        public ref T At(int x, int y) => ref data[y * Width + x];

        /// <summary>安全获取（不抛异常，返回 default 如果越界）。</summary>
        public T GetSafe(int x, int y)
        {
            if (IsInBounds(x, y))
                return data[y * Width + x];
            return default;
        }

        /// <summary>安全设置（仅当坐标有效时）。</summary>
        public bool TrySet(int x, int y, T value)
        {
            if (!IsInBounds(x, y))
                return false;
            data[y * Width + x] = value;
            return true;
        }

        // ───────────────────────────────
        //  边界
        // ───────────────────────────────

        public bool IsInBounds(int x, int y)
            => (uint)x < (uint)Width && (uint)y < (uint)Height;

        public int FlatIndex(int x, int y) => y * Width + x;

        // ───────────────────────────────
        //  批量操作
        // ───────────────────────────────

        /// <summary>所有元素设为 value。</summary>
        public void Fill(T value)
        {
            Array.Fill(data, value);
        }

        /// <summary>所有元素设为 default。</summary>
        public void Clear()
        {
            Array.Clear(data, 0, Length);
        }

        /// <summary>从另一个同尺寸 FastGrid2D 复制数据。</summary>
        public void CopyFrom(FastGrid2D<T> source)
        {
            if (source.Width != Width || source.Height != Height)
                throw new ArgumentException("Grid dimensions mismatch");
            Array.Copy(source.data, data, Length);
        }

        /// <summary>将数据复制到目标数组。</summary>
        public void CopyTo(T[] destination, int destinationStartIndex = 0)
        {
            Array.Copy(data, 0, destination, destinationStartIndex, Length);
        }

        /// <summary>创建完全独立的克隆。</summary>
        public FastGrid2D<T> Clone()
        {
            var clone = new FastGrid2D<T>(Width, Height);
            Array.Copy(data, clone.data, Length);
            return clone;
        }

        // ───────────────────────────────
        //  Span / Memory
        // ───────────────────────────────

        public Span<T> AsSpan() => data.AsSpan();
        public Span<T> AsSpan(int start, int length) => data.AsSpan(start, length);
        public Memory<T> AsMemory() => data.AsMemory();

        /// <summary>获取某一行的 Span（y 固定，x 从 0 到 Width-1）。</summary>
        public Span<T> GetRowSpan(int y) => data.AsSpan(y * Width, Width);

        // ───────────────────────────────
        //  遍历
        // ───────────────────────────────

        public IEnumerator<T> GetEnumerator()
        {
            for (int i = 0; i < Length; i++)
                yield return data[i];
        }

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}
