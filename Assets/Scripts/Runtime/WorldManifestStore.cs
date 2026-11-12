using System;
using System.Collections.Generic;
using System.IO;
using RandomMap.Core;
using RandomMap.Generation.Structure;
using UnityEngine;

namespace RandomMap.Runtime
{
    public static class WorldSavePaths
    {
        public static string PathFor(string worldId, string suffix)
            => Path.Combine(Application.persistentDataPath, "Worlds", ContentIdentity.Hash(worldId), suffix);
        public static void WriteAtomic(string path, Action<BinaryWriter> write)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + ".tmp";
            using (var w = new BinaryWriter(File.Create(temp))) write(w);
            if (File.Exists(path)) File.Replace(temp, path, null); else File.Move(temp, path);
        }
    }

    public static class WorldManifestStore
    {
        const int Magic = 0x524D5354;
        const int Version = 3;
        static string LegacyPath(int seed) => Path.Combine(Application.persistentDataPath, "world_" + seed + "_structures.dat");
        static string PathFor(int seed, string id) => id == null ? LegacyPath(seed) : WorldSavePaths.PathFor(id, "structures.dat");

        public static bool TryLoad(int seed, WorldSettings settings, out StructureManifest manifest, string worldId = null, bool migrateLegacy = false)
        {
            manifest = null;
            string path = PathFor(seed, worldId);
            bool migrating = migrateLegacy && !File.Exists(path) && worldId != null && File.Exists(LegacyPath(seed));
            if (migrating) path = LegacyPath(seed);
            if (!File.Exists(path)) return false;
            using var reader = new BinaryReader(File.OpenRead(path));
            manifest = Read(reader, seed, settings, worldId);
            if (migrating) Save(seed, settings, manifest, worldId);
            return true;
        }

        public static StructureManifest Read(BinaryReader reader, int seed, WorldSettings settings, string worldId = null)
        {
            if (reader.ReadInt32() != Magic) throw new InvalidDataException("Invalid structure manifest");
            int version = reader.ReadInt32();
            if (version != 1 && version != 2 && version != Version) throw new InvalidDataException("Unsupported manifest version " + version);
            if (reader.ReadInt32() != seed || reader.ReadInt32() != settings.WorldWidthInBlocks || reader.ReadInt32() != settings.WorldHeightInBlocks)
                throw new InvalidDataException("World seed or dimensions differ from saved world; create a new World ID.");
            int generationVersion = version >= 3 ? reader.ReadInt32() : 1;
            if (generationVersion < 1 || generationVersion > RandomMap.Generation.WorldGenerationProfile.CurrentVersion)
                throw new InvalidDataException("Unsupported world generation version" );
            var snapshots = new Dictionary<string, StructureTemplateSnapshot>();
            if (version >= 2)
            {
                if (reader.ReadString() != (worldId ?? "legacy." + seed)) throw new InvalidDataException("World ID mismatch");
                int n = reader.ReadInt32(); if (n < 0 || n > 100000) throw new InvalidDataException("Invalid snapshot count");
                for (int i = 0; i < n; i++)
                {
                    string hash = reader.ReadString();
                    string json = reader.ReadString();
                    var snap = JsonUtility.FromJson<StructureTemplateSnapshot>(json);
                    if (snap == null || snap.FormatVersion != 2 || snap.Width < 1 || snap.Width > 256 || snap.Height < 1 || snap.Height > 256 || snap.Cells.Length != snap.Width * snap.Height || snap.WallModes.Length != snap.Cells.Length || ContentIdentity.Hash(json) != hash)
                        throw new InvalidDataException("Invalid template snapshot: " + hash);
                    snapshots.Add(hash, snap);
                }
            }
            int count = reader.ReadInt32();
            if (count < 0 || count > 100000) throw new InvalidDataException("Invalid structure count");
            var loaded = new StructureManifest { GenerationVersion = generationVersion };
            for (int i = 0; i < count; i++)
            {
                var type = (StructureType)reader.ReadUInt16();
                var bounds = new StructureBoundingBox(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
                int instanceSeed = reader.ReadInt32(), index = reader.ReadInt32();
                string instanceId = version >= 2 ? reader.ReadString() : null;
                StructureTemplateSnapshot snap = null;
                if (version >= 2)
                {
                    string hash = reader.ReadString(); if (!string.IsNullOrEmpty(hash)) snap = snapshots[hash];
                }
                else
                {
                    var template = type == StructureType.Castle || type == StructureType.Dungeon
                        ? StructureTemplateLibrary.LoadOrCreate(type) : StructureTemplateLibrary.Choose(type, instanceSeed);
                    if (template != null)
                    {
                        if(template.Width!=bounds.Width||template.Height!=bounds.Height)
                            throw new InvalidDataException("Legacy structure dimensions differ from template: " + type + ". Restore its original template before migrating.");
                        snap = template.Snapshot();
                    }
                }
                if (!bounds.IsValid || (!StructureRegistry.IsRegistered(type) && snap == null)) throw new InvalidDataException("Unknown structure " + type);
                loaded.Add(new StructureInstance(type, bounds, instanceSeed, index, snap, instanceId));
            }
            return loaded;
        }

        public static void Save(int seed, WorldSettings settings, StructureManifest manifest, string worldId = null)
        {
            WorldSavePaths.WriteAtomic(PathFor(seed, worldId), writer => Write(writer, seed, settings, manifest, worldId));
        }

        public static void Write(BinaryWriter writer, int seed, WorldSettings settings, StructureManifest manifest, string worldId = null)
        {
                writer.Write(Magic); writer.Write(Version); writer.Write(seed);
                writer.Write(settings.WorldWidthInBlocks); writer.Write(settings.WorldHeightInBlocks);
                writer.Write(manifest.GenerationVersion);
                writer.Write(worldId ?? "legacy." + seed);
                var snapshots = new SortedDictionary<string, StructureTemplateSnapshot>(StringComparer.Ordinal);
                foreach (var s in manifest.AllStructures) if (s.Template != null) snapshots[s.Template.ContentHash] = s.Template;
                writer.Write(snapshots.Count);
                foreach (var pair in snapshots) { writer.Write(pair.Key); writer.Write(JsonUtility.ToJson(pair.Value)); }
                writer.Write(manifest.TotalCount);
                foreach (var s in manifest.AllStructures)
                {
                    writer.Write((ushort)s.Type); writer.Write(s.Bounds.MinX); writer.Write(s.Bounds.MinY);
                    writer.Write(s.Bounds.MaxX); writer.Write(s.Bounds.MaxY); writer.Write(s.Seed); writer.Write(s.InstanceIndex);
                    writer.Write(s.InstanceId); writer.Write(s.Template != null ? s.Template.ContentHash : "");
                }

        }
    }
}
