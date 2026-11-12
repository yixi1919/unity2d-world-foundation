using System;
using System.IO;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    public static class WorldEditStore
    {
        const int Magic = 0x524D4544;
        const int Version = 1;

        static string PathFor(int seed, string worldId = null) => worldId == null
            ? Path.Combine(Application.persistentDataPath, "world_" + seed + "_edits.dat")
            : WorldSavePaths.PathFor(worldId, "edits.dat");

        public static void Load(WorldData world, int seed, string worldId = null, bool migrateLegacy = false)
        {
            string path = PathFor(seed, worldId);
            if (migrateLegacy && !File.Exists(path) && worldId != null) path = PathFor(seed);
            if (!File.Exists(path)) return;
            try
            {
                using var reader = new BinaryReader(File.OpenRead(path));
                if (reader.ReadInt32() != Magic || reader.ReadInt32() != Version || reader.ReadInt32() != seed)
                    throw new InvalidDataException("World edit header mismatch");
                int count = reader.ReadInt32();
                if (count < 0 || count > 10000000) throw new InvalidDataException("Invalid edit count");
                var edits = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<BlockCoordinate,BlockData>>(count);
                for (int i = 0; i < count; i++)
                {
                    var pos = new BlockCoordinate(reader.ReadInt32(), reader.ReadInt32());
                    var block = new BlockData
                    {
                        typeId = reader.ReadUInt16(), wallId = reader.ReadByte(),
                        liquidId = reader.ReadByte(), liquidLevel = reader.ReadByte(),
                        flags = reader.ReadByte(), variant = reader.ReadByte()
                    };
                    edits.Add(new System.Collections.Generic.KeyValuePair<BlockCoordinate,BlockData>(pos,block));
                }
                foreach(var edit in edits)world.LoadPlayerEdit(edit.Key,edit.Value);
            }
            catch (Exception ex) { throw new InvalidDataException("[WorldEditStore] Load failed; existing save is preserved.",ex); }
        }

        public static void Save(WorldData world, int seed, string worldId = null)
        {
            string path = PathFor(seed, worldId);
            string temp = path + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (var writer = new BinaryWriter(File.Create(temp)))
                {
                    writer.Write(Magic); writer.Write(Version); writer.Write(seed);
                    writer.Write(world.PlayerEdits.Count);
                    foreach (var edit in world.PlayerEdits)
                    {
                        writer.Write(edit.Key.x); writer.Write(edit.Key.y);
                        var b = edit.Value;
                        writer.Write(b.typeId); writer.Write(b.wallId);
                        writer.Write(b.liquidId); writer.Write(b.liquidLevel);
                        writer.Write(b.flags); writer.Write(b.variant);
                    }
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            catch (Exception ex) { throw new IOException("[WorldEditStore] Save failed; existing save was not overwritten.",ex); }
        }
    }
}
