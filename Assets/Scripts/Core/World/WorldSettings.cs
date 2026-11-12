using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// 世界全局配置。通过 ScriptableObject 实现数据驱动，
    /// 不同世界尺寸/Chunk尺寸可在不修改代码的情况下切换。
    /// </summary>
    [CreateAssetMenu(fileName = "WorldSettings", menuName = "RandomMap/World Settings", order = 0)]
    public class WorldSettings : ScriptableObject
    {
        [Header("Chunk")]
        [Tooltip("Chunk 宽度（单位：Tile）。")]
        [SerializeField, Min(1)]
        private int chunkSizeX = StructureSpace.DefaultChunkSize;

        [Tooltip("Chunk 高度（单位：Tile）。")]
        [SerializeField, Min(1)]
        private int chunkSizeY = StructureSpace.DefaultChunkSize;

        [Header("World")]
        [Tooltip("世界宽度（单位：Chunk）。")]
        [SerializeField, Min(1)]
        private int worldWidthInChunks = 64;

        [Tooltip("世界高度（单位：Chunk）。")]
        [SerializeField, Min(1)]
        private int worldHeightInChunks = 16;

        [Header("Tile")]
        [Tooltip("单个 Tile 在世界空间中的大小（Unity 单位）。")]
        [SerializeField, Min(0.01f)]
        private float tileSize = StructureSpace.DefaultCellSize;

        [Header("Generation")]
        [Tooltip("世界生成种子。相同种子+相同配置 = 完全相同的地图。")]
        [SerializeField]
        private int seed;

        [Header("Origin")]
        [Tooltip("是否将世界原点 (0,0) 置于世界中心。否则左下角为原点。")]
        [SerializeField]
        private bool centerWorld = false;

        // ──────────────────────────
        //  Public Readonly Properties
        // ──────────────────────────

        public int ChunkSizeX => chunkSizeX;
        public int ChunkSizeY => chunkSizeY;

        /// <summary>世界总宽度（Block 单位）。</summary>
        public int WorldWidthInBlocks  => worldWidthInChunks * chunkSizeX;

        /// <summary>世界总高度（Block 单位）。</summary>
        public int WorldHeightInBlocks => worldHeightInChunks * chunkSizeY;

        public int WorldWidthInChunks  => worldWidthInChunks;
        public int WorldHeightInChunks => worldHeightInChunks;

        /// <summary>世界空间总宽度（Unity 单位）。</summary>
        public float WorldWidthInUnits  => WorldWidthInBlocks  * tileSize;

        /// <summary>世界空间总高度（Unity 单位）。</summary>
        public float WorldHeightInUnits => WorldHeightInBlocks * tileSize;

        public float TileSize   => tileSize;
        public int   Seed       => seed;
        public bool  CenterWorld => centerWorld;

        /// <summary>总 Chunk 数量。</summary>
        public int TotalChunkCount => worldWidthInChunks * worldHeightInChunks;

        /// <summary>每个 Chunk 包含的 Tile 数量。</summary>
        public int TilesPerChunk => chunkSizeX * chunkSizeY;

        // ──────────────────────────
        //  Runtime Singleton Access
        // ──────────────────────────

        static WorldSettings instance;
        public static WorldSettings CurrentOrNull => instance;
        /// <summary>预览临时切换，调用方必须恢复返回的配置。</summary>
        public static WorldSettings SwapCurrent(WorldSettings value) { var previous = instance; instance = value; return previous; }

        /// <summary>
        /// 当前激活的世界配置。由启动脚本在 Awake 时赋值。
        /// 在未赋值前访问会抛出异常，防止静默使用默认值。
        /// </summary>
        public static WorldSettings Instance
        {
            get
            {
                if (instance == null)
                    throw new System.InvalidOperationException(
                        "WorldSettings.Instance 未初始化。请在场景启动时赋值。");
                return instance;
            }
            set
            {
                if (instance != null && instance != value)
                    Debug.LogWarning($"WorldSettings.Instance 被覆盖: {instance.name} → {value?.name ?? "null"}");
                instance = value;
            }
        }

        void OnEnable()
        {
            // 仅加载配置资源时不改变正在运行的世界。
#if UNITY_EDITOR
            // 配置由世界入口显式赋值，加载素材库不能改变当前世界。
#endif
        }

        /// <summary>
        /// 运行时设置世界原点居中模式。
        /// 仅在 WorldSettings.Instance 赋值前调用有效。
        /// </summary>
        public void SetCenterWorld(bool value) => centerWorld = value;

        /// <summary>
        /// 运行时设置世界维度。仅在 Instance 赋值前调用有效。
        /// 用于 WorldPreviewGenerator 等需要自定义世界尺寸的场景。
        /// </summary>
        public void SetDimensions(int csx, int csy, int widthChunks, int heightChunks)
        {
            chunkSizeX = csx;
            chunkSizeY = csy;
            worldWidthInChunks = widthChunks;
            worldHeightInChunks = heightChunks;
        }

        void OnValidate()
        {
            // 确保属性计算的正确性由属性 getter 保证，无需额外逻辑。
        }
    }
}
