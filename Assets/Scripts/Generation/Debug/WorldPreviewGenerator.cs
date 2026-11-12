using System;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Noise;
using RandomMap.Generation.Passes;
using RandomMap.Generation.Noise;
using RandomMap.Generation.Structure;
using RandomMap.Generation.Structure.Generators;
using UnityEngine;

namespace RandomMap.Generation.Debug
{
    /// <summary>
    /// 世界预览生成器 — 一次性同步生成整个世界的所有 Chunk，用于整体观察。
    ///
    /// 挂载到场景中任意 GameObject 即可运行。
    /// 与 DebugWorldRenderer 配合使用可在 Scene 视图中查看:
    ///   - Biome 分布（群系覆盖层）
    ///   - Terrain 连续性（地表高度线）
    ///   - Structure 密度与 overlap（结构包围盒线框）
    ///   - Cave 效果（通过地表线 + 群系覆盖层观察）
    ///   - Chunk 边界 + 状态标记
    ///
    /// 不使用 streaming / load radius / active radius。
    /// WorldGenerationTester 保留用于未来 streaming 模式。
    ///
    /// 世界生成流程:
    ///   Phase 0a: WorldLayoutGenerator → WorldLayout（宏观 biome 区域）
    ///   Phase 0b: StructureReservePass → StructureManifest（使用 Layout 查询 biome）
    ///   Phase 1:  Pipeline.GenerateSync 遍历所有 Chunk
    ///     → BiomePass 查询 Layout + 噪声扰动 → Terrain → Cave → ... → Structure
    ///
    /// 管线执行顺序:
    ///   Biome(5) → Terrain(10) → Cave(100) → WormDigger(110) → CA(120) → Ore(200) → Surface(300) → Grass(350) → Structure(400)
    /// </summary>
    public class WorldPreviewGenerator : MonoBehaviour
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
        private int testSeed = 12345;

        [Header("World Dimensions")]
        [SerializeField]
        [Tooltip("世界宽度（Chunk 数）。")]
        [Min(1)]
        private int widthChunks = 64;

        [SerializeField]
        [Tooltip("世界高度（Chunk 数）。")]
        [Min(1)]
        private int heightChunks = 32;

        [SerializeField]
        [Tooltip("Chunk 宽度（Tile 数）。默认 32。")]
        [Min(8)]
        private int chunkSizeX = 32;

        [SerializeField]
        [Tooltip("Chunk 高度（Tile 数）。默认 32。")]
        [Min(8)]
        private int chunkSizeY = 32;

        [SerializeField]
        [Tooltip("世界原点是否居中。开启后 (0,0) 位于世界中心。")]
        private bool centerWorld = true;

        [Header("Generation")]
        [SerializeField]
        [Tooltip("生成过程中每多少 Chunk 输出一次进度日志。")]
        [Min(1)]
        private int progressLogInterval = 50;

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
            ws.SetDimensions(chunkSizeX, chunkSizeY, widthChunks, heightChunks);
            ws.SetCenterWorld(centerWorld);
            WorldSettings.Instance = ws;
            Settings = ws;

            UnityEngine.Debug.Log($"[Preview] WorldSettings: chunk={ws.ChunkSizeX}x{ws.ChunkSizeY}, " +
                      $"world={ws.WorldWidthInChunks}x{ws.WorldHeightInChunks} chunks " +
                      $"({ws.WorldWidthInBlocks}x{ws.WorldHeightInBlocks} blocks), " +
                      $"centerWorld={ws.CenterWorld}");

            // ── 2. WorldData ──
            Data = new WorldData(ws);
            UnityEngine.Debug.Log($"[Preview] WorldData: bounds={Data.Bounds}");

            // ── 3. WorldSeed ──
            WorldSeed = new WorldSeed(testSeed);
            UnityEngine.Debug.Log($"[Preview] WorldSeed: {WorldSeed}");

            // ── 4. 注册结构类型 ──
            RegisterStructures();

            // ── 5. Phase 0a: 生成 WorldLayout（宏观 biome 区域分布） ──
            WorldLayout layout = WorldLayoutGenerator.Generate(WorldSeed, Settings);
            Data.Layout = layout;
            UnityEngine.Debug.Log($"[Preview] WorldLayout: {layout}");

            // ── 6. Phase 0b: 世界级结构预留（使用 Layout 查询 biome） ──
            RunStructureReserve(layout);

            // ── 7. Pipeline + Passes（BiomePass 使用 Layout 驱动） ──
            Pipeline = new GenerationPipeline(ws, Data, WorldSeed);
            RegisterPasses(layout);

            UnityEngine.Debug.Log($"[Preview] Pipeline ready: {Pipeline}");
            UnityEngine.Debug.Log($"[Preview] Total chunks to generate: {Data.Bounds.TotalChunks}");
        }

        // ═══════════════════════════════════════
        //  Start — Phase 1: 批量同步生成
        // ═══════════════════════════════════════

        void Start()
        {
            TotalChunks = Data.Bounds.TotalChunks;
            SuccessCount = 0;
            FailCount   = 0;

            var bounds   = Data.Bounds;
            var sw       = System.Diagnostics.Stopwatch.StartNew();
            int total    = TotalChunks;
            int lastLog  = 0;

            UnityEngine.Debug.Log($"[Preview] === Starting batch generation of {total} chunks ===");

            for (int cy = bounds.ChunkMinY; cy < bounds.ChunkMaxY; cy++)
            {
                for (int cx = bounds.ChunkMinX; cx < bounds.ChunkMaxX; cx++)
                {
                    var chunk = new ChunkCoordinate(cx, cy);
                    try
                    {
                        Pipeline.GenerateSync(chunk);
                        SuccessCount++;
                    }
                    catch (Exception ex)
                    {
                        UnityEngine.Debug.LogError($"[Preview] Failed: {chunk}: {ex.Message}");
                        FailCount++;
                    }

                    // 进度日志
                    int done = SuccessCount + FailCount;
                    if (done - lastLog >= progressLogInterval)
                    {
                        lastLog = done;
                        float pct = (float)done / total * 100f;
                        UnityEngine.Debug.Log($"[Preview] Progress: {done}/{total} ({pct:F0}%) " +
                                  $"— {sw.Elapsed.TotalSeconds:F1}s");
                    }
                }
            }

            sw.Stop();
            GenerationTimeMs = (float)sw.Elapsed.TotalMilliseconds;
            IsComplete = true;

            // ── 汇总统计 ──
            long totalBlocks = (long)total * Settings.TilesPerChunk;
            int solidBlocks = CountSolidBlocks();
            int totalStructures = Data.StructureManifest?.TotalCount ?? 0;

            UnityEngine.Debug.Log($"[Preview] === Generation Complete ===");
            UnityEngine.Debug.Log($"[Preview] Chunks: {SuccessCount} ok, {FailCount} failed, " +
                      $"{Data.LoadedChunkCount} loaded");
            UnityEngine.Debug.Log($"[Preview] Blocks: {solidBlocks} solid / {totalBlocks} total " +
                      $"({(float)solidBlocks / totalBlocks * 100f:F1}%)");
            UnityEngine.Debug.Log($"[Preview] Structures: {totalStructures} total");
            LogStructureDetails();
            UnityEngine.Debug.Log($"[Preview] Time: {GenerationTimeMs:F0}ms " +
                      $"({GenerationTimeMs / 1000f:F1}s, " +
                      $"{GenerationTimeMs / total:F1}ms/chunk)");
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

            UnityEngine.Debug.Log($"[Preview] Registered {StructureRegistry.RegisteredTypes.Count} structure types.");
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
            var sb = new System.Text.StringBuilder("[Preview] StructureManifest: ");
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
                UnityEngine.Debug.Log("[Preview] No structures placed.");
                return;
            }

            // 按类型统计并计算包围盒范围
            var counts = manifest.CountByType();
            foreach (var kv in counts)
            {
                // 收集该类型的所有结构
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

                UnityEngine.Debug.Log($"[Preview]   {kv.Key}×{kv.Value}: " +
                          $"Y[{minY},{maxY}), size {minW}-{maxW}");
            }
        }
    }
}
