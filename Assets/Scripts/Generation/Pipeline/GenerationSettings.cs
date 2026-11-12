using System;
using UnityEngine;

namespace RandomMap.Generation
{
    // ═══════════════════════════════════════
    //  Runtime Struct
    // ═══════════════════════════════════════

    /// <summary>
    /// 生成管线配置 — 轻量级运行时 struct。
    /// </summary>
    [Serializable]
    public struct GenerationConfig
    {
        /// <summary>协程模式下每帧最多生成几个 Chunk。</summary>
        public int ChunksPerFrame;

        /// <summary>最大同时生成数（多线程模式下）。</summary>
        public int MaxConcurrentJobs;

        /// <summary>Chunk 生成超时时间（秒）。</summary>
        public float GenerationTimeout;

        /// <summary>失败 Chunk 最大自动重试次数。</summary>
        public int MaxRetries;

        /// <summary>是否在生成过程中刷新 Chunk 优化标志。</summary>
        public bool RefreshFlagsPerPass;

        // ───────────────────────────────
        //  默认
        // ───────────────────────────────

        public static GenerationConfig Default => new GenerationConfig
        {
            ChunksPerFrame      = 2,
            MaxConcurrentJobs   = 4,
            GenerationTimeout   = 30f,
            MaxRetries          = 3,
            RefreshFlagsPerPass = false, // 仅在全部 Pass 完成后刷新一次
        };

        // ───────────────────────────────
        //  转换
        // ───────────────────────────────

        public static GenerationConfig FromSO(GenerationSettingsSO so)
        {
            return new GenerationConfig
            {
                ChunksPerFrame      = so.chunksPerFrame,
                MaxConcurrentJobs   = so.maxConcurrentJobs,
                GenerationTimeout   = so.generationTimeout,
                MaxRetries          = so.maxRetries,
                RefreshFlagsPerPass = so.refreshFlagsPerPass,
            };
        }
    }

    // ═══════════════════════════════════════
    //  ScriptableObject — Editor 配置
    // ═══════════════════════════════════════

    /// <summary>
    /// 生成管线设置 ScriptableObject。
    ///
    /// 创建: Assets → Create → RandomMap → Generation Settings
    /// </summary>
    [CreateAssetMenu(fileName = "GenerationSettings",
        menuName = "RandomMap/Generation Settings", order = 11)]
    public class GenerationSettingsSO : ScriptableObject
    {
        [Header("Async")]
        [Tooltip("协程模式下每帧最多生成几个 Chunk。")]
        [Min(1)]
        public int chunksPerFrame = 2;

        [Header("Multi-Threading")]
        [Tooltip("最大同时生成数。")]
        [Min(1)]
        public int maxConcurrentJobs = 4;

        [Tooltip("Chunk 生成超时时间（秒）。")]
        [Min(1f)]
        public float generationTimeout = 30f;

        [Header("Recovery")]
        [Tooltip("失败 Chunk 最大自动重试次数。")]
        [Min(0)]
        public int maxRetries = 3;

        [Header("Optimization")]
        [Tooltip("是否每 Pass 完成后刷新优化标志（IsEmpty/HasLiquid 等）。")]
        public bool refreshFlagsPerPass = false;

        // ───────────────────────────────
        //  转换
        // ───────────────────────────────

        public GenerationConfig ToConfig() => GenerationConfig.FromSO(this);
    }
}
