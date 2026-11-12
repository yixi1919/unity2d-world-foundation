using RandomMap.Core;
using RandomMap.Generation;

namespace RandomMap.Generation.Structure.Generators
{
    /// <summary>
    /// 空结构生成器 — 用于未注册或未实现的结构类型。
    ///
    /// 为什么需要这个:
    ///   StructureRegistry.GetGenerator 对未注册类型抛出异常。
    ///   但在开发期间，可能有 StructureInstance 引用了尚未实现生成器的类型。
    ///   EmptyStructureGenerator 作为兜底，不做任何修改，仅 Log 警告。
    ///
    /// 线程安全: 无状态 struct，无副作用。
    /// </summary>
    public readonly struct EmptyStructureGenerator : IStructureGenerator
    {
        public StructureType Type => StructureType.None;

        public void Generate(ref ChunkGenerationContext ctx, StructureInstance instance)
        {
            UnityEngine.Debug.LogWarning(
                $"EmptyStructureGenerator: 结构 {instance} 没有注册生成器。跳过。");
        }
    }
}
