using System;

namespace RandomMap.Core
{
    /// <summary>
    /// 一个已放置的结构实例。
    ///
    /// StructureReservePass 生成所有实例并存入 StructureManifest。
    /// StructurePass 读取实例并调用对应的 IStructureGenerator。
    ///
    /// 为什么 Seed 独立存储:
    ///   Seed = WorldSeed ^ (uint)StructureType ^ instanceIndex
    ///   相同结构类型的不同实例拥有不同 seed，
    ///   确保同一世界中的两座 Cabin 有不同细节（木材排列/装饰差异）。
    ///   同时保持 deterministic（相同 world seed → 相同的 cabin 布局）。
    ///
    /// 为什么存 InstanceIndex 而非在 manifest 中查找:
    ///   生成器可能需要知道"这是世界中的第几个此类结构"来决定 variant。
    ///   例如第 0 座 Cabin 是 variant A，第 1 座是 variant B。
    ///
    /// 内存: 每个实例约 28 bytes（struct），1000 实例 ≈ 28 KB。
    /// </summary>
    [Serializable]
    public readonly struct StructureInstance : IEquatable<StructureInstance>
    {
        /// <summary>结构类型。</summary>
        public readonly StructureType Type;

        /// <summary>结构在世界中的包围盒（Block 坐标）。</summary>
        public readonly StructureBoundingBox Bounds;

        /// <summary>确定性种子。由 StructureReservePass 派生。</summary>
        public readonly int Seed;

        /// <summary>该类型结构中的序号（第 0 个、第 1 个…）。</summary>
        public readonly int InstanceIndex;
        public readonly string InstanceId;
        public readonly StructureTemplateSnapshot Template;
        public StructureBoundingBox ReservedBounds => Template == null ? Bounds : new StructureBoundingBox(
            Bounds.MinX + (int)Math.Floor(Math.Min(0,Template.VisualMin.x)),
            Bounds.MinY + (int)Math.Floor(Math.Min(0,Template.VisualMin.y)),
            Bounds.MinX + (int)Math.Ceiling(Math.Max(Template.Width,Template.VisualMax.x)),
            Bounds.MinY + (int)Math.Ceiling(Math.Max(Template.Height,Template.VisualMax.y)));

        // ───────────────────────────────
        //  构造
        // ───────────────────────────────

        public StructureInstance(
            StructureType type,
            StructureBoundingBox bounds,
            int seed,
            int instanceIndex,
            StructureTemplateSnapshot template = null,
            string instanceId = null)
        {
            Type          = type;
            Bounds        = bounds;
            Seed          = seed;
            InstanceIndex = instanceIndex;
            Template = template;
            InstanceId = instanceId ?? ContentIdentity.Hash($"{(ushort)type}:{bounds.MinX}:{bounds.MinY}:{seed}:{instanceIndex}");
        }

        // ───────────────────────────────
        //  相等
        // ───────────────────────────────

        public readonly bool Equals(StructureInstance other)
            => Type == other.Type && Bounds == other.Bounds && Seed == other.Seed;

        public override readonly bool Equals(object obj)
            => obj is StructureInstance si && Equals(si);

        public override readonly int GetHashCode()
            => unchecked((int)Type * 73856093 ^ Bounds.GetHashCode() ^ Seed);

        public static bool operator ==(StructureInstance a, StructureInstance b) => a.Equals(b);
        public static bool operator !=(StructureInstance a, StructureInstance b) => !a.Equals(b);

        public override readonly string ToString()
            => $"StructInst({Type}#{InstanceIndex} seed={Seed} {Bounds})";
    }
}
