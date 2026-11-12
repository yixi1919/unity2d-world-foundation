using System;
using UnityEngine;

namespace RandomMap.Generation.Noise
{
    /// <summary>
    /// 噪声类型枚举。
    /// </summary>
    public enum NoiseType
    {
        Perlin,
        FBM,
        Ridged,
        DomainWarp,
        Cellular,
        CellularInverted,
    }

    // ═══════════════════════════════════════
    //  Runtime Struct — Burst/Jobs 兼容
    // ═══════════════════════════════════════

    /// <summary>
    /// 噪声参数 — 轻量级运行时 struct。
    ///
    /// 从 NoiseSettingsSO 转换而来，用于在 Job System 或后台线程中使用。
    /// 零 GC 分配，Burst 兼容。
    /// </summary>
    [Serializable]
    public struct NoiseParams
    {
        public NoiseType Type;
        public int Seed;
        public float Frequency;
        public float Amplitude;
        public int Octaves;
        public float Lacunarity;
        public float Persistence;
        public float RidgePower;     // Ridged 专用
        public float WarpStrength;   // DomainWarp 专用
        public float WarpFrequency;  // DomainWarp 专用
        public CellularNoise2D.OutputMode CellularOutput;
        public CellularNoise2D.DistanceMode CellularDistance;

        /// <summary>从 ScriptableObject 创建。</summary>
        public static NoiseParams FromSO(NoiseSettingsSO so)
        {
            return new NoiseParams
            {
                Type              = so.type,
                Seed              = so.seed,
                Frequency         = so.frequency,
                Amplitude         = so.amplitude,
                Octaves           = so.octaves,
                Lacunarity        = so.lacunarity,
                Persistence       = so.persistence,
                RidgePower        = so.ridgePower,
                WarpStrength      = so.warpStrength,
                WarpFrequency     = so.warpFrequency,
                CellularOutput    = so.cellularOutput,
                CellularDistance  = so.cellularDistance,
            };
        }

        /// <summary>从参数构建 INoise2D 实现。</summary>
        public readonly INoise2D BuildNoise()
        {
            return Type switch
            {
                NoiseType.Perlin => new PerlinNoise2D(Seed, Frequency),
                NoiseType.FBM => new FBMModifier(
                    new PerlinNoise2D(Seed, 1f),
                    Octaves, Lacunarity, Persistence, Frequency, Amplitude),
                NoiseType.Ridged => new RidgedNoise(
                    new PerlinNoise2D(Seed, 1f),
                    Octaves, Lacunarity, RidgePower, Frequency),
                NoiseType.DomainWarp => DomainWarp.Create(
                    Seed, Frequency, WarpStrength, WarpFrequency),
                NoiseType.Cellular => new CellularNoise2D(
                    Seed, Frequency, CellularOutput, CellularDistance),
                NoiseType.CellularInverted => new CellularNoise2D(
                    // Inverted 在采样时处理：value = 1 - noise.Sample(x,y)
                    Seed, Frequency, CellularOutput, CellularDistance),
                _ => new PerlinNoise2D(Seed, Frequency),
            };
        }
    }

    // ═══════════════════════════════════════
    //  ScriptableObject — Editor 配置
    // ═══════════════════════════════════════

    /// <summary>
    /// 噪声配置 ScriptableObject。
    ///
    /// 在 Editor 中创建和调整，运行时转为 NoiseParams struct 供生成系统使用。
    ///
    /// 创建: Assets → Create → RandomMap → Noise Settings
    /// </summary>
    [CreateAssetMenu(fileName = "NoiseSettings", menuName = "RandomMap/Noise Settings", order = 10)]
    public class NoiseSettingsSO : ScriptableObject
    {
        [Header("Type")]
        public NoiseType type = NoiseType.FBM;

        [Header("Base")]
        [Tooltip("噪声种子。相同种子 + 相同参数 = 相同噪声输出。")]
        public int seed;

        [Tooltip("基础频率。越高 → 变化越密集。")]
        [Min(0.001f)]
        public float frequency = 0.05f;

        [Tooltip("输出振幅（强度）。")]
        public float amplitude = 1.0f;

        [Header("FBM / Ridged")]
        [Tooltip("叠加层数。仅 FBM / Ridged 有效。")]
        [Min(1)]
        public int octaves = 4;

        [Tooltip("频率倍增因子。> 1。")]
        [Min(1.01f)]
        public float lacunarity = 2.0f;

        [Tooltip("振幅衰减因子。0-1。")]
        [Range(0f, 1f)]
        public float persistence = 0.5f;

        [Header("Ridged")]
        [Tooltip("Ridge sharpening 指数。仅 Ridged 有效。")]
        [Min(0.5f)]
        public float ridgePower = 1.5f;

        [Header("Domain Warp")]
        [Tooltip("扭曲强度。仅 DomainWarp 有效。")]
        public float warpStrength = 15f;

        [Tooltip("扭曲噪声频率。")]
        public float warpFrequency = 0.1f;

        [Header("Cellular")]
        [Tooltip("输出模式。仅 Cellular 有效。")]
        public CellularNoise2D.OutputMode cellularOutput = CellularNoise2D.OutputMode.F1;

        [Tooltip("距离度量。仅 Cellular 有效。")]
        public CellularNoise2D.DistanceMode cellularDistance = CellularNoise2D.DistanceMode.Euclidean;

        // ───────────────────────────────
        //  转换
        // ───────────────────────────────

        /// <summary>转为运行时 struct。</summary>
        public NoiseParams ToParams() => NoiseParams.FromSO(this);

        /// <summary>构建噪声实例。</summary>
        public INoise2D BuildNoise() => ToParams().BuildNoise();
    }
}
