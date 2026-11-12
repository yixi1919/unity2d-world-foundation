using System;
using UnityEngine;

namespace RandomMap.Core
{
    public enum StructureObjectKind { Decoration, Door, Chest, Furniture, EnemySpawn, BossSpawn }
    public enum ObjectCollision { None, Box, Polygon, OneWay, Trigger }
    public enum ObjectSupport { None, Floor, Wall, Ceiling }
    public enum SupportLoss { Remain, Destroy }

    [Serializable]
    public class BlockVisualDefinition
    {
        public BlockType Type;
        public string Id;
        public Sprite Sprite;
        public bool Solid = true;
        public string Category = "地形";
    }

    [Serializable]
    public class WallVisualDefinition
    {
        public WallType Type;
        public string Id;
        public Sprite Sprite;
    }

    [Serializable]
    public class ObjectLootChoice
    {
        public string ItemId;
        [Min(0)] public float Weight = 1;
    }

    [Serializable]
    public class StructureObjectDefinition
    {
        public string Id;
        public string DisplayName;
        public StructureObjectKind Kind;
        public Sprite Sprite;
        public Sprite AlternateSprite;
        public GameObject Prefab;
        public Vector2 Size = Vector2.one;
        public Vector2 Pivot = new Vector2(0.5f, 0f);
        public ObjectCollision Collision;
        public Vector2[] Polygon = Array.Empty<Vector2>();
        public ObjectSupport Support;
        public SupportLoss OnSupportLost;
        public bool Destructible = true;
        public int SortingOrder = 10;
        public string[] InitialItems = Array.Empty<string>();
        public ObjectLootChoice[] Loot = Array.Empty<ObjectLootChoice>();
        [Min(0)] public int LootRolls;
        public float SpawnCooldown = 30f;
        [Tooltip("占位尖顶使用三角形 Sprite 网格；正式透明尖顶素材可关闭。")]
        public bool TrianglePlaceholder;
    }

    [CreateAssetMenu(menuName = "RandomMap/World Content Catalog")]
    public class WorldContentCatalog : ScriptableObject
    {
        public BlockVisualDefinition[] Blocks = Array.Empty<BlockVisualDefinition>();
        public WallVisualDefinition[] Walls = Array.Empty<WallVisualDefinition>();
        public StructureObjectDefinition[] Objects = Array.Empty<StructureObjectDefinition>();
        public static WorldContentCatalog Load() => Resources.Load<WorldContentCatalog>("WorldContent/Catalog");
        public BlockVisualDefinition Block(BlockType type) => Array.Find(Blocks, b => b.Type == type);
        public WallVisualDefinition Wall(WallType type) => Array.Find(Walls, b => b.Type == type);
        public StructureObjectDefinition Object(string id) => Array.Find(Objects, b => b.Id == id);
    }
}
