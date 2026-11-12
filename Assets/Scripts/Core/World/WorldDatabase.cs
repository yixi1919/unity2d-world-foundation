namespace RandomMap.Core
{
    /// <summary>
    /// 世界静态数据库。
    ///
    /// 存储每种 BlockType / WallType / LiquidType 的类型固有属性。
    /// 通过数组索引（BlockType cast → int）实现 O(1) 零分配查询。
    ///
    /// 类型属性与实例属性的分离：
    ///   - BlockTypeInfo（此处）: 类型固有，如 IsSolid、Hardness。从 BlockType 查表。
    ///   - BlockFlags（BlockData 中）:  实例状态，如 PlayerPlaced、Damaged。存储在 BlockData.flags。
    ///
    /// 未来可用 ScriptableObject 或 JSON 替代硬编码初始化。
    /// </summary>
    public static class WorldDatabase
    {
        // ───────────────────────────────
        //  Block 类型信息
        // ───────────────────────────────

        static BlockTypeInfo[] blockInfo;
        static string[] wallNames;
        static string[] liquidNames;
        static string[] biomeNames;

        // ───────────────────────────────
        //  初始化
        // ───────────────────────────────

        static WorldDatabase()
        {
            InitializeBlockDatabase();
            InitializeWallDatabase();
            InitializeLiquidDatabase();
            InitializeBiomeDatabase();
        }

        static void InitializeBlockDatabase()
        {
            int count = (int)BlockType.Torch + 1;
            blockInfo = new BlockTypeInfo[count];

            // 默认值
            for (int i = 0; i < count; i++)
            {
                blockInfo[i] = new BlockTypeInfo
                {
                    name     = $"Unknown_{i}",
                    hardness = 0.5f,
                    solid    = true,
                    opaque   = true,
                };
            }

            // ── 空 ──
            SetBlock(BlockType.Air, "Air", solid: false, opaque: false, hardness: 0f);

            // ── 基础地形 ──
            SetBlock(BlockType.Stone,  "Stone",  hardness: 3f);
            SetBlock(BlockType.Dirt,   "Dirt",   hardness: 1f);
            SetBlock(BlockType.Grass,  "Grass",  hardness: 1.2f);
            SetBlock(BlockType.Sand,   "Sand",   hardness: 0.8f, opaque: false);
            SetBlock(BlockType.Clay,   "Clay",   hardness: 1.5f);
            SetBlock(BlockType.Snow,   "Snow",   hardness: 0.5f, opaque: false);
            SetBlock(BlockType.Ice,    "Ice",    hardness: 0.7f, opaque: false);
            SetBlock(BlockType.Gravel, "Gravel", hardness: 1f, opaque: false);

            // ── 矿石 ──
            SetBlock(BlockType.IronOre,    "Iron Ore",    hardness: 4f);
            SetBlock(BlockType.CopperOre,  "Copper Ore",  hardness: 3.5f);
            SetBlock(BlockType.CoalOre,    "Coal Ore",    hardness: 2.5f);
            SetBlock(BlockType.GoldOre,    "Gold Ore",    hardness: 5f);
            SetBlock(BlockType.DiamondOre, "Diamond Ore", hardness: 8f);

            // ── 建筑 ──
            SetBlock(BlockType.Wood,       "Wood",        hardness: 1.5f, flammable: true);
            SetBlock(BlockType.Planks,     "Planks",      hardness: 1.2f, flammable: true);
            SetBlock(BlockType.Brick,      "Brick",       hardness: 3f);
            SetBlock(BlockType.StoneBrick, "Stone Brick", hardness: 3.5f);
            SetBlock(BlockType.Glass,      "Glass",       hardness: 1f, opaque: false);

            // ── 植物 ──
            SetBlock(BlockType.GrassPlant, "Grass",       solid: false, opaque: false, hardness: 0.1f, plant: true, replaceable: true);
            SetBlock(BlockType.FlowerRed,  "Red Flower",  solid: false, opaque: false, hardness: 0.1f, plant: true, replaceable: true);
            SetBlock(BlockType.FlowerBlue, "Blue Flower", solid: false, opaque: false, hardness: 0.1f, plant: true, replaceable: true);
            SetBlock(BlockType.Bush,       "Bush",        solid: false, opaque: false, hardness: 0.3f, plant: true);
            SetBlock(BlockType.TreeTrunk,  "Tree Trunk",  hardness: 1.5f, flammable: true);
            SetBlock(BlockType.TreeLeaves, "Tree Leaves", hardness: 0.2f, opaque: false, flammable: true, solid: false);
            SetBlock(BlockType.Cactus,     "Cactus",      hardness: 0.6f, opaque: false);

            // ── 功能 ──
            SetBlock(BlockType.CraftingTable, "Crafting Table", hardness: 1.5f, flammable: true, interactive: true);
            SetBlock(BlockType.Furnace,       "Furnace",        hardness: 4f,   interactive: true);
            SetBlock(BlockType.Chest,         "Chest",          hardness: 1.5f, interactive: true);
            SetBlock(BlockType.Door,          "Door",           hardness: 2f,   opaque: false, solid: false, interactive: true);
            SetBlock(BlockType.Torch,         "Torch",          hardness: 0.1f, opaque: false, solid: false, plant: true, replaceable: true);
        }

        static void SetBlock(BlockType type, string name,
            bool solid = true, bool opaque = true, float hardness = 1f,
            bool flammable = false, bool plant = false,
            bool replaceable = false, bool interactive = false)
        {
            blockInfo[(int)type] = new BlockTypeInfo
            {
                name        = name,
                solid       = solid,
                opaque      = opaque,
                hardness    = hardness,
                flammable   = flammable,
                plant       = plant,
                replaceable = replaceable,
                interactive = interactive,
            };
        }

        static void InitializeWallDatabase()
        {
            int count = (int)WallType.Fence + 1;
            wallNames = new string[count];
            for (int i = 0; i < count; i++)
                wallNames[i] = $"UnknownWall_{i}";

            wallNames[(int)WallType.None]       = "None";
            wallNames[(int)WallType.StoneWall]  = "Stone Wall";
            wallNames[(int)WallType.WoodWall]   = "Wood Wall";
            wallNames[(int)WallType.BrickWall]  = "Brick Wall";
            wallNames[(int)WallType.PlanksWall] = "Planks Wall";
            wallNames[(int)WallType.GlassWall]  = "Glass Wall";
            wallNames[(int)WallType.DirtWall]   = "Dirt Wall";
            wallNames[(int)WallType.IronWall]   = "Iron Wall";
            wallNames[(int)WallType.CopperWall] = "Copper Wall";
            wallNames[(int)WallType.CoalWall]   = "Coal Wall";
            wallNames[(int)WallType.GoldWall]   = "Gold Wall";
            wallNames[(int)WallType.Fence]      = "Fence";
        }

        static void InitializeLiquidDatabase()
        {
            int count = (int)LiquidType.Acid + 1;
            liquidNames = new string[count];
            for (int i = 0; i < count; i++)
                liquidNames[i] = $"UnknownLiquid_{i}";

            liquidNames[(int)LiquidType.None]  = "None";
            liquidNames[(int)LiquidType.Water] = "Water";
            liquidNames[(int)LiquidType.Lava]  = "Lava";
            liquidNames[(int)LiquidType.Oil]   = "Oil";
            liquidNames[(int)LiquidType.Acid]  = "Acid";
        }

        static void InitializeBiomeDatabase()
        {
            int count = (int)BiomeType.Hell + 1;
            biomeNames = new string[count];
            for (int i = 0; i < count; i++)
                biomeNames[i] = $"UnknownBiome_{i}";

            biomeNames[(int)BiomeType.Plains]      = "Plains";
            biomeNames[(int)BiomeType.Forest]      = "Forest";
            biomeNames[(int)BiomeType.Desert]      = "Desert";
            biomeNames[(int)BiomeType.Mountain]    = "Mountain";
            biomeNames[(int)BiomeType.Swamp]       = "Swamp";
            biomeNames[(int)BiomeType.Tundra]      = "Tundra";
            biomeNames[(int)BiomeType.Ocean]       = "Ocean";
            biomeNames[(int)BiomeType.Jungle]      = "Jungle";
            biomeNames[(int)BiomeType.Taiga]       = "Taiga";
            biomeNames[(int)BiomeType.Savannah]    = "Savannah";
            biomeNames[(int)BiomeType.Snow]        = "Snow";
            biomeNames[(int)BiomeType.Corruption]  = "Corruption";
            biomeNames[(int)BiomeType.Mushroom]    = "Mushroom";
            biomeNames[(int)BiomeType.Underground] = "Underground";
            biomeNames[(int)BiomeType.DeepCavern]  = "Deep Cavern";
            biomeNames[(int)BiomeType.Hell]        = "Hell";
        }

        // ═══════════════════════════════════════
        //  公开查询 API — Block
        // ═══════════════════════════════════════

        static ref readonly BlockTypeInfo GetInfo(BlockType type)
        {
            int i = (int)type;
            if ((uint)i >= (uint)blockInfo.Length)
                return ref blockInfo[0]; // fallback to Air
            return ref blockInfo[i];
        }

        /// <summary>让碰撞与地形查询读取同一素材目录的实心配置。</summary>
        public static void ApplyCatalog(WorldContentCatalog catalog)
        {
            InitializeBlockDatabase();
            if(catalog==null)return;
            foreach(var definition in catalog.Blocks)
            {
                int index=(int)definition.Type;if(index==0)continue;
                if(index>=blockInfo.Length)System.Array.Resize(ref blockInfo,index+1);
                blockInfo[index].solid=definition.Solid;
                if(blockInfo[index].name==null){blockInfo[index].name=definition.Type.ToString();blockInfo[index].hardness=1f;}
            }
        }

        /// <summary>获取 Block 名称。</summary>
        public static string GetBlockName(BlockType type) => GetInfo(type).name;

        /// <summary>是否为固体（实体不可通行）。</summary>
        public static bool IsSolid(BlockType type) => GetInfo(type).solid;

        /// <summary>是否为不透明（阻挡光线）。</summary>
        public static bool IsOpaque(BlockType type) => GetInfo(type).opaque;

        /// <summary>是否可燃。</summary>
        public static bool IsFlammable(BlockType type) => GetInfo(type).flammable;

        /// <summary>是否为植物。</summary>
        public static bool IsPlant(BlockType type) => GetInfo(type).plant;

        /// <summary>是否可被替换（如草、花被方块放置时覆盖）。</summary>
        public static bool IsReplaceable(BlockType type) => GetInfo(type).replaceable;

        /// <summary>是否可交互（打开 UI、开关等）。</summary>
        public static bool IsInteractive(BlockType type) => GetInfo(type).interactive;

        /// <summary>获取挖掘硬度（时间系数）。</summary>
        public static float GetHardness(BlockType type) => GetInfo(type).hardness;

        /// <summary>是否是固体（考虑 BlockData 中的实例状态）。</summary>
        public static bool IsSolid(BlockData block) => IsSolid(block.Type);

        // ═══════════════════════════════════════
        //  公开查询 API — Wall / Liquid / Biome
        // ═══════════════════════════════════════

        public static string GetWallName(WallType wall)
        {
            int i = (int)wall;
            if ((uint)i >= (uint)wallNames.Length) return "Unknown";
            return wallNames[i];
        }

        public static string GetLiquidName(LiquidType liquid)
        {
            int i = (int)liquid;
            if ((uint)i >= (uint)liquidNames.Length) return "Unknown";
            return liquidNames[i];
        }

        public static string GetBiomeName(BiomeType biome)
        {
            int i = (int)biome;
            if ((uint)i >= (uint)biomeNames.Length) return "Unknown";
            return biomeNames[i];
        }

        // ═══════════════════════════════════════
        //  BlockTypeInfo — 类型固有属性
        // ═══════════════════════════════════════

        struct BlockTypeInfo
        {
            public string name;
            public bool   solid;
            public bool   opaque;
            public bool   flammable;
            public bool   plant;
            public bool   replaceable;
            public bool   interactive;
            public float  hardness;
        }
    }
}
