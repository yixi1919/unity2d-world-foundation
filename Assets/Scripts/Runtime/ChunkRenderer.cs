using RandomMap.Core;
using RandomMap.Generation;
using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>
    /// Chunk Mesh 构建器 — 纯数据→Mesh 转换，无 MonoBehaviour 依赖。
    ///
    /// 侧视渲染：所有非 Air tile 都生成 quad，内部实体同样可见。
    ///   - 同类型邻居 → bitmask 对应位=1，用于 autotile variant 选择
    ///   - 不做 Greedy Meshing / 光照
    ///
    /// 顶点空间：
    ///   顶点使用 Chunk 局部坐标（原点 = chunk 左下角 BlockMin）。
    ///   Chunk GameObject 的 transform.position 由 ChunkViewManager 设置为世界位置。
    /// </summary>
    public static class ChunkRenderer
    {
        /// <summary>
        /// 从 ChunkData 构建 Mesh。
        /// 全 Air Chunk 返回 null（无需渲染）。
        /// </summary>
        /// <param name="chunkData">Chunk 块数据</param>
        /// <param name="tileSize">单个 tile 的世界大小</param>
        /// <param name="atlasConfig">Tile Atlas 配置（null 时使用 fallback 全贴图 UV）</param>
        /// <param name="neighborLookup">
        ///   邻居查询接口（null 时使用 Chunk 本地查询，Chunk 边界外视为 Air）。
        ///   传入 WorldData 感知的实现可支持跨 Chunk 面剔除。
        /// </param>
        /// <returns>新 Mesh 实例，或 null（空 Chunk / 全部遮挡）</returns>
        public static Mesh BuildMesh(
            ChunkData chunkData,
            float tileSize,
            TileAtlasConfig atlasConfig = null,
            INeighborLookup neighborLookup = null)
        {
            var blocks = chunkData.Blocks.Raw;
            int chunkW = chunkData.Bounds.SizeX;
            int chunkH = chunkData.Bounds.SizeY;
            var bounds = chunkData.Bounds;

            // 默认邻居查询：Chunk 本地，边界外返回 false(=Air)
            if (neighborLookup == null)
                neighborLookup = new ChunkLocalLookup(chunkData);

            // ── Pass 1: 统计可见 tile + 计算 autotile mask ──
            // 单次遍历完成面剔除和 bitmask 计算，避免两次独立遍历
            var autotileMasks = new byte[blocks.Length];
            int visibleCount = CountVisibleAndComputeMasks(
                blocks, chunkW, chunkH, bounds, neighborLookup, autotileMasks);

            if (visibleCount == 0)
            {
                // 全遮挡 → 无 mesh，但仍输出诊断统计
                int totalSolid_ = ChunkGenerationDebugger.CountSolid(blocks, blocks.Length);
                ChunkGenerationDebugger.Flush(chunkData.Position, 0, totalSolid_, 0);
                return null;
            }

            // ── Pass 2: 构建顶点/索引/UV（使用预计算的 autotile mask）──
            var vertices  = new Vector3[visibleCount * 4];
            var triangles = new int[visibleCount * 6];
            var uvs       = new Vector2[visibleCount * 4];

            float halfTile = tileSize * 0.5f;
            int vi = 0; // 顶点索引
            int ti = 0; // 三角形索引

            for (int ly = 0; ly < chunkH; ly++)
            {
                for (int lx = 0; lx < chunkW; lx++)
                {
                    int idx = ly * chunkW + lx;
                    ushort typeId = blocks[idx].typeId;
                    if (typeId == 0)
                        continue;

                    // 面剔除：被完全遮挡 → 跳过
                    byte mask = autotileMasks[idx];
                    if (mask == 0xFF) // sentinel: 全遮挡（0xFF 不是合法 mask，mask 范围 0-15）
                        continue;

                    // Chunk 局部坐标（原点 = chunk 左下角）
                    float cx = (lx + 0.5f) * tileSize;
                    float cy = (ly + 0.5f) * tileSize;

                    // Quad 四个角（左下、右下、右上、左上）
                    vertices[vi + 0] = new Vector3(cx - halfTile, cy - halfTile, 0f);
                    vertices[vi + 1] = new Vector3(cx + halfTile, cy - halfTile, 0f);
                    vertices[vi + 2] = new Vector3(cx + halfTile, cy + halfTile, 0f);
                    vertices[vi + 3] = new Vector3(cx - halfTile, cy + halfTile, 0f);

                    // UV — autotile mask 查询（含 Simple 回退）
                    Rect uvRect = atlasConfig != null
                        ? atlasConfig.GetUVByTypeIdAndMask(typeId, mask)
                        : default;

                    uvs[vi + 0] = new Vector2(uvRect.x,      uvRect.y);       // BL
                    uvs[vi + 1] = new Vector2(uvRect.xMax,   uvRect.y);       // BR
                    uvs[vi + 2] = new Vector2(uvRect.xMax,   uvRect.yMax);    // TR
                    uvs[vi + 3] = new Vector2(uvRect.x,      uvRect.yMax);    // TL

                    // 两个三角形：0-1-2, 0-2-3
                    triangles[ti + 0] = vi + 0;
                    triangles[ti + 1] = vi + 1;
                    triangles[ti + 2] = vi + 2;
                    triangles[ti + 3] = vi + 0;
                    triangles[ti + 4] = vi + 2;
                    triangles[ti + 5] = vi + 3;

                    vi += 4;
                    ti += 6;
                }
            }

            // ── 组装 Mesh ──
            var mesh = new Mesh();
            if(vertices.Length>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.name = $"ChunkMesh_{chunkData.Position.ToKey()}";
            mesh.vertices = vertices;
            mesh.triangles = triangles;
            mesh.uv = uvs;
            mesh.RecalculateBounds();
            mesh.RecalculateNormals();

            int totalSolid = ChunkGenerationDebugger.CountSolid(blocks, blocks.Length);
            ChunkGenerationDebugger.Flush(chunkData.Position, visibleCount, totalSolid, visibleCount);

            return mesh;
        }

        // ═══════════════════════════════════════
        //  面剔除 + Autotile 合并 Pass
        // ═══════════════════════════════════════

        /// <summary>
        /// 合并遍历：对每个 solid tile，同时完成面剔除和 autotile bitmask 计算。
        ///
        /// Bitmask 编码（4-bit）：
        ///   Bit 0 (1) = 左邻居同类型
        ///   Bit 1 (2) = 右邻居同类型
        ///   Bit 2 (4) = 上邻居同类型
        ///   Bit 3 (8) = 下邻居同类型
        ///
        /// Sentinel：mask=0xFF 表示 tile 被完全遮挡（跳过）。
        /// </summary>
        /// <returns>可见（未遮挡）tile 数量</returns>
        static int CountVisibleAndComputeMasks(
            BlockData[] blocks, int chunkW, int chunkH,
            ChunkBounds bounds, INeighborLookup lookup,
            byte[] outMasks)
        {
            int count = 0;
            for (int ly = 0; ly < chunkH; ly++)
            {
                for (int lx = 0; lx < chunkW; lx++)
                {
                    int idx = ly * chunkW + lx;
                    ushort myType = blocks[idx].typeId;
                    if (myType == 0)
                        continue;

                    int worldX = bounds.BlockMinX + lx;
                    int worldY = bounds.BlockMinY + ly;

                    // ── FACE CULLING DISABLED — 全 tile 渲染诊断模式 ──
                    // 原逻辑：if (leftSolid && rightSolid && downSolid && upSolid)
                    //          → 0xFF sentinel → skip quad（Minecraft 风格面剔除）
                    // 临时禁用：所有 typeId != 0 的 tile 全部生成 quad
                    // 目标：验证世界是否已被正确填满，只是内部 tile 被 cull 掉了

                    // ── Autotile bitmask：只查邻居 typeId（与面剔除完全独立）──
                    // 注：GetTypeId 对 out-of-bounds / Air 返回 0，myType ≠ 0，
                    //     比较自然为 false，无需 IsSolid 做短路。
                    byte mask = 0;
                    if (lookup.GetTypeId(worldX - 1, worldY) == myType) mask |= 1;
                    if (lookup.GetTypeId(worldX + 1, worldY) == myType) mask |= 2;
                    if (lookup.GetTypeId(worldX, worldY + 1) == myType) mask |= 4;
                    if (lookup.GetTypeId(worldX, worldY - 1) == myType) mask |= 8;

                    outMasks[idx] = mask;
                    count++;
                }
            }
            return count;
        }

        // ═══════════════════════════════════════
        //  默认邻居查询（Chunk 本地）
        // ═══════════════════════════════════════

        /// <summary>
        /// Chunk 本地邻居查询。
        /// Chunk 边界内的邻居通过数组直接访问；
        /// Chunk 边界外的邻居返回 false（保守策略：视为 Air，渲染边缘面）。
        ///
        /// 未来替换为 WorldDataNeighborLookup（查询相邻 Chunk 的真实数据）
        /// 即可实现跨 Chunk 精确面剔除。
        /// </summary>
        sealed class ChunkLocalLookup : INeighborLookup
        {
            readonly BlockData[] blocks;
            readonly int chunkW;
            readonly ChunkBounds bounds;

            public ChunkLocalLookup(ChunkData chunkData)
            {
                blocks = chunkData.Blocks.Raw;
                chunkW = chunkData.Bounds.SizeX;
                bounds = chunkData.Bounds;
            }

            public bool IsSolid(int blockX, int blockY)
            {
                return GetTypeId(blockX, blockY) != 0;
            }

            public ushort GetTypeId(int blockX, int blockY)
            {
                // 跨 Chunk 边界 → 视为 Air
                if (!bounds.Contains(new BlockCoordinate(blockX, blockY)))
                    return 0;

                int lx = blockX - bounds.BlockMinX;
                int ly = blockY - bounds.BlockMinY;
                return blocks[ly * chunkW + lx].typeId;
            }
        }
    }
}
