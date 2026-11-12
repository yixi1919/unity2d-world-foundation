using RandomMap.Core;
using RandomMap.Generation;
using UnityEngine;

namespace RandomMap.Generation.Debug
{
    /// <summary>
    /// 调试渲染器 — 在 Scene 视图中使用 Gizmos 可视化世界生成数据。
    ///
    /// 功能:
    ///   - Chunk 边界线框
    ///   - 世界原点坐标线
    ///   - Chunk 坐标标签
    ///   - 群系覆盖层（半透明垂直条带 + 混合渐变）
    ///   - 群系噪声曲线
    ///   - 地表高度线段
    ///   - 结构包围盒线框
    ///
    /// 静态观察模式：不显示 streaming 状态颜色。
    /// 所有 Chunk 统一为 Ready 状态。
    ///
    /// 使用:
    ///   与 WorldGenerationTester 挂载到同一 GameObject。
    ///   进入 Play Mode 后，打开 Scene 视图即可看到调试可视化。
    /// </summary>
    [ExecuteAlways]
    public class DebugWorldRenderer : MonoBehaviour
    {
        // ───────────────────────────────
        //  引用
        // ───────────────────────────────

        WorldData worldData;
        WorldSettings settings;
        float tileSize = 1f;

        // ───────────────────────────────
        //  Inspector 开关
        // ───────────────────────────────

        [Header("Chunk Bounds")]
        [SerializeField]
        [Tooltip("绘制 Chunk 边界线框。")]
        bool drawChunkBounds = true;

        [SerializeField]
        [Tooltip("Chunk 边界线颜色。")]
        Color chunkBoundsColor = new Color(0.5f, 0.5f, 0.5f, 0.6f);

        [Header("World Origin")]
        [SerializeField]
        [Tooltip("绘制世界原点十字线。")]
        bool drawWorldOrigin = true;

        [SerializeField]
        [Tooltip("世界原点十字线半长（世界单位）。")]
        float originLineLength = 500f;

        [Header("Labels")]
        [SerializeField]
        [Tooltip("在 Chunk 中心绘制坐标标签。")]
        bool drawLabels = true;

        [Header("Biome")]
        [SerializeField]
        [Tooltip("绘制半透明垂直条带表示每列群系。混合区显示渐变色。")]
        bool drawBiomeOverlay = true;

        [SerializeField]
        [Tooltip("群系覆盖层 Alpha 透明度。")]
        [Range(0f, 1f)]
        float biomeOverlayAlpha = 0.2f;

        [Header("Biome Noise")]
        [SerializeField]
        [Tooltip("绘制群系噪声曲线（原始噪声值沿 X 轴变化）。")]
        bool drawNoiseCurve = true;

        [SerializeField]
        [Tooltip("噪声曲线绘制的世界 Y 坐标。")]
        float noiseCurveY = -5f;

        [SerializeField]
        [Tooltip("噪声曲线颜色。")]
        Color noiseCurveColor = new Color(1f, 0.5f, 0f, 0.8f);

        [Header("Surface")]
        [SerializeField]
        bool drawSurfaceLine = true;

        [SerializeField]
        Color surfaceLineColor = Color.magenta;

        [Header("Structures")]
        [SerializeField]
        [Tooltip("绘制结构包围盒线框。按 StructureType 着色。")]
        bool drawStructureBounds = true;

        [Header("World Layout")]
        [SerializeField]
        [Tooltip("绘制 WorldLayout Primary 区域半透明色带。")]
        bool drawLayoutBands = true;

        [SerializeField]
        [Tooltip("Layout 区域色带 Alpha。")]
        [Range(0f, 1f)]
        float layoutBandAlpha = 0.12f;

        [SerializeField]
        [Tooltip("绘制 WorldLayout 区域边界线。")]
        bool drawLayoutBoundaries = true;

        [SerializeField]
        [Tooltip("Layout 区域边界线颜色。")]
        Color layoutBoundaryColor = Color.white;

        [SerializeField]
        [Tooltip("绘制 Secondary 生态覆盖 — 标记 secondary 取代 primary 的列。")]
        bool drawSecondaryRegions = true;

        [SerializeField]
        [Tooltip("Secondary 标记 Alpha。")]
        [Range(0f, 1f)]
        float secondaryAlpha = 0.35f;

        [SerializeField]
        [Tooltip("绘制生态规则图例（显示各 Secondary 的字段范围）。")]
        bool drawEcologyLegend = true;

        [SerializeField]
        [Tooltip("绘制出生点标记。")]
        bool drawSpawnMarker = true;

        [SerializeField]
        [Tooltip("出生点标记颜色。")]
        Color spawnMarkerColor = new Color(1f, 0.85f, 0f);

        [SerializeField]
        [Tooltip("绘制地牢位置标记。")]
        bool drawDungeonMarker = true;

        [SerializeField]
        [Tooltip("地牢标记颜色。")]
        Color dungeonMarkerColor = new Color(0.8f, 0.2f, 0.2f);

        // ═══════════════════════════════════════
        //  初始化
        // ═══════════════════════════════════════

        void Awake()
        {
            CacheReferences();
        }

        void OnEnable()
        {
            CacheReferences();
        }

        void CacheReferences()
        {
            // 优先尝试 RuntimeBootstrap（流式加载模式）
            var bootstrap = GetComponent<RandomMap.Runtime.RuntimeBootstrap>();
            if (bootstrap != null && bootstrap.Data != null)
            {
                worldData = bootstrap.Data;
                settings = bootstrap.Settings;
                tileSize = settings.TileSize;
                return;
            }

            // 其次尝试 WorldGenerationTester（静态观察模式）
            var tester = GetComponent<WorldGenerationTester>();
            if (tester != null && tester.Data != null)
            {
                worldData = tester.Data;
                settings = tester.Settings;
                tileSize = settings.TileSize;
                return;
            }

            // 最后回退到 WorldPreviewGenerator
            var preview = GetComponent<WorldPreviewGenerator>();
            if (preview != null && preview.Data != null)
            {
                worldData = preview.Data;
                settings = preview.Settings;
                tileSize = settings.TileSize;
            }
        }

        // ═══════════════════════════════════════
        //  Gizmos
        // ═══════════════════════════════════════

        void OnDrawGizmos()
        {
            if (worldData == null)
            {
                CacheReferences();
                if (worldData == null) return;
            }

            if (drawLayoutBands || drawLayoutBoundaries)
                DrawLayoutOverlay();

            if (drawSecondaryRegions)
                DrawSecondaryOverlay();

            if (drawSpawnMarker)
                DrawSpawnMarker();

            if (drawDungeonMarker)
                DrawDungeonMarker();

            if (drawChunkBounds)
                DrawChunkBounds();

            if (drawStructureBounds)
                DrawStructureBoundingBoxes();

            if (drawBiomeOverlay)
                DrawBiomeOverlay();

            if (drawNoiseCurve)
                DrawNoiseCurve();

            if (drawWorldOrigin)
                DrawWorldOrigin();

            if (drawSurfaceLine)
                DrawSurfaceLine();
        }

        // ═══════════════════════════════════════
        //  Chunk 边界
        // ═══════════════════════════════════════

        void DrawChunkBounds()
        {
            Color borderColor = chunkBoundsColor;
            Color diagColor = new Color(borderColor.r, borderColor.g, borderColor.b, 0.15f);

            foreach (var chunk in worldData.LoadedChunks)
            {
                var bounds = chunk.Bounds;

                float x0 = bounds.BlockMinX * tileSize;
                float x1 = bounds.BlockMaxX * tileSize;
                float y0 = bounds.BlockMinY * tileSize;
                float y1 = bounds.BlockMaxY * tileSize;

                Vector3 bl = new Vector3(x0, y0, 0f);
                Vector3 br = new Vector3(x1, y0, 0f);
                Vector3 tr = new Vector3(x1, y1, 0f);
                Vector3 tl = new Vector3(x0, y1, 0f);

                Gizmos.color = borderColor;
                Gizmos.DrawLine(bl, br);
                Gizmos.DrawLine(br, tr);
                Gizmos.DrawLine(tr, tl);
                Gizmos.DrawLine(tl, bl);

                Gizmos.color = diagColor;
                Gizmos.DrawLine(bl, tr);
                Gizmos.DrawLine(br, tl);
            }
        }

        // ═══════════════════════════════════════
        //  Biome 覆盖层
        // ═══════════════════════════════════════

        void DrawBiomeOverlay()
        {
            float z = -0.15f;

            foreach (var chunk in worldData.LoadedChunks)
            {
                var biomeData = chunk.BiomeData;
                if (biomeData == null)
                    continue;

                var bounds = chunk.Bounds;
                float chunkMinY = bounds.BlockMinY * tileSize;
                float chunkMaxY = bounds.BlockMaxY * tileSize;
                float halfHeight = (chunkMaxY - chunkMinY) * 0.5f;
                float centerY = chunkMinY + halfHeight;
                float halfWidth = tileSize * 0.5f;
                Vector3 stripSize = new Vector3(tileSize, chunkMaxY - chunkMinY, 0.05f);

                for (int lx = 0; lx < biomeData.Length; lx++)
                {
                    BiomeType biome = biomeData[lx];
                    if (biome == BiomeType.None)
                        continue;

                    float worldX = bounds.BlockMinX + lx;
                    Vector3 center = new Vector3(
                        worldX * tileSize + halfWidth,
                        centerY,
                        z);

                    Color primaryColor = GetBiomeColor(biome);
                    BiomeType blendTo   = biomeData.BlendTo[lx];
                    float blendWeight   = biomeData.BlendWeights[lx];

                    Color displayColor;
                    if (blendTo != BiomeType.None && blendWeight > 0f)
                    {
                        Color secondaryColor = GetBiomeColor(blendTo);
                        displayColor = Color.Lerp(primaryColor, secondaryColor, blendWeight);
                    }
                    else
                    {
                        displayColor = primaryColor;
                    }

                    Gizmos.color = new Color(
                        displayColor.r, displayColor.g, displayColor.b, biomeOverlayAlpha);

                    Gizmos.DrawCube(center, stripSize);
                }
            }
        }

        // ═══════════════════════════════════════
        //  群系噪声曲线
        // ═══════════════════════════════════════

        void DrawNoiseCurve()
        {
            float y = noiseCurveY;

            foreach (var chunk in worldData.LoadedChunks)
            {
                var biomeData = chunk.BiomeData;
                if (biomeData == null)
                    continue;

                var bounds = chunk.Bounds;

                for (int lx = 0; lx < biomeData.Length - 1; lx++)
                {
                    float n0 = biomeData.NoiseValues[lx];
                    float n1 = biomeData.NoiseValues[lx + 1];

                    float noiseScale = 10f;
                    float wy0 = y + n0 * noiseScale;
                    float wy1 = y + n1 * noiseScale;

                    float wx0 = (bounds.BlockMinX + lx) * tileSize + tileSize * 0.5f;
                    float wx1 = (bounds.BlockMinX + lx + 1) * tileSize + tileSize * 0.5f;

                    Color col0;
                    Color col1;
                    BiomeType b0 = biomeData[lx];
                    BiomeType b1 = biomeData[lx + 1];
                    if (b0 == b1)
                    {
                        col0 = GetBiomeColor(b0);
                        col1 = col0;
                    }
                    else
                    {
                        col0 = GetBiomeColor(b0);
                        col1 = GetBiomeColor(b1);
                    }

                    Gizmos.color = noiseCurveColor;
                    Gizmos.DrawLine(
                        new Vector3(wx0, wy0, -0.25f),
                        new Vector3(wx1, wy1, -0.25f));

                    if (b0 != b1)
                    {
                        float blendW = biomeData.BlendWeights[lx];
                        Gizmos.color = new Color(
                            Mathf.Lerp(col0.r, col1.r, blendW),
                            Mathf.Lerp(col0.g, col1.g, blendW),
                            Mathf.Lerp(col0.b, col1.b, blendW),
                            0.9f);

                        Vector3 mid = new Vector3(
                            (wx0 + wx1) * 0.5f,
                            y,
                            -0.25f);
                        Gizmos.DrawCube(mid, new Vector3(tileSize, 1f, 0.1f));
                    }
                }
            }

            // 零线参考
            Gizmos.color = new Color(0.5f, 0.5f, 0.5f, 0.5f);
            Gizmos.DrawLine(
                new Vector3(-1000f, y, -0.25f),
                new Vector3(1000f, y, -0.25f));
        }

        // ═══════════════════════════════════════
        //  世界原点
        // ═══════════════════════════════════════

        void DrawWorldOrigin()
        {
            float len = originLineLength;

            Gizmos.color = Color.red;
            Gizmos.DrawLine(new Vector3(-len, 0f, 0f), new Vector3(len, 0f, 0f));

            Gizmos.color = Color.green;
            Gizmos.DrawLine(new Vector3(0f, -len, 0f), new Vector3(0f, len, 0f));

            Gizmos.color = Color.white;
            Gizmos.DrawCube(Vector3.zero, new Vector3(tileSize, tileSize, 0.15f));
        }

        // ═══════════════════════════════════════
        //  Labels（Scene 视图）
        // ═══════════════════════════════════════

#if UNITY_EDITOR
        void OnDrawGizmosSelected()
        {
            if (!drawLabels || worldData == null) return;

            foreach (var chunk in worldData.LoadedChunks)
            {
                var bounds = chunk.Bounds;
                float cx = (bounds.BlockMinX + bounds.BlockMaxX) * 0.5f * tileSize;
                float cy = (bounds.BlockMinY + bounds.BlockMaxY) * 0.5f * tileSize;

                string label = chunk.Position.ToString();

                GUIStyle style = new GUIStyle();
                style.normal.textColor = new Color(0.7f, 0.7f, 0.7f, 0.8f);
                style.fontSize = 10;
                style.alignment = TextAnchor.MiddleCenter;

                UnityEditor.Handles.Label(
                    new Vector3(cx, cy, -0.3f),
                    label,
                    style);
            }
        }
#endif

        // ═══════════════════════════════════════
        //  地表高度线
        // ═══════════════════════════════════════

        void DrawSurfaceLine()
        {
            Gizmos.color = surfaceLineColor;

            foreach (var chunk in worldData.LoadedChunks)
            {
                var surface = chunk.SurfaceData;
                if (surface == null)
                    continue;

                for (int lx = 0; lx < surface.Length - 1; lx++)
                {
                    int y0 = surface[lx];
                    int y1 = surface[lx + 1];

                    if (y0 == int.MinValue || y1 == int.MinValue)
                        continue;

                    float wx0 = (chunk.Bounds.BlockMinX + lx) * tileSize + tileSize * 0.5f;
                    float wx1 = (chunk.Bounds.BlockMinX + lx + 1) * tileSize + tileSize * 0.5f;

                    float wy0 = y0 * tileSize + tileSize * 1f;
                    float wy1 = y1 * tileSize + tileSize * 1f;

                    Gizmos.DrawLine(
                        new Vector3(wx0, wy0, -0.2f),
                        new Vector3(wx1, wy1, -0.2f));
                }
            }
        }

        // ═══════════════════════════════════════
        //  结构包围盒
        // ═══════════════════════════════════════

        void DrawStructureBoundingBoxes()
        {
            var manifest = worldData.StructureManifest;
            if (manifest == null || manifest.TotalCount == 0)
                return;

            float z = -0.35f;

            for (int i = 0; i < manifest.TotalCount; i++)
            {
                var inst = manifest.AllStructures[i];
                var bb = inst.Bounds;
                if (!bb.IsValid) continue;

                // 只绘制已加载 Chunk 内的结构：
                // 遍历已加载 Chunk 做 Overlaps 检测，若无任何交集则跳过。
                // StructureBoundingBox.Overlaps(ChunkBounds) 已在 StructureBoundingBox.cs 定义。
                bool overlapsLoaded = false;
                foreach (var chunk in worldData.LoadedChunks)
                {
                    if (bb.Overlaps(chunk.Bounds))
                    {
                        overlapsLoaded = true;
                        break;
                    }
                }
                if (!overlapsLoaded)
                    continue;

                float x0 = bb.MinX * tileSize;
                float x1 = bb.MaxX * tileSize;
                float y0 = bb.MinY * tileSize;
                float y1 = bb.MaxY * tileSize;

                Vector3 bl = new Vector3(x0, y0, z);
                Vector3 br = new Vector3(x1, y0, z);
                Vector3 tr = new Vector3(x1, y1, z);
                Vector3 tl = new Vector3(x0, y1, z);

                Color structColor = GetStructureColor(inst.Type);

                // 填充半透明面
                Gizmos.color = new Color(structColor.r, structColor.g, structColor.b, 0.15f);
                Vector3 center = new Vector3((x0 + x1) * 0.5f, (y0 + y1) * 0.5f, z);
                Vector3 size   = new Vector3(x1 - x0, y1 - y0, 0.05f);
                Gizmos.DrawCube(center, size);

                // 实色线框
                Gizmos.color = new Color(structColor.r, structColor.g, structColor.b, 0.8f);
                Gizmos.DrawLine(bl, br);
                Gizmos.DrawLine(br, tr);
                Gizmos.DrawLine(tr, tl);
                Gizmos.DrawLine(tl, bl);

                // 对角线
                Gizmos.color = new Color(structColor.r, structColor.g, structColor.b, 0.3f);
                Gizmos.DrawLine(bl, tr);
                Gizmos.DrawLine(br, tl);
            }
        }

        // ═══════════════════════════════════════
        //  WorldLayout 可视化
        // ═══════════════════════════════════════

        /// <summary>
        /// 绘制 WorldLayout Primary 宏观区域：
        ///   - 半透明色带（每个 biome 区域一种颜色）
        ///   - 白色区域边界线
        ///
        /// 只绘制与已加载 Chunk 有重叠的区域段，
        /// 避免 Streaming 已卸载区域的 Layout 残影。
        /// </summary>
        void DrawLayoutOverlay()
        {
            if (worldData?.Layout == null) return;
            var layout = worldData.Layout;
            var bounds = worldData.Bounds;

            float yMin = bounds.BlockMinY * tileSize;
            float yMax = bounds.BlockMaxY * tileSize;
            float yCenter = (yMin + yMax) * 0.5f;
            float height  = yMax - yMin;
            float z = -0.04f;

            foreach (var region in layout.PrimaryRegions)
            {
                // 检查此区域是否与任何已加载 Chunk 有交集
                // 区域 X 范围 [MinX, MaxX) 是 Block 坐标
                if (!RegionOverlapsLoadedChunks(region.MinX, region.MaxX))
                    continue;

                float x0 = region.MinX * tileSize;
                float x1 = region.MaxX * tileSize;
                float w  = x1 - x0;
                float cx = (x0 + x1) * 0.5f;

                // 半透明色带
                if (drawLayoutBands)
                {
                    Color c = GetBiomeColor(region.Biome);
                    Gizmos.color = new Color(c.r, c.g, c.b, layoutBandAlpha);
                    Gizmos.DrawCube(new Vector3(cx, yCenter, z), new Vector3(w, height, 0.02f));
                }

                // 边界线（左侧，除非是世界边缘）
                if (drawLayoutBoundaries && region.MinX > bounds.BlockMinX)
                {
                    Gizmos.color = layoutBoundaryColor;
                    float bx = region.MinX * tileSize;
                    Gizmos.DrawLine(
                        new Vector3(bx, yMin, z - 0.01f),
                        new Vector3(bx, yMax, z - 0.01f));
                }

#if UNITY_EDITOR
                // 区域名称标签（顶部）
                if (drawLayoutBands)
                {
                    GUIStyle style = new GUIStyle();
                    style.normal.textColor = new Color(1f, 1f, 1f, 0.6f);
                    style.fontSize = 10;
                    style.alignment = TextAnchor.MiddleCenter;
                    UnityEditor.Handles.Label(
                        new Vector3(cx, yMax + 15f * tileSize, z),
                        region.Biome.ToString(),
                        style);
                }
#endif
            }

            // 世界右边缘
            if (drawLayoutBoundaries)
            {
                Gizmos.color = layoutBoundaryColor;
                float wx = bounds.BlockMaxX * tileSize;
                Gizmos.DrawLine(
                    new Vector3(wx, yMin, z - 0.01f),
                    new Vector3(wx, yMax, z - 0.01f));
            }
        }

        /// <summary>
        /// 绘制 Secondary 生态覆盖层 — 标记 secondary 取代 primary 的列。
        /// 在 secondary 出现的列绘制一个小标记（菱形），颜色为 secondary 颜色。
        /// </summary>
        void DrawSecondaryOverlay()
        {
            if (worldData?.Layout == null) return;
            if (worldData.Layout.EcologyRules.Count == 0) return;

            float z = -0.03f;
            float markSize = tileSize * 3f;

            foreach (var chunk in worldData.LoadedChunks)
            {
                var biomeData = chunk.BiomeData;
                if (biomeData == null) continue;

                var bounds = chunk.Bounds;

                for (int lx = 0; lx < biomeData.Length; lx++)
                {
                    BiomeType secondary = biomeData.SecondaryBiomes[lx];
                    if (secondary == BiomeType.None) continue;

                    float wx = (bounds.BlockMinX + lx) * tileSize + tileSize * 0.5f;
                    float wy = 0f; // surface-level marker

                    Color c = GetBiomeColor(secondary);

                    // Small diamond marker at Y=0 for secondary columns
                    Gizmos.color = new Color(c.r, c.g, c.b, secondaryAlpha);
                    Vector3 center = new Vector3(wx, wy, z);
                    Gizmos.DrawCube(center, new Vector3(tileSize * 0.8f, markSize, 0.02f));

                    // Brighter top edge to make it visible
                    Gizmos.color = new Color(c.r, c.g, c.b, secondaryAlpha + 0.15f);
                    Gizmos.DrawCube(
                        new Vector3(wx, wy + markSize * 0.5f, z - 0.01f),
                        new Vector3(tileSize * 0.6f, tileSize * 0.5f, 0.02f));
                }
            }

            // Draw ecology rule legend
#if UNITY_EDITOR
            if (drawEcologyLegend)
            {
                var layout = worldData.Layout;
                float legendX = worldData.Bounds.BlockMaxX * tileSize + 30f;
                float legendY = worldData.Bounds.BlockMaxY * tileSize * 0.8f;

                for (int i = 0; i < layout.EcologyRules.Count; i++)
                {
                    var rule = layout.EcologyRules[i];
                    float y = legendY - i * 18f * tileSize;
                    Color c = GetBiomeColor(rule.Biome);

                    GUIStyle style = new GUIStyle();
                    style.normal.textColor = new Color(c.r, c.g, c.b, 0.8f);
                    style.fontSize = 9;
                    style.alignment = TextAnchor.MiddleLeft;
                    UnityEditor.Handles.Label(
                        new Vector3(legendX, y, -0.05f),
                        $"{rule.Biome}   T[{rule.MinTemperature:F1}-{rule.MaxTemperature:F1}] H[{rule.MinHumidity:F1}-{rule.MaxHumidity:F1}]",
                        style);
                }
            }
#endif
        }

        /// <summary>
        /// 绘制出生点标记 — 金色十字线。
        /// </summary>
        void DrawSpawnMarker()
        {
            if (worldData?.Layout == null) return;
            float sx = worldData.Layout.SpawnX * tileSize + tileSize * 0.5f;
            float z = -0.4f;
            float size = tileSize * 4f;

            // 水平线
            Gizmos.color = spawnMarkerColor;
            Gizmos.DrawLine(new Vector3(sx - size, 0f, z), new Vector3(sx + size, 0f, z));
            // 垂直线
            Gizmos.DrawLine(new Vector3(sx, 0f - size, z), new Vector3(sx, 0f + size, z));

#if UNITY_EDITOR
            GUIStyle style = new GUIStyle();
            style.normal.textColor = spawnMarkerColor;
            style.fontSize = 11;
            style.alignment = TextAnchor.MiddleCenter;
            UnityEditor.Handles.Label(
                new Vector3(sx, size + 5f * tileSize, z),
                "SPAWN",
                style);
#endif
        }

        /// <summary>
        /// 绘制地牢位置标记 — 红色方块线框。
        /// </summary>
        void DrawDungeonMarker()
        {
            if (worldData?.Layout == null || !worldData.Layout.HasDungeonRegion) return;
            float dx = worldData.Layout.DungeonX * tileSize + tileSize * 0.5f;
            float z = -0.4f;
            float size = tileSize * 5f;

            Gizmos.color = dungeonMarkerColor;
            Gizmos.DrawWireCube(new Vector3(dx, 0f, z), new Vector3(size, size, 0.1f));

#if UNITY_EDITOR
            GUIStyle style = new GUIStyle();
            style.normal.textColor = dungeonMarkerColor;
            style.fontSize = 11;
            style.alignment = TextAnchor.MiddleCenter;
            UnityEditor.Handles.Label(
                new Vector3(dx, -size - 5f * tileSize, z),
                "DUNGEON",
                style);
#endif
        }

        // ═══════════════════════════════════════
        //  辅助方法
        // ═══════════════════════════════════════

        /// <summary>
        /// 检查 Block X 范围 [regionMinX, regionMaxX) 是否与任何已加载 Chunk 的 X 范围有交集。
        /// Layout 区域跨整个世界高度，Y 方向始终重叠，只需检查 X。
        /// </summary>
        bool RegionOverlapsLoadedChunks(int regionMinX, int regionMaxX)
        {
            foreach (var chunk in worldData.LoadedChunks)
            {
                var cb = chunk.Bounds;
                // 区间重叠检测：[A_min, A_max) 与 [B_min, B_max) 相交 ⇔ A_min < B_max && A_max > B_min
                if (regionMinX < cb.BlockMaxX && regionMaxX > cb.BlockMinX)
                    return true;
            }
            return false;
        }

        // ═══════════════════════════════════════
        //  颜色映射
        // ═══════════════════════════════════════

        static Color GetStructureColor(StructureType type)
        {
            switch (type)
            {
                case StructureType.SmallCabin:      return new Color(0.8f, 0.6f, 0.3f);
                case StructureType.Ruin:            return new Color(0.5f, 0.5f, 0.5f);
                case StructureType.DungeonEntrance: return new Color(0.8f, 0.2f, 0.2f);
                case StructureType.DesertShrine:    return new Color(1f, 0.85f, 0f);
                case StructureType.SnowIgloo:       return new Color(0.7f, 0.9f, 1f);
                default:                            return Color.magenta;
            }
        }

        static Color GetBiomeColor(BiomeType biome)
        {
            switch (biome)
            {
                case BiomeType.Forest:      return Color.green;
                case BiomeType.Desert:      return Color.yellow;
                case BiomeType.Snow:        return new Color(0.75f, 0.95f, 1f);
                case BiomeType.Corruption:  return new Color(0.6f, 0.2f, 0.7f);
                case BiomeType.Mushroom:    return new Color(0.3f, 0.5f, 0.9f);
                case BiomeType.Plains:      return new Color(0.5f, 0.8f, 0.3f);
                case BiomeType.Mountain:    return new Color(0.4f, 0.4f, 0.4f);
                case BiomeType.Swamp:       return new Color(0.2f, 0.3f, 0.1f);
                case BiomeType.Tundra:      return new Color(0.6f, 0.7f, 0.8f);
                case BiomeType.Ocean:       return new Color(0.1f, 0.3f, 0.8f);
                case BiomeType.Jungle:      return new Color(0.1f, 0.6f, 0.1f);
                case BiomeType.Taiga:       return new Color(0.1f, 0.4f, 0.3f);
                case BiomeType.Savannah:    return new Color(0.8f, 0.7f, 0.3f);
                case BiomeType.Underground: return new Color(0.25f, 0.2f, 0.15f);
                case BiomeType.DeepCavern:  return new Color(0.15f, 0.1f, 0.2f);
                case BiomeType.Hell:        return new Color(0.8f, 0.2f, 0.05f);
                default:                    return Color.magenta;
            }
        }
    }
}
