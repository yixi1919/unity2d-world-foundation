using System;
using System.Runtime.InteropServices;

namespace RandomMap.Core
{
    /// <summary>
    /// 单个 World Block 的完整数据。
    ///
    /// 内存布局（7 字节 + 1 字节 padding = 8 字节）：
    ///   typeId:      2B  — BlockType
    ///   wallId:      1B  — WallType, 0=无
    ///   liquidId:    1B  — LiquidType, 0=无
    ///   liquidLevel: 1B  — 0-255 液体量
    ///   flags:       1B  — 实例级标志
    ///   variant:     1B  — 视觉变体 (0-255)
    ///
    /// 设计要点：
    ///   - Struct 避免堆分配，数组内联存储。
    ///   - 字段直接暴露（非属性），允许 ref 返回后原地修改。
    ///   - default(BlockData) = 全零 = Air + 无墙 + 无液体 = 有效默认值。
    /// </summary>
    [Serializable]
    [StructLayout(LayoutKind.Sequential)]
    public struct BlockData : IEquatable<BlockData>
    {
        /// <summary>主方块类型。0 = Air。</summary>
        public ushort typeId;

        /// <summary>墙壁类型。0 = None。</summary>
        public byte wallId;

        /// <summary>液体类型。0 = None。</summary>
        public byte liquidId;

        /// <summary>液体量 (0-255)。0 = 空，255 = 满。</summary>
        public byte liquidLevel;

        /// <summary>实例标志。</summary>
        public byte flags;

        /// <summary>视觉变体 / 子类型索引 (0-255)。用于纹理变化、朝向等。</summary>
        public byte variant;

        // ───────────────────────────────
        //  便捷属性
        // ───────────────────────────────

        public BlockType Type
        {
            readonly get => (BlockType)typeId;
            set => typeId = (ushort)value;
        }

        public WallType Wall
        {
            readonly get => (WallType)wallId;
            set => wallId = (byte)value;
        }

        public LiquidType Liquid
        {
            readonly get => (LiquidType)liquidId;
            set => liquidId = (byte)value;
        }

        public BlockFlags Flags
        {
            readonly get => (BlockFlags)flags;
            set => flags = (byte)value;
        }

        // ───────────────────────────────
        //  查询
        // ───────────────────────────────

        public readonly bool IsAir          => typeId == 0;
        public readonly bool HasWall        => wallId != 0;
        public readonly bool HasLiquid      => liquidId != 0;
        public readonly bool IsFullLiquid   => liquidId != 0 && liquidLevel == 255;

        public readonly bool HasFlag(BlockFlags flag) => (flags & (byte)flag) != 0;
        public void SetFlag(BlockFlags flag)   => flags |= (byte)flag;
        public void ClearFlag(BlockFlags flag) => flags &= (byte)~((byte)flag);

        // ───────────────────────────────
        //  工厂
        // ───────────────────────────────

        public static BlockData Create(BlockType type)
        {
            return new BlockData { typeId = (ushort)type };
        }

        public static BlockData CreateWithWall(BlockType type, WallType wall)
        {
            return new BlockData
            {
                typeId = (ushort)type,
                wallId = (byte)wall,
            };
        }

        public static BlockData CreateLiquid(LiquidType liquid, byte level)
        {
            return new BlockData
            {
                liquidId = (byte)liquid,
                liquidLevel = level,
            };
        }

        public static readonly BlockData Air = default;

        // ───────────────────────────────
        //  相等
        // ───────────────────────────────

        public readonly bool Equals(BlockData other)
        {
            return typeId == other.typeId
                && wallId == other.wallId
                && liquidId == other.liquidId
                && liquidLevel == other.liquidLevel
                && flags == other.flags
                && variant == other.variant;
        }

        public override readonly bool Equals(object obj)
            => obj is BlockData b && Equals(b);

        public override readonly int GetHashCode()
        {
            unchecked
            {
                int hash = typeId;
                hash = (hash * 397) ^ wallId;
                hash = (hash * 397) ^ liquidId;
                hash = (hash * 397) ^ liquidLevel;
                hash = (hash * 397) ^ flags;
                hash = (hash * 397) ^ variant;
                return hash;
            }
        }

        public static bool operator ==(BlockData a, BlockData b) => a.Equals(b);
        public static bool operator !=(BlockData a, BlockData b) => !a.Equals(b);

        // ───────────────────────────────
        //  调试
        // ───────────────────────────────

        public override readonly string ToString()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(Type.ToString());
            if (HasWall) sb.Append($"+Wall({Wall})");
            if (HasLiquid) sb.Append($"+{Liquid}({liquidLevel})");
            if (flags != 0) sb.Append($" [{((BlockFlags)flags)}]");
            return sb.ToString();
        }
    }
}
