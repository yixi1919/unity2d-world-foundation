namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// 3D 噪声接口。
    ///
    /// 用于 3D 洞穴密度图、体积雾、3D 域扭曲等。
    /// </summary>
    public interface INoise3D
    {
        /// <summary>在 (x, y, z) 处采样。典型范围 [-1, 1]。</summary>
        float Sample(float x, float y, float z);

        /// <summary>在 (x, y, z) 处采样，映射到 [0, 1]。</summary>
        float Sample01(float x, float y, float z);
    }
}
