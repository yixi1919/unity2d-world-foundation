using System;
using System.Collections.Generic;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Noise;
using RandomMap.Generation.Passes;
//using RandomMap.Generation.Noise;
using RandomMap.Generation.Structure;
using RandomMap.Generation.Structure.Generators;
using UnityEngine;

namespace RandomMap.Generation.Debug
{
    /// <summary>
    /// 静态大世界生成测试器 — 一次性同步生成一个大区域，用于观察世界整体形态。
    ///
    /// 挂载到场景中任意 GameObject 即可运行。
    /// 与 DebugWorldRenderer 配合使用可在 Scene 视图中查看:
    ///   - Biome 分布（群系覆盖层）
    ///   - Terrain 连续性（地表高度线）
    ///   - Structure 密度与 overlap（结构包围盒线框）
    ///   - Cave 效果（通过地表线 + 群系覆盖层观察）
    ///   - Chunk 边界
    ///
    /// 不使用 streaming / load radius / active radius / 生命周期转换。
    /// 所有 Chunk 生成后统一保持 Ready 状态。
    ///
    /// 世界生成流程:
    ///   Phase 0a: WorldLayoutGenerator → WorldLayout（宏观 biome 区域）
    ///   Phase 0b: StructureReservePass → StructureManifest（使用 Layout 查询 biome）
    ///   Phase 1:  Pipeline.GenerateSync 遍历区域内所有 Chunk
    ///     → BiomePass 查询 Layout + 噪声扰动 → Terrain → Cave → ... → Structure
    ///
    /// 管线执行顺序:
    ///   Biome(5) → Terrain(10) → Cave(100) → WormDigger(110) → CA(120) → Ore(200) → Surface(300) → Grass(350) → Structure(400)
    /// </summary>
    public class WorldGenerationTester : MonoBehaviour
    {
        // ───────────────────────────────
        //  公开（供 DebugWorldRenderer 读取）
        // ───────────────────────────────

        public WorldData Data { get; private set; }
        public WorldSettings Settings { get; private set; }
        public GenerationPipeline Pipeline { get; private set; }
        public WorldSeed WorldSeed { get; private set; }

        // ───────────────────────────────
        //  Inspector 配置
        // ───────────────────────────────

        [Header("Seed")]
        [SerializeField]
        [Tooltip("世界生成种子。改变此值可快速测试不同地形。")]
        private int testSeed = 123456;

        [Header("Generation Area")]
        [SerializeField]
        [Tooltip("生成半径（Chunk 数）。实际生成 (2*radius+1)^2 个 Chunk。")]
        [Range(4, 64)]
        private int generateRadius = 24;

        [Header("Generation")]
        [SerializeField]
        [Tooltip("生成过程中每多少 Chunk 输出一次进度日志。")]
        [Min(1)]
        private int progressLogInterval = 200;

        [Header("Debug")]
        [SerializeField]
        [Tooltip("启用逐 Chunk 逐 Pass 的 block 统计输出。会产生大量日志，仅调试时开启。")]
        private bool debugGeneration;

        // ───────────────────────────────
        //  统计
        // ───────────────────────────────

        public int TotalChunks { get; private set; }
        public int SuccessCount { get; private set; }
        public int FailCount { get; private set; }
        public float GenerationTimeMs { get; private set; }
        public bool IsComplete { get; private set; }

        // ═══════════════════════════════════════
        //  Awake — 构建基础设施 + Phase 0
        // ═══════════════════════════════════════

        void Awake()
        {
            // ── 0. Debug ──
            ChunkGenerationDebugger.Enabled = debugGeneration;
            if (debugGeneration)
                ChunkGenerationDebugger.Log = msg => UnityEngine.Debug.Log(msg);

            // ── 1. WorldSettings ──
            var ws = ScriptableObject.CreateInstance<WorldSettings>();
            ws.SetCenterWorld(true);
            WorldSettings.Instance = ws;
            Settings = ws;

            UnityEngine.Debug.Log($"[Tester] WorldSettings: chunk={ws.ChunkSizeX}x{ws.ChunkSizeY}, " +
                      $"world={ws.WorldWidthInChunks}x{ws.WorldHeightInChunks} chunks, " +
                      $"centerWorld={ws.CenterWorld}");

            // ── 2. WorldData ──
            Data = new WorldData(ws);
            UnityEngine.Debug.Log($"[Tester] WorldData: bounds={Data.Bounds}");

            // ── 3. WorldSeed ──
            WorldSeed = new WorldSeed(testSeed);
            UnityEngine.Debug.Log($"[Tester] WorldSeed: {WorldSeed}");

            // ── 4. 注册结构类型 ──
            RegisterStructures();

            // ── 5. Phase 0a: 生成 WorldLayout（宏观 biome 区域分布） ──
            WorldLayout layout = WorldLayoutGenerator.Generate(WorldSeed, Settings);
            Data.Layout = layout;
            UnityEngine.Debug.Log($"[Tester] WorldLayout: {layout}");

            // ── 6. Phase 0b: 世界级结构预留（使用 Layout 查询 biome） ──
            RunStructureReserve(layout);

            // ── 7. Pipeline + Passes（BiomePass 使用 Layout 驱动） ──
            Pipeline = new GenerationPipeline(ws, Data, WorldSeed);
            RegisterPasses(layout);

            UnityEngine.Debug.Log($"[Tester] Pipeline ready: {Pipeline}");
        }

        // ═══════════════════════════════════════
        //  Start — Phase 1: 批量同步生成
        // ═══════════════════════════════════════

        void Start()
        {
            var bounds = Data.Bounds;
            int r = generateRadius;

            // 将生成范围限制在世界边界内
            int minCX = Math.Max(-r, bounds.ChunkMinX);
            int maxCX = Math.Min(r, bounds.ChunkMaxX - 1);
            int minCY = Math.Max(-r, bounds.ChunkMinY);
            int maxCY = Math.Min(r, bounds.ChunkMaxY - 1);

            int countX = maxCX - minCX + 1;
            int countY = maxCY - minCY + 1;
            TotalChunks = countX * countY;
            SuccessCount = 0;
            FailCount   = 0;

            var sw = System.Diagnostics.Stopwatch.StartNew();
            int lastLog = 0;

            UnityEngine.Debug.Log($"[Tester] === Generating {countX}x{countY} chunks " +
                      $"(range X[{minCX},{maxCX}] Y[{minCY},{maxCY}], total={TotalChunks}) ===");

            for (int cy = minCY; cy <= maxCY; cy++)
            {
                for (int cx = minCX; cx <= maxCX; cx++)
                {
                    var chunk = new ChunkCoordinate(cx, cy);
                    try
                    {
                        Pipeline.GenerateSync(chunk);
                        SuccessCount++;
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogError($"[Tester] Failed: {chunk}: {ex.Message}");
                        FailCount++;
                    }

                    int done = SuccessCount + FailCount;
                    if (done - lastLog >= progressLogInterval)
                    {
                        lastLog = done;
                        float pct = (float)done / TotalChunks * 100f;
                        UnityEngine.Debug.Log($"[Tester] Progress: {done}/{TotalChunks} ({pct:F0}%) " +
                                  $"— {sw.Elapsed.TotalSeconds:F1}s");
                    }
                }
            }

            sw.Stop();
            GenerationTimeMs = (float)sw.Elapsed.TotalMilliseconds;
            IsComplete = true;

            // ── 汇总统计 ──
            LogGenerationSummary();
        }

        // ═══════════════════════════════════════
        //  Update — 仅保留调试输入 / camera 浏览
        // ═══════════════════════════════════════

        void Update()
        {
            // 静态观察模式：不驱动任何 streaming / 生命周期逻辑。
            // Chunk 保持 Ready 状态，DebugWorldRenderer 负责可视化。
        }

        // ═══════════════════════════════════════
        //  Pass 注册
        // ═══════════════════════════════════════

        void RegisterPasses(WorldLayout layout)
        {
            WorldGenerationProfile.Register(Pipeline, Data, WorldSeed, layout);
        }

        // ═══════════════════════════════════════
        //  结构注册
        // ═══════════════════════════════════════

        void RegisterStructures()
        {
            StructureRegistry.Register(
                StructurePlacementConfig.SmallCabin,
                new SmallCabinGenerator());

            StructureRegistry.Register(
                StructurePlacementConfig.Ruin,
                new RuinGenerator());

            StructureRegistry.Register(
                StructurePlacementConfig.DungeonEntrance,
                new DungeonEntranceGenerator());

            StructureTemplateLibrary.RegisterSamples();

            UnityEngine.Debug.Log($"[Tester] Registered {StructureRegistry.RegisteredTypes.Count} structure types.");
        }

        // ═══════════════════════════════════════
        //  Phase 0: 结构预留
        // ═══════════════════════════════════════

        void RunStructureReserve(WorldLayout layout)
        {
            // 地形噪声仍需要用于地表高度预测
            INoise2D terrainNoise = WorldGenerationProfile.TerrainNoise(WorldSeed.IntSeed);

            // 使用 Layout 版本：直接查询 layout.GetBiomeAt(worldX) 替代噪声→BiomeBand 映射
            var manifest = StructureReservePass.Execute(
                WorldSeed, Settings,
                layout,
                terrainNoise);

            Data.StructureManifest = manifest;

            var counts = manifest.CountByType();
            var sb = new System.Text.StringBuilder("[Tester] StructureManifest: ");
            bool first = true;
            foreach (var kv in counts)
            {
                if (!first) sb.Append(", ");
                sb.Append($"{kv.Key}×{kv.Value}");
                first = false;
            }
            UnityEngine.Debug.Log(sb.ToString());
        }

        // ═══════════════════════════════════════
        //  统计
        // ═══════════════════════════════════════

        void LogGenerationSummary()
        {
            int total = TotalChunks;
            long totalBlocks = (long)total * Settings.TilesPerChunk;
            int solidBlocks = CountSolidBlocks();
            int totalStructures = Data.StructureManifest?.TotalCount ?? 0;

            UnityEngine.Debug.Log($"[Tester] === Generation Complete ===");
            UnityEngine.Debug.Log($"[Tester] Chunks: {SuccessCount} ok, {FailCount} failed, " +
                      $"{Data.LoadedChunkCount} loaded");
            UnityEngine.Debug.Log($"[Tester] Area: {generateRadius} radius → " +
                      $"{2 * generateRadius + 1}x{2 * generateRadius + 1} chunks, " +
                      $"{totalBlocks} blocks total");
            UnityEngine.Debug.Log($"[Tester] Blocks: {solidBlocks} solid / {totalBlocks} total " +
                      $"({(float)solidBlocks / totalBlocks * 100f:F1}%)");
            UnityEngine.Debug.Log($"[Tester] Structures: {totalStructures} total");
            LogStructureDetails();
            LogBiomeDistribution();
            UnityEngine.Debug.Log($"[Tester] Time: {GenerationTimeMs:F0}ms " +
                      $"({GenerationTimeMs / 1000f:F1}s, " +
                      $"{GenerationTimeMs / total:F1}ms/chunk)");
        }

        int CountSolidBlocks()
        {
            int count = 0;
            foreach (var chunk in Data.LoadedChunks)
            {
                var raw = chunk.Blocks.Raw;
                for (int i = 0; i < raw.Length; i++)
                    if (raw[i].typeId != 0)
                        count++;
            }
            return count;
        }

        void LogStructureDetails()
        {
            var manifest = Data.StructureManifest;
            if (manifest == null || manifest.TotalCount == 0)
            {
                UnityEngine.Debug.Log("[Tester] No structures placed.");
                return;
            }

            var counts = manifest.CountByType();
            foreach (var kv in counts)
            {
                int minY = int.MaxValue, maxY = int.MinValue;
                int minW = int.MaxValue, maxW = int.MinValue;

                for (int i = 0; i < manifest.TotalCount; i++)
                {
                    var inst = manifest.AllStructures[i];
                    if (inst.Type != kv.Key) continue;
                    if (inst.Bounds.MinY < minY) minY = inst.Bounds.MinY;
                    if (inst.Bounds.MaxY > maxY) maxY = inst.Bounds.MaxY;
                    int w = inst.Bounds.Width;
                    if (w < minW) minW = w;
                    if (w > maxW) maxW = w;
                }

                UnityEngine.Debug.Log($"[Tester]   {kv.Key}×{kv.Value}: " +
                          $"Y[{minY},{maxY}), size {minW}-{maxW}");
            }
        }

        void LogBiomeDistribution()
        {
            var biomeCounts = new Dictionary<BiomeType, int>();
            long totalBiomeTiles = 0;

            foreach (var chunk in Data.LoadedChunks)
            {
                var biomeData = chunk.BiomeData;
                if (biomeData == null) continue;

                for (int i = 0; i < biomeData.Length; i++)
                {
                    var b = biomeData[i];
                    if (b == BiomeType.None) continue;
                    biomeCounts.TryGetValue(b, out int c);
                    biomeCounts[b] = c + 1;
                    totalBiomeTiles++;
                }
            }

            if (totalBiomeTiles == 0) return;

            var sb = new System.Text.StringBuilder("[Tester] Biome distribution: ");
            bool first = true;
            foreach (var kv in biomeCounts)
            {
                if (!first) sb.Append(", ");
                sb.Append($"{kv.Key}×{kv.Value} ({(float)kv.Value / totalBiomeTiles * 100f:F1}%)");
                first = false;
            }
            UnityEngine.Debug.Log(sb.ToString());
        }
    }
}
