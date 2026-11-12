using System;
using System.Collections.Generic;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>
    /// Tile 渲染模式。
    /// Simple  — 单 cell 渲染，忽略邻居。
    /// Autotile — 4×4 bitmask 子网格，根据 4 个 cardinal 邻居自动选择 variant。
    /// </summary>
    public enum TileRenderMode
    {
        Simple,
        Autotile
    }
    /// <summary>
    /// Tile Atlas 配置 — ScriptableObject，定义 BlockType → Atlas UV 映射。
    ///
    /// Atlas 布局：
    ///   - 等大 tile 网格（tilePixelSize × tilePixelSize 每格）
    ///   - 从上到下编排 row（row=0 是 atlas 顶部）
    ///   - 从左到右编排 column
    ///
    /// RenderMode：
    ///   Simple  — 使用单个 cell（col, row），忽略邻居
    ///   Autotile — (col, row) 是 4×4 子网格的左上角，
    ///              根据 4-bit cardinal 邻居 mask 选择 16 种 variant 之一
    ///
    /// 使用方式：
    ///   1. 在 Project 视图右键 → Create → RandomMap → Tile Atlas Config
    ///   2. 拖入 atlas 贴图，设置 tile 像素大小
    ///   3. 添加 entries：每个 BlockType 指定其在 atlas 中的 (col, row) 和渲染模式
    ///   4. 将 .asset 拖到 ChunkViewManager.TileAtlasConfig 字段
    /// </summary>
    [CreateAssetMenu(fileName = "TileAtlasConfig", menuName = "RandomMap/Tile Atlas Config", order = 10)]
    public class TileAtlasConfig : ScriptableObject
    {
        [Header("Atlas Texture")]
        [Tooltip("包含所有 tile 的合并贴图。")]
        public Texture2D atlasTexture;

        [Header("Tile")]
        [Tooltip("单个 tile 在 atlas 中的像素大小（正方形）。")]
        [Min(1)]
        public int tilePixelSize = 16;

        [Header("Mappings")]
        [Tooltip("每个 BlockType 在 atlas 网格中的位置。")]
        public TileAtlasEntry[] entries;

        // ───────────────────────────────
        //  运行时缓存
        // ───────────────────────────────

        /// <summary>Atlas 列数（由贴图宽度 / tilePixelSize 计算）。</summary>
        public int Columns
        {
            get
            {
                if (atlasTexture == null) return 1;
                return Mathf.Max(1, atlasTexture.width / tilePixelSize);
            }
        }

        /// <summary>Atlas 行数（由贴图高度 / tilePixelSize 计算）。</summary>
        public int Rows
        {
            get
            {
                if (atlasTexture == null) return 1;
                return Mathf.Max(1, atlasTexture.height / tilePixelSize);
            }
        }

        // UV 查找表：typeId → 缓存条目
        Dictionary<ushort, CachedEntry> uvLookup;

        /// <summary>默认 UV（全贴图，fallback）。</summary>
        static readonly Rect DefaultUV = new Rect(0f, 0f, 1f, 1f);

        /// <summary>缓存条目：存储 simple UV + autotile 元数据。</summary>
        struct CachedEntry
        {
            public Rect simpleUV;
            public int column;
            public int row;
            public TileRenderMode renderMode;
        }

        // ═══════════════════════════════════════
        //  UV 查询
        // ═══════════════════════════════════════

        /// <summary>
        /// 获取指定 BlockType 在 atlas 中的 Simple UV 矩形。
        /// 返回 (u0, v0, u1, v1) 对应的 Rect：x=u0, y=v0, width=u1-u0, height=v1-v0。
        /// 未配置的 BlockType 返回全贴图 UV（fallback）。
        /// </summary>
        public Rect GetUV(BlockType blockType)
        {
            EnsureLookupBuilt();
            return uvLookup.TryGetValue((ushort)blockType, out var entry) ? entry.simpleUV : DefaultUV;
        }

        /// <summary>
        /// O(1) 快速 UV 查询，通过 typeId（Simple 模式）。
        /// Air (typeId=0) 不应调此方法——调用方应在遍历时跳过 Air tile。
        /// </summary>
        public Rect GetUVByTypeId(ushort typeId)
        {
            EnsureLookupBuilt();
            return uvLookup.TryGetValue(typeId, out var entry) ? entry.simpleUV : DefaultUV;
        }

        /// <summary>
        /// Autotile UV 查询：根据 typeId + 4-bit cardinal 邻居 mask 返回对应 variant 的 UV。
        ///
        /// Bitmask 编码：
        ///   Bit 0 (1) = 左邻居同类型
        ///   Bit 1 (2) = 右邻居同类型
        ///   Bit 2 (4) = 上邻居同类型
        ///   Bit 3 (8) = 下邻居同类型
        ///
        /// Atlas 子网格布局（4×4）：
        ///   列 = mask & 3   （水平：0=无, 1=仅左, 2=仅右, 3=左右）
        ///   行 = mask >> 2  （垂直：0=无, 1=仅上, 2=仅下, 3=上下）
        ///
        /// 若该 typeId 为 Simple 模式，则回退到 simpleUV（忽略 mask）。
        /// </summary>
        /// <param name="typeId">Block typeId</param>
        /// <param name="mask">4-bit 邻居 mask（0-15）</param>
        /// <returns>对应 variant cell 的 UV Rect</returns>
        public Rect GetUVByTypeIdAndMask(ushort typeId, byte mask)
        {
            EnsureLookupBuilt();

            if (!uvLookup.TryGetValue(typeId, out var entry))
                return DefaultUV;

            if (entry.renderMode != TileRenderMode.Autotile)
                return entry.simpleUV;

            int cols = Columns;
            int rows = Rows;
            float invCols = 1f / cols;
            float invRows = 1f / rows;

            int subCol = mask & 3;           // 水平：0=无, 1=左, 2=右, 3=左右
            int subRow = (mask >> 2) & 3;    // 垂直：0=无, 1=上, 2=下, 3=上下

            int c = entry.column + subCol;
            int r = entry.row + subRow;

            float u0 = c * invCols;
            float u1 = (c + 1) * invCols;
            float v0 = 1f - (r + 1) * invRows;
            float v1 = 1f - r * invRows;

            return new Rect(u0, v0, u1 - u0, v1 - v0);
        }

        /// <summary>检查 BlockType 是否在 atlas 中有配置。</summary>
        public bool HasEntry(BlockType blockType)
        {
            EnsureLookupBuilt();
            return uvLookup.ContainsKey((ushort)blockType);
        }

        /// <summary>获取 BlockType 的渲染模式。未配置的返回 Simple。</summary>
        public TileRenderMode GetRenderMode(ushort typeId)
        {
            EnsureLookupBuilt();
            return uvLookup.TryGetValue(typeId, out var entry) ? entry.renderMode : TileRenderMode.Simple;
        }

        // ═══════════════════════════════════════
        //  内部：UV 计算
        // ═══════════════════════════════════════

        void EnsureLookupBuilt()
        {
            if (uvLookup != null) return;
            BuildLookup();
        }

        void BuildLookup()
        {
            uvLookup = new Dictionary<ushort, CachedEntry>();

            if (entries == null || entries.Length == 0)
            {
                Debug.LogWarning("[TileAtlasConfig] entries 为空，所有 tile 使用 fallback UV");
                return;
            }

            int cols = Columns;
            int rows = Rows;
            float invCols = 1f / cols;
            float invRows = 1f / rows;

            for (int i = 0; i < entries.Length; i++)
            {
                var e = entries[i];
                ushort typeId = (ushort)e.blockType;

                if (typeId == 0)
                {
                    Debug.LogWarning($"[TileAtlasConfig] 跳过 Air entry（index={i}）");
                    continue;
                }

                if (uvLookup.ContainsKey(typeId))
                {
                    Debug.LogWarning($"[TileAtlasConfig] 重复 entry: {e.blockType}，保留第一个");
                    continue;
                }

                // 计算 simple UV（单 cell）
                float u0 = e.column * invCols;
                float u1 = (e.column + 1) * invCols;
                float v0 = 1f - (e.row + 1) * invRows;
                float v1 = 1f - e.row * invRows;

                uvLookup[typeId] = new CachedEntry
                {
                    simpleUV = new Rect(u0, v0, u1 - u0, v1 - v0),
                    column = e.column,
                    row = e.row,
                    renderMode = e.renderMode
                };
            }

            int autotileCount = 0;
            foreach (var kv in uvLookup)
                if (kv.Value.renderMode == TileRenderMode.Autotile)
                    autotileCount++;

            Debug.Log($"[TileAtlasConfig] UV 查找表已构建: {uvLookup.Count} entries " +
                      $"(simple={uvLookup.Count - autotileCount}, autotile={autotileCount}), " +
                      $"atlas={cols}×{rows} grid, tilePixel={tilePixelSize}");
        }

        // ═══════════════════════════════════════
        //  调试
        // ═══════════════════════════════════════

        void OnValidate()
        {
            // 配置变更时使查找表失效
            uvLookup = null;
        }

        void OnEnable()
        {
            uvLookup = null;
        }
    }

    /// <summary>
    /// Atlas 中单个 tile 类型的条目。
    /// Simple 模式：使用 (col, row) 处的单个 cell。
    /// Autotile 模式：(col, row) 是 4×4 子网格的左上角，根据 4-bit 邻居 mask 选择 variant。
    /// </summary>
    [Serializable]
    public struct TileAtlasEntry
    {
        [Tooltip("Block 类型。")]
        public BlockType blockType;

        [Tooltip("Atlas 中的列索引（从左到右，0 起始）。Autotile 模式此为 4×4 子网格左上角列。")]
        [Min(0)]
        public int column;

        [Tooltip("Atlas 中的行索引（从上到下，0 起始）。Autotile 模式此为 4×4 子网格左上角行。")]
        [Min(0)]
        public int row;

        [Tooltip("渲染模式：Simple=单 cell，Autotile=4×4 bitmask 子网格。")]
        public TileRenderMode renderMode;
    }
}
