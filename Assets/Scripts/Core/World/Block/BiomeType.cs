namespace RandomMap.Core
{
    /// <summary>
    /// 生物群系类型（Terraria 风格横板 2D）。
    ///
    /// 设计原则：
    ///   - 群系是"列级"属性 —— 同一列从地表到地下属于同一群系
    ///   - 群系由超低频噪声决定（变化比地形慢 10-50 倍）
    ///   - 群系不存储在 BlockData 中（通过 seed+坐标确定性还原）
    ///   - 缓存到 ChunkBiomeData 供后续 Pass 查询
    ///
    /// 为什么按列存储而非按 Block：
    ///   在 Terraria 中，群系是水平方向的"条带" —— 森林带从地表延伸到地下。
    ///   地表是森林 → 地下也是森林群系（影响敌人/背景/掉落）。
    ///   按 Block 存储会浪费内存且语义不准确。
    ///
    /// 扩展性：
    ///   - 0-19: 地表群系
    ///   - 20-39: 地下变体
    ///   - 40-59: 困难模式群系
    ///   - 255: 未分配
    ///
    /// byte 底层类型（最多 256 种群系）。
    /// </summary>
    public enum BiomeType : byte
    {
        // ── 保留（向后兼容，旧代码可能引用） ──
        Plains    = 0,
        Forest    = 1,
        Desert    = 2,
        Mountain  = 3,
        Swamp     = 4,
        Tundra    = 5,
        Ocean     = 6,
        Jungle    = 7,
        Taiga     = 8,
        Savannah  = 9,

        // ── Terraria 风格群系（新增） ──
        /// <summary>雪原 — 寒冷气候，冰雪覆盖地表。</summary>
        Snow       = 10,

        /// <summary>腐化之地 — 紫色邪恶地带，独特敌人与资源。</summary>
        Corruption = 11,

        /// <summary>蘑菇地 — 稀有发光菌类生态。</summary>
        Mushroom   = 12,

        // ── 地下 ──
        Underground = 20,
        DeepCavern  = 21,
        Hell        = 22,

        // ── 特殊 ──
        /// <summary>未分配（全 Air 列 / 尚未执行 BiomePass）。</summary>
        None = 255,
    }
}
