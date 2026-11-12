using System;
using System.Collections.Generic;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    public class StructureObjectViewManager : MonoBehaviour
    {
        WorldData world;
        WorldContentCatalog catalog;
        public StructureObjectStateStore States { get; private set; }
        readonly Dictionary<string, StructureObjectView> views = new Dictionary<string, StructureObjectView>();
        readonly Dictionary<string, StructureInstance> owners = new Dictionary<string, StructureInstance>();
        public int ViewCount => views.Count;
        public IEnumerable<StructureObjectView> Views => views.Values;
        bool dirty;
        void Start()
        {
            if(world != null) return;
            var b = GetComponent<RuntimeBootstrap>();
            if(b!=null&&b.Data!=null)Initialize(b.Data,b.WorldId);
        }
        public void Initialize(WorldData data,string worldId)
        {
            if(world!=null)Shutdown();
            world = data; catalog = WorldContentCatalog.Load();
            if (catalog == null) throw new InvalidOperationException("World content catalog missing");
            States = new StructureObjectStateStore(worldId);
            world.OnChunkAdded += Added; world.OnChunkRemoved += Removed; world.OnBlockChanged += BlockChanged;
            dirty = true;
        }
        void Added(ChunkData c) { dirty = true; }
        void Removed(ChunkData c) { dirty = true; }
        void BlockChanged(BlockCoordinate p, BlockData old, BlockData next) { dirty = true; }
        void LateUpdate() { if (dirty) { dirty = false; Sync(); } }
        bool Loaded(Rect cells)
        {
            var min = StructureSpace.ChunkAt(cells.min,world.Settings.ChunkSizeX,world.Settings.ChunkSizeY);
            var max = StructureSpace.ChunkAt(cells.max - Vector2.one * 0.001f,world.Settings.ChunkSizeX,world.Settings.ChunkSizeY);
            for (int y = min.y; y <= max.y; y++) for(int x = min.x; x <= max.x; x++)
                if (world.IsChunkLoaded(new ChunkCoordinate(x,y))) return true;
            return false;
        }
        public void Sync()
        {
            var needed = new HashSet<string>();
            foreach (var instance in world.StructureManifest.AllStructures)
            {
                var template = instance.Template;
                if (template == null || template.Objects == null) continue;
                var reserved=instance.ReservedBounds;
                if(!Loaded(Rect.MinMaxRect(reserved.MinX,reserved.MinY,reserved.MaxX,reserved.MaxY)))continue;
                foreach (var p in template.Objects)
                {
                    var s = States.Get(instance,p,catalog);
                    if (!s.Present || s.Destroyed || s.Defeated) continue;
                    var art = catalog.Object(s.DefinitionId);
                    if (art == null) throw new InvalidOperationException("Missing art definition " + s.DefinitionId);
                    var def = template.Definitions != null ? Array.Find(template.Definitions,d=>d.Id==s.DefinitionId) : null;
                    if (def == null) def = art;
                    Vector2 anchor = s.LocalPosition + new Vector2(instance.Bounds.MinX,instance.Bounds.MinY);
                    Rect rect = StructureSpace.ObjectBounds(anchor,def.Size,def.Pivot,p.FlipX,p.FlipY,p.Rotation);
                    if (!Loaded(rect)) continue;
                    if (!Supported(anchor,def) && def.OnSupportLost == SupportLoss.Destroy)
                    {
                        if (def.OnSupportLost == SupportLoss.Destroy) { s.Destroyed = true; States.Save(); }
                        continue;
                    }
                    needed.Add(s.Id);
                    if (views.ContainsKey(s.Id)) continue;
                    bool spawn = def.Kind == StructureObjectKind.EnemySpawn || def.Kind == StructureObjectKind.BossSpawn;
                    var go = art.Prefab != null && !spawn ? Instantiate(art.Prefab,transform) : new GameObject(def.DisplayName);
                    go.layer=gameObject.layer;
                    go.transform.SetParent(transform,false); go.transform.position = (Vector3)(anchor * world.Settings.TileSize);
                    go.transform.rotation=Quaternion.Euler(0,0,p.Rotation);
                    var v = go.GetComponent<StructureObjectView>() ?? go.AddComponent<StructureObjectView>();
                    v.Initialize(def,art,s,States,p.FlipX,p.FlipY,world.Settings.TileSize); views.Add(s.Id,v); owners[s.Id] = instance;
                    if(spawn) go.AddComponent<StructureSpawnPoint>().Initialize(s,def,art.Prefab,States);
                }
            }
            var remove = new List<string>(); foreach (var pair in views) if (!needed.Contains(pair.Key)) remove.Add(pair.Key);
            foreach (var id in remove) { if(views[id]!=null) Destroy(views[id].gameObject); views.Remove(id); owners.Remove(id); }
            States.SaveIfDirty();
        }
        bool Supported(Vector2 anchor, StructureObjectDefinition def)
        {
            if (def.Support == ObjectSupport.None) return true;
            var r = StructureSpace.ObjectBounds(anchor,def.Size,def.Pivot);
            var p = def.Support == ObjectSupport.Floor ? new Vector2(r.center.x,r.yMin-0.01f)
                : def.Support == ObjectSupport.Ceiling ? new Vector2(r.center.x,r.yMax+0.01f) : r.center;
            var c = new BlockCoordinate(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
            if (!world.TryGetBlock(c,out var b)) return true; // 未加载的支撑数据不当作损坏。
            return def.Support == ObjectSupport.Wall ? b.wallId != 0 : WorldDatabase.IsSolid((BlockType)b.typeId);
        }
        void OnDestroy()=>Shutdown();
        public void Shutdown()
        {
            if (world != null) { world.OnChunkAdded -= Added; world.OnChunkRemoved -= Removed; world.OnBlockChanged -= BlockChanged; }
            foreach(var v in views.Values)if(v!=null){v.gameObject.SetActive(false);if(Application.isPlaying)Destroy(v.gameObject);else DestroyImmediate(v.gameObject);}
            views.Clear();owners.Clear();world=null;States=null;dirty=false;
        }
    }
}
