#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using RandomMap.Core;
using RandomMap.Runtime;
using UnityEditor;
using UnityEngine;

namespace RandomMap.Editor
{
    public static class WorldContentSetup
    {
        public const string CatalogPath = "Assets/Resources/WorldContent/Catalog.asset";

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = path.Substring(0, path.LastIndexOf('/'));
            Folder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(parent.Length + 1));
        }

        static Sprite CopySprite(string source, string path)
        {
            Folder(path.Substring(0, path.LastIndexOf('/')));
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) == null && !AssetDatabase.CopyAsset(source, path))
                throw new IOException("Cannot copy " + source);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = StructureSpace.PixelsPerCell;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.isReadable = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Tools/RandomMap/Setup World Content")]
        public static void Setup()
        {
            foreach (string p in new[] { "Tiles", "Walls", "Props/Architecture", "Props/Doors", "Props/Chests", "Props/Furniture", "Props/Decoration", "Actors" })
                Folder("Assets/WorldContent/Art/" + p);
            Folder("Assets/WorldContent/Structures/Templates");
            Folder("Assets/WorldContent/Structures/PlacementProfiles");
            Folder("Assets/WorldContent/Generated");
            Folder("Assets/Resources/WorldContent");
            var catalog = AssetDatabase.LoadAssetAtPath<WorldContentCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<WorldContentCatalog>();
                var blocks = new List<BlockVisualDefinition>();
                foreach (BlockType type in Enum.GetValues(typeof(BlockType)))
                {
                    if (type == BlockType.Air) continue;
                    var sprite = PlaceholderSprite("Assets/WorldContent/Art/Tiles/" + type + ".png",(int)type,false);
                    blocks.Add(new BlockVisualDefinition { Type = type, Id = "block." + type.ToString().ToLowerInvariant(), Sprite = sprite,
                        Category = (ushort)type >= 20 ? "建筑与物件占位" : "地形", Solid = WorldDatabase.IsSolid(type) });
                }
                catalog.Blocks = blocks.ToArray();
                var walls = new List<WallVisualDefinition>();
                foreach (WallType type in Enum.GetValues(typeof(WallType)))
                    if (type != WallType.None) walls.Add(new WallVisualDefinition { Type = type, Id = "wall." + type.ToString().ToLowerInvariant(),
                        Sprite = PlaceholderSprite("Assets/WorldContent/Art/Walls/" + type + ".png",(int)type,true) });
                catalog.Walls = walls.ToArray();
                catalog.Objects = new[] {
                    Obj("roof", "尖顶", "Architecture", new Vector2(6,3), StructureObjectKind.Decoration),
                    Obj("door", "木门", "Doors", new Vector2(1,3), StructureObjectKind.Door),
                    Obj("chest", "宝箱", "Chests", new Vector2(2,1), StructureObjectKind.Chest),
                    Obj("table", "桌子", "Furniture", new Vector2(3,2), StructureObjectKind.Furniture),
                    Obj("vase", "花瓶", "Decoration", new Vector2(1,1), StructureObjectKind.Decoration),
                    Obj("enemy", "敌人出生点", "Decoration", new Vector2(1,2), StructureObjectKind.EnemySpawn),
                    Obj("boss", "Boss 出生点", "Decoration", new Vector2(4,5), StructureObjectKind.BossSpawn)
                };
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            BuildAtlas(catalog);
            const string materialPath="Assets/Resources/WorldContent/WorldMaterial.mat";
            if(AssetDatabase.LoadAssetAtPath<Material>(materialPath)==null)
                AssetDatabase.CreateAsset(new Material(Shader.Find("RandomMap/WorldUnlit")),materialPath);
            AssetDatabase.SaveAssets();
            Debug.Log("[WorldContent] 素材目录、定义与 64 像素规则图集已就绪。");
        }

        static StructureObjectDefinition Obj(string id, string name, string folder, Vector2 size, StructureObjectKind kind)
        {
            var o = new StructureObjectDefinition { Id = "object." + id, DisplayName = name, Kind = kind, Size = size,
                Sprite = CopySprite("Assets/Sprite/64/" + (kind == StructureObjectKind.Decoration ? "3" : "4") + ".png",
                    "Assets/WorldContent/Art/Props/" + folder + "/" + id + ".png"),
                Support = kind == StructureObjectKind.Decoration ? ObjectSupport.None : ObjectSupport.Floor,
                Collision = kind == StructureObjectKind.Door || kind == StructureObjectKind.Furniture ? ObjectCollision.Box : ObjectCollision.None };
            if (id == "roof") { o.TrianglePlaceholder = true; o.Collision = ObjectCollision.Polygon; o.Polygon = new[] { new Vector2(-3,0), new Vector2(3,0), new Vector2(0,3) }; }
            if (id == "chest") o.InitialItems = new[] { "placeholder.coin", "placeholder.potion" };
            return o;
        }

        static Sprite PlaceholderSprite(string path,int id,bool wall)
        {
            Folder(path.Substring(0,path.LastIndexOf('/')));
            var texture=new Texture2D(64,64,TextureFormat.RGBA32,false);
            // Stable per-type hues; walls remain visibly brighter than foreground.
            var color=Color.HSVToRGB(Mathf.Repeat(id*0.618034f,1f),wall?0.3f:0.5f,wall?0.95f:0.42f);
            var pixels=new Color[64*64];for(int i=0;i<pixels.Length;i++)pixels[i]=color;
            texture.SetPixels(pixels);texture.Apply();File.WriteAllBytes(path,texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);AssetDatabase.ImportAsset(path,ImportAssetOptions.ForceUpdate);
            var importer=(TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType=TextureImporterType.Sprite;importer.spriteImportMode=SpriteImportMode.Single;
            importer.spritePixelsPerUnit=64;importer.filterMode=FilterMode.Point;importer.isReadable=true;
            importer.mipmapEnabled=false;importer.textureCompression=TextureImporterCompression.Uncompressed;importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        [MenuItem("Tools/RandomMap/Recolor Placeholder Tiles and Walls")]
        public static void RecolorPlaceholders()
        {
            var catalog=WorldContentCatalog.Load();
            foreach(var b in catalog.Blocks)b.Sprite=PlaceholderSprite("Assets/WorldContent/Art/Tiles/"+b.Type+".png",(int)b.Type,false);
            foreach(var w in catalog.Walls)w.Sprite=PlaceholderSprite("Assets/WorldContent/Art/Walls/"+w.Type+".png",(int)w.Type,true);
            EditorUtility.SetDirty(catalog);BuildAtlas(catalog);AssetDatabase.SaveAssets();
            Debug.Log("[WorldContent] 已更新深色物块与浅色墙体占位图及图集。");
        }

        [MenuItem("Tools/RandomMap/Rebuild World Atlas")]
        public static void Rebuild() => BuildAtlas(WorldContentCatalog.Load());

        public static void BuildAtlas(WorldContentCatalog catalog)
        {
            if (catalog == null) throw new InvalidOperationException("先执行 Setup World Content");
            const int size = 64, columns = 8;
            int total = catalog.Blocks.Length + catalog.Walls.Length;
            int rows = Mathf.CeilToInt(total / (float)columns);
            var atlas = new Texture2D(columns * size, rows * size, TextureFormat.RGBA32, false);
            var entries = new TileAtlasEntry[catalog.Blocks.Length];
            for (int i = 0; i < total; i++)
            {
                var sprite = i < entries.Length ? catalog.Blocks[i].Sprite : catalog.Walls[i - entries.Length].Sprite;
                if (sprite == null) throw new InvalidOperationException("Missing sprite at " + i);
                var source = sprite.texture; var rect = sprite.rect;
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                    atlas.SetPixel((i % columns) * size + x, (rows - 1 - i / columns) * size + y,
                        source.GetPixel(Mathf.FloorToInt(rect.x + x * rect.width / size), Mathf.FloorToInt(rect.y + y * rect.height / size)));
                if (i < entries.Length) entries[i] = new TileAtlasEntry { blockType = catalog.Blocks[i].Type, column = i % columns, row = i / columns };
            }
            atlas.Apply();
            const string path = "Assets/WorldContent/Generated/TerrainAtlas.png";
            File.WriteAllBytes(path, atlas.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(atlas);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.filterMode = FilterMode.Point; importer.mipmapEnabled = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.npotScale = TextureImporterNPOTScale.None; importer.SaveAndReimport();
            var config = AssetDatabase.LoadAssetAtPath<TileAtlasConfig>("Assets/Config/TileAtlasConfig.asset");
            config.atlasTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            config.tilePixelSize = size; config.entries = entries;
            EditorUtility.SetDirty(config);
        }
    }
}
#endif
