using System.Collections.Generic;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>
    /// Chunk 视图管理器 — 订阅 WorldData 事件，管理 Chunk Mesh 的创建/销毁。
    ///
    /// 生命周期：
    ///   WorldData.OnChunkAdded   → CreateChunkView() → Instantiate GO + BuildMesh
    ///   WorldData.OnChunkRemoved → DestroyChunkView() → Destroy(GameObject)
    ///
    /// GameObject 结构：
    ///   Chunks (this.transform, 0,0,0)
    ///     ├─ Chunk_(0,0)  [MeshFilter + MeshRenderer, pos=(0,0,0)]
    ///     ├─ Chunk_(1,0)  [pos=(chunkW*tileSize, 0, 0)]
    ///     └─ Chunk_(-1,0) [pos=(-chunkW*tileSize, 0, 0)]
    ///
    /// 挂载到 RuntimeBootstrap 所在 GameObject。
    /// </summary>
    public class ChunkViewManager : MonoBehaviour
    {
        // ───────────────────────────────
        //  Inspector 配置
        // ───────────────────────────────

        [Header("Atlas")]
        [SerializeField]
        [Tooltip("Tile Atlas 配置（ScriptableObject）。拖入 Project 中的 .asset 文件。")]
        private TileAtlasConfig tileAtlasConfig;

        [Header("Material")]
        [SerializeField]
        [Tooltip("Chunk 渲染使用的材质。留空则从 TileAtlasConfig 自动创建 Unlit/Texture 材质。")]
        private Material chunkMaterial;

        [Header("Debug")]
        [SerializeField]
        [Tooltip("创建/销毁 Chunk 时输出日志。")]
        private bool logLifecycle = false;

        // ───────────────────────────────
        //  内部状态
        // ───────────────────────────────

        WorldData worldData;

        /// <summary>已创建 view 的 Chunk 坐标 → GameObject 映射。</summary>
        readonly Dictionary<ChunkCoordinate, GameObject> chunkViews = new();

        /// <summary>Chunk 的世界宽度（Unity 单位）。</summary>
        float chunkWorldW;

        /// <summary>Chunk 的世界高度（Unity 单位）。</summary>
        float chunkWorldH;

        /// <summary>Tile 大小。</summary>
        float tileSize;
        WorldContentCatalog catalog;

        /// <summary>当前已创建的 view 数量。</summary>
        public int ViewCount => chunkViews.Count;
        public TileAtlasConfig Atlas => tileAtlasConfig;
        public bool IsInitialized => worldData != null;

        // ═══════════════════════════════════════
        //  初始化
        // ═══════════════════════════════════════

        void Start()
        {
            if(worldData!=null)return;
            // 从同 GameObject 上的 RuntimeBootstrap 获取 WorldData
            var bootstrap = GetComponent<RuntimeBootstrap>();
            if(bootstrap!=null&&!bootstrap.IsOpen)return; // Explicit/manual world opening initializes views later.
            if (bootstrap == null || bootstrap.Data == null)
            {
                Debug.LogError("[ChunkViewManager] 未找到 RuntimeBootstrap 或 Data 为空。" +
                               "请将本组件挂载到与 RuntimeBootstrap 相同的 GameObject。");
                return;
            }

            Initialize(bootstrap.Data, tileAtlasConfig);
        }

        public void Initialize(WorldData data, TileAtlasConfig atlas)
        {
            if (worldData != null) throw new System.InvalidOperationException("Chunk view already initialized" );
            worldData = data;
            tileAtlasConfig = atlas;
            catalog = WorldContentCatalog.Load();
            var ws = data.Settings;

            tileSize     = ws.TileSize;
            chunkWorldW  = ws.ChunkSizeX * tileSize;
            chunkWorldH  = ws.ChunkSizeY * tileSize;
            // 所有运行时 view 使用与编辑器相同的图集，不复用旧材质上的贴图。
            if(tileAtlasConfig!=null&&tileAtlasConfig.atlasTexture!=null)
                chunkMaterial=WorldRenderMaterial.Create(tileAtlasConfig.atlasTexture,"ChunkDebug_Atlas");

            // 确保材质可用
            if (chunkMaterial == null)
            {
                if (tileAtlasConfig != null && tileAtlasConfig.atlasTexture != null)
                {
                    chunkMaterial = CreateAtlasMaterial(tileAtlasConfig.atlasTexture);
                    Debug.Log($"[ChunkViewManager] 从 TileAtlasConfig 创建 Unlit/Texture 材质: " +
                              $"atlas={tileAtlasConfig.atlasTexture.name}");
                }
                else
                {
                    chunkMaterial = CreateFallbackMaterial();
                    Debug.Log("[ChunkViewManager] 无 TileAtlasConfig，使用 fallback 材质");
                }
            }

            // 订阅 WorldData 事件
            worldData.OnChunkAdded   += OnChunkAdded;
            worldData.OnChunkRemoved += OnChunkRemoved;
            worldData.OnBlockChanged += OnBlockChanged;
            foreach (var chunk in worldData.LoadedChunks) CreateChunkView(chunk);

            Debug.Log($"[ChunkViewManager] 已初始化: tileSize={tileSize}, " +
                      $"chunkWorld=({chunkWorldW:F1},{chunkWorldH:F1}), " +
                      $"atlas={tileAtlasConfig?.name ?? "无"}, " +
                      $"material={chunkMaterial.name}");
        }

        void OnDestroy()=>Shutdown();
        public void Shutdown()
        {
            // 取消订阅
            if (worldData != null)
            {
                worldData.OnChunkAdded   -= OnChunkAdded;
                worldData.OnChunkRemoved -= OnChunkRemoved;
                worldData.OnBlockChanged -= OnBlockChanged;
            }

            // 清理所有 view
            foreach (var kv in chunkViews)
            {
                if (kv.Value != null)
                {
                    kv.Value.SetActive(false);
                    foreach (var f in kv.Value.GetComponentsInChildren<MeshFilter>()) if(f.sharedMesh != null) { if(Application.isPlaying) Destroy(f.sharedMesh); else DestroyImmediate(f.sharedMesh); }
                    if(Application.isPlaying) Destroy(kv.Value); else DestroyImmediate(kv.Value);
                }
            }
            chunkViews.Clear();
            worldData=null;

            // 清理自动创建的材质
            if (chunkMaterial != null && chunkMaterial.name.StartsWith("ChunkDebug_"))
            {
                if (Application.isPlaying)
                    Destroy(chunkMaterial);
                else
                    DestroyImmediate(chunkMaterial);
                chunkMaterial=null;
            }
        }

        // ═══════════════════════════════════════
        //  事件处理
        // ═══════════════════════════════════════

        /// <summary>
        /// Chunk 被加载 → 创建渲染 GameObject。
        /// </summary>
        void OnChunkAdded(ChunkData chunkData)
        {
            ChunkCoordinate pos = chunkData.Position;

            // 防御：如果已有 view 则先销毁旧 view
            if (chunkViews.TryGetValue(pos, out var existingGO))
            {
                Debug.LogWarning($"[ChunkViewManager] 重复添加 {pos}，先销毁旧 view");
                DestroyChunkView(pos);
            }

            CreateChunkView(chunkData);
            RefreshNeighbors(pos);
        }

        /// <summary>
        /// Chunk 被卸载 → 销毁渲染 GameObject。
        /// </summary>
        void OnChunkRemoved(ChunkData chunkData)
        {
            DestroyChunkView(chunkData.Position);
            RefreshNeighbors(chunkData.Position);
        }

        void RefreshNeighbors(ChunkCoordinate p)
        {
            // Includes diagonals for future corner-aware autotiles.
            for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                if (dx != 0 || dy != 0) Rebuild(new ChunkCoordinate(p.x + dx, p.y + dy));
        }
        void OnBlockChanged(BlockCoordinate p, BlockData old, BlockData next)
        {
            var center = WorldMath.BlockToChunk(p,worldData.Settings);
            Rebuild(center);
            WorldMath.BlockToLocal(p,out int lx,out int ly,worldData.Settings);
            if(lx==0) Rebuild(new ChunkCoordinate(center.x-1,center.y));
            if(ly==0) Rebuild(new ChunkCoordinate(center.x,center.y-1));
            if(lx==worldData.Settings.ChunkSizeX-1) Rebuild(new ChunkCoordinate(center.x+1,center.y));
            if(ly==worldData.Settings.ChunkSizeY-1) Rebuild(new ChunkCoordinate(center.x,center.y+1));
            if ((lx == 0 || lx == worldData.Settings.ChunkSizeX - 1) &&
                (ly == 0 || ly == worldData.Settings.ChunkSizeY - 1))
                Rebuild(new ChunkCoordinate(center.x + (lx == 0 ? -1 : 1), center.y + (ly == 0 ? -1 : 1)));
        }
        void Rebuild(ChunkCoordinate c)
        { if(worldData.TryGetChunk(c,out var chunk)) { DestroyChunkView(c); CreateChunkView(chunk); } }

        // ═══════════════════════════════════════
        //  View 创建/销毁
        // ═══════════════════════════════════════

        void CreateChunkView(ChunkData chunkData)
        {
            ChunkCoordinate pos = chunkData.Position;

            // ── 构建 Mesh（跨 Chunk 邻居查询 + TileAtlasConfig UV）──
            var neighborLookup = new WorldDataNeighborLookup(worldData, chunkData);
            Mesh mesh = ChunkRenderer.BuildMesh(chunkData, tileSize, tileAtlasConfig, neighborLookup);
            if (mesh == null && !System.Array.Exists(chunkData.Blocks.Raw,b => b.wallId != 0))
            {
                // 全 Air Chunk — 不创建 view（无渲染内容）
                if (logLifecycle)
                    Debug.Log($"[ChunkViewManager] {pos} 全 Air，跳过 view 创建");
                return;
            }

            // ── 创建 GameObject ──
            var go = new GameObject($"Chunk_{pos.ToKey()}");

            // 设置世界位置
            float worldX = pos.x * chunkWorldW;
            float worldY = pos.y * chunkWorldH;
            go.transform.SetParent(transform);
            go.transform.localPosition = new Vector3(worldX, worldY, 0f);

            // ── 添加组件 ──
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = chunkMaterial;
            mr.sortingOrder = 0;
            ChunkSupplementRenderer.Add(go,chunkData,tileSize,tileAtlasConfig,chunkMaterial,catalog);

            chunkViews[pos] = go;

/*            if (logLifecycle)
                Debug.Log($"[ChunkViewManager] ✓ {pos} view 已创建 → worldPos=({worldX:F1},{worldY:F1})");*/
        }

        void DestroyChunkView(ChunkCoordinate pos)
        {
            if (!chunkViews.TryGetValue(pos, out var go))
                return;
            go.SetActive(false);

            // 释放 Mesh 内存（GameObject 销毁不会自动清理 sharedMesh）
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
            if (mf.sharedMesh != null)
            {
                if (Application.isPlaying)
                    Destroy(mf.sharedMesh);
                else
                    DestroyImmediate(mf.sharedMesh);
            }

            if (Application.isPlaying) Destroy(go); else DestroyImmediate(go);
            chunkViews.Remove(pos);

            if (logLifecycle)
                Debug.Log($"[ChunkViewManager] ✗ {pos} view 已销毁");
        }

        // ═══════════════════════════════════════
        //  材质创建
        // ═══════════════════════════════════════

        /// <summary>
        /// 从 atlas texture 创建 Unlit/Texture 材质。
        /// 使用 "Unlit/Texture" shader — 不需要光照，直接采样图集。
        /// </summary>
        static Material CreateAtlasMaterial(Texture2D atlasTexture)
        {
            var shader = Shader.Find("Unlit/Texture");
            if (shader == null)
            {
                Debug.LogWarning("[ChunkViewManager] Unlit/Texture shader 不可用，回退到 Standard");
                shader = Shader.Find("Standard");
            }

            var mat = new Material(shader);
            mat.name = "ChunkDebug_Atlas";
            mat.mainTexture = atlasTexture;
            Texture2D mainTex = mat.mainTexture as Texture2D;
            mainTex.filterMode = FilterMode.Point; // 像素风格 tile，无模糊
            return mat;
        }

        /// <summary>
        /// 创建简单的 Unlit/Color 材质用于无 atlas 时的调试渲染。
        /// </summary>
        static Material CreateFallbackMaterial()
        {
            var shader = Shader.Find("Unlit/Color");
            if (shader == null)
                shader = Shader.Find("Sprites/Default");

            var mat = new Material(shader != null ? shader : Shader.Find("Standard"));
            mat.name = "ChunkDebug_Fallback";
            mat.color = new Color(0.5f, 0.5f, 0.5f, 1f);
            return mat;
        }

        // ═══════════════════════════════════════
        //  调试
        // ═══════════════════════════════════════

        public override string ToString()
            => $"ChunkViewManager[views={chunkViews.Count}, atlas={tileAtlasConfig?.name ?? "无"}]";
    }
}
