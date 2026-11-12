using System.Collections.Generic;
using RandomMap.Core;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Noise;
using RandomMap.Generation.Passes;

namespace RandomMap.Generation
{
    /// <summary>Shared runtime/preview recipe. Version 1 preserves saved worlds.</summary>
    public static class WorldGenerationProfile
    {
        public const int CurrentVersion = 2;
        public static TerrainPassConfig Terrain => new TerrainPassConfig
        { NoiseFrequency = 0.02f, Octaves = 3, Lacunarity = 2f, Persistence = 0.5f };

        public static INoise2D TerrainNoise(int seed, WorldRecipe recipe = null)
        {
            var c = recipe != null ? recipe.Terrain : Terrain;
            return new FBMModifier(new PerlinNoise2D(seed, c.NoiseFrequency), c.Octaves, c.Lacunarity, c.Persistence);
        }

        public static void Register(GenerationPipeline pipeline, WorldData world, WorldSeed seed, WorldLayout layout, WorldRecipe recipe = null)
        {
            var r = recipe ?? new WorldRecipe();
            r.Validate();
            var prefix = new List<IGenerationPass> {
                BiomePassConfig.Default.Build(seed.IntSeed + 1500, layout,
                    terrainNoise: TerrainNoise(seed.IntSeed,r), surfaceBaseY: 0f, surfaceHeightScale: 40f),
                r.Terrain.Build(seed.IntSeed)
            };
            if(r.EnableCaves)prefix.Add(r.Caves.Build(seed.IntSeed+1000));
            if(r.EnableWorms)prefix.Add(r.Worms.Build(seed.IntSeed+3000));
            foreach (var p in prefix) pipeline.RegisterPass(p);
            // Bounded cache contains immutable pre-CA data, never player edits or final neighbors.
            var cache = new Dictionary<ChunkCoordinate, ChunkData>();
            var fifo = new Queue<ChunkCoordinate>();
            ChunkData BeforeCA(ChunkCoordinate position)
            {
                if (cache.TryGetValue(position, out var found)) return found;
                var chunk = new ChunkData(position);
                for (int i = 0; i < prefix.Count; i++)
                {
                    var ctx = new ChunkGenerationContext(seed, position, world.Settings, chunk, i, prefix[i].PassId, prefix.Count);
                    var result = prefix[i].Execute(ref ctx);
                    if (result.IsFailed) throw new System.InvalidOperationException(result.ErrorMessage);
                }
                if (cache.Count >= 128) cache.Remove(fifo.Dequeue());
                cache.Add(position, chunk); fifo.Enqueue(position);
                return chunk;
            }
            bool legacy = world.StructureManifest != null && world.StructureManifest.GenerationVersion == 1;
            if(r.EnableSmoothing)pipeline.RegisterPass(new CellularAutomataPass(world, r.Smoothing, legacy ? null : BeforeCA));
            if(r.EnableOres)pipeline.RegisterPass(r.Ores.Build(seed.IntSeed + 2000));
            pipeline.RegisterPass(SurfacePass.Instance);
            if(r.EnableGrass)pipeline.RegisterPass(GrassPass.Instance);
            pipeline.RegisterPass(new StructurePass(world.StructureManifest));
        }
    }
}
