using System;
using System.Collections.Generic;
using System.IO;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    [Serializable]
    public class StructureObjectState
    {
        public string Id;
        public string DefinitionId;
        public Vector2 LocalPosition;
        public bool Present;
        public bool Destroyed;
        public bool Open;
        public bool Spawned;
        public bool Defeated;
        public long NextSpawnUtcTicks;
        public string[] Items = Array.Empty<string>();
    }

    [Serializable]
    class StructureObjectSave { public int Version = 1; public List<StructureObjectState> States = new List<StructureObjectState>(); }

    public class StructureObjectStateStore
    {
        readonly string worldId;
        readonly Dictionary<string, StructureObjectState> states = new Dictionary<string, StructureObjectState>();
        bool dirty;
        public int Count => states.Count;
        public StructureObjectStateStore(string worldId)
        {
            this.worldId = worldId;
            string p = WorldSavePaths.PathFor(worldId, "objects.dat");
            if (!File.Exists(p)) return;
            using var r = new BinaryReader(File.OpenRead(p));
            var data = JsonUtility.FromJson<StructureObjectSave>(r.ReadString());
            if (data == null || data.Version != 1) throw new InvalidDataException("Unsupported object state version");
            foreach (var s in data.States) states.Add(s.Id, s);
        }

        public StructureObjectState Get(StructureInstance instance, StructureObjectPlacement p, WorldContentCatalog catalog)
        {
            string id = instance.InstanceId + "/" + p.LocalId;
            if (states.TryGetValue(id, out var existing)) return existing;
            string selected = p.Resolve(instance.Seed);
            var def = instance.Template.Definitions != null ? Array.Find(instance.Template.Definitions, d => d.Id == selected) : null;
            if (def == null && selected != null) def = catalog.Object(selected);
            if (selected != null && def == null) throw new InvalidOperationException("Missing object " + selected);
            var s = new StructureObjectState { Id = id, DefinitionId = selected, Present = selected != null,
                LocalPosition = p.ResolvedPosition(instance.Seed), Items = def != null && def.InitialItems != null ? (string[])def.InitialItems.Clone() : Array.Empty<string>() };
            if(def!=null&&def.Loot!=null&&def.Loot.Length>0&&def.LootRolls>0)
            {
                var loot=new List<ObjectLootChoice>(def.Loot);loot.Sort((a,b)=>string.CompareOrdinal(a.ItemId,b.ItemId));
                var items=new List<string>(s.Items);float total=0;foreach(var c in loot)total+=Mathf.Max(0,c.Weight);
                for(int roll=0;roll<def.LootRolls&&total>0;roll++)
                {
                    float pick=ContentIdentity.Unit(instance.Seed,p.LocalId,"loot."+roll)*total;
                    foreach(var c in loot){pick-=Mathf.Max(0,c.Weight);if(pick<0){items.Add(c.ItemId);break;}}
                }
                s.Items=items.ToArray();
            }
            states.Add(id, s); dirty=true; return s;
        }
        public void SaveIfDirty(){if(dirty)Save();}
        public void Save()
        {
            var data = new StructureObjectSave { States = new List<StructureObjectState>(states.Values) };
            data.States.Sort((a,b) => string.CompareOrdinal(a.Id,b.Id));
            WorldSavePaths.WriteAtomic(WorldSavePaths.PathFor(worldId,"objects.dat"), w => w.Write(JsonUtility.ToJson(data)));
            dirty=false;
        }
    }
}
