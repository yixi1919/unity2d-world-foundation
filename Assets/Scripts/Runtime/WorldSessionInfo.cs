using System;
using System.IO;
using RandomMap.Core;
using RandomMap.Generation;
using UnityEngine;

namespace RandomMap.Runtime
{
    [Serializable]
    public class WorldSessionInfo
    {
        public int FormatVersion=1, GenerationVersion=WorldGenerationProfile.CurrentVersion;
        public int Seed, ChunkWidth, ChunkHeight, WidthChunks, HeightChunks;
        public float TileSize;
        public bool Centered;
        public string WorldId;
        public WorldRecipe Recipe;

        public static WorldRecipe Resolve(string id,int seed,WorldSettings settings,WorldRecipe requested)
        {
            string path=WorldSavePaths.PathFor(id,"session.dat");
            if(!File.Exists(path))return File.Exists(WorldSavePaths.PathFor(id,"structures.dat"))?new WorldRecipe():JsonUtility.FromJson<WorldRecipe>(JsonUtility.ToJson(requested??new WorldRecipe()));
            using var reader=new BinaryReader(File.OpenRead(path));
            var info=JsonUtility.FromJson<WorldSessionInfo>(reader.ReadString());
            if(info==null || info.FormatVersion!=1 || info.GenerationVersion<1 || info.GenerationVersion>WorldGenerationProfile.CurrentVersion || info.Recipe==null)
                throw new InvalidDataException("Unsupported world session metadata.");
            if(info.WorldId!=id || info.Seed!=seed || info.ChunkWidth!=settings.ChunkSizeX || info.ChunkHeight!=settings.ChunkSizeY || info.WidthChunks!=settings.WorldWidthInChunks || info.HeightChunks!=settings.WorldHeightInChunks || info.TileSize!=settings.TileSize || info.Centered!=settings.CenterWorld)
                throw new InvalidDataException("World identity or dimensions changed. Use a new WorldId for a new world.");
            return info.Recipe;
        }
        public static void Save(string id,int seed,WorldSettings s,WorldRecipe recipe,int generationVersion)
        {
            var info=new WorldSessionInfo {WorldId=id,Seed=seed,ChunkWidth=s.ChunkSizeX,ChunkHeight=s.ChunkSizeY,WidthChunks=s.WorldWidthInChunks,HeightChunks=s.WorldHeightInChunks,TileSize=s.TileSize,Centered=s.CenterWorld,Recipe=recipe,GenerationVersion=generationVersion};
            WorldSavePaths.WriteAtomic(WorldSavePaths.PathFor(id,"session.dat"),w=>w.Write(JsonUtility.ToJson(info)));
        }
    }
}
