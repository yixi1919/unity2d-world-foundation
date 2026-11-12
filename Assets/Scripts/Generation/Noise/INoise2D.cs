namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// 2D 噪声接口。
    ///
    /// 所有 2D 噪声实现此接口。可以嵌套组合（如 FBM 包裹 Perlin）。
    ///
    /// 约定：
    ///   - Sample 返回范围约 [-1, 1]（具体范围取决于实现）
    ///   - Sample01 返回范围 [0, 1]，由 Sample 映射
    ///   - 坐标使用世界绝对坐标（非 Chunk 局部坐标）以保证 Chunk 边界连续
    ///
    /// Burst 兼容设计：
    ///   - 接口 + struct 实现 → constrained call，无虚调用开销
    ///   - 全部方法无 GC 分配
    /// </summary>
    public interface INoise2D
    {
        /// <summary>在 (x, y) 处采样。典型范围 [-1, 1]。</summary>
        float Sample(float x, float y);

        /// <summary>在 (x, y) 处采样，映射到 [0, 1]。</summary>
        float Sample01(float x, float y);
    }
}
