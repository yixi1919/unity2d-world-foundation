using System;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Passes;

namespace RandomMap.Generation
{
    /// <summary>Serializable inputs frozen with each new world. Code changes still require a generation version bump.</summary>
    [Serializable]
    public class WorldRecipe
    {
        public TerrainPassConfig Terrain = WorldGenerationProfile.Terrain;
        public CavePassConfig Caves = CavePassConfig.Default;
        public WormDiggerPassConfig Worms = WormDiggerPassConfig.Default;
        public CellularAutomataPassConfig Smoothing = CellularAutomataPassConfig.Default;
        public OrePassConfig Ores = OrePassConfig.Default;
        public WorldLayoutSettings Layout = WorldLayoutSettings.Default;
        public bool EnableCaves = true, EnableWorms = true, EnableSmoothing = true;
        public bool EnableOres = true, EnableGrass = true;

        public void Validate()
        {
            if(Terrain.NoiseFrequency<=0 || Terrain.Octaves<1 || Terrain.Octaves>12 || Terrain.Lacunarity<=0 || Terrain.Persistence<0 || Terrain.Persistence>1)
                throw new ArgumentException("Invalid terrain noise parameters.");
            if(Smoothing.Iterations<0 || Smoothing.Iterations>8 || Smoothing.BirthThreshold<0 || Smoothing.BirthThreshold>8 || Smoothing.DeathThreshold<0 || Smoothing.DeathThreshold>8)
                throw new ArgumentException("Invalid smoothing parameters (iterations 0..8, thresholds 0..8).");
            if(EnableCaves&&(Caves.NoiseFrequency<=0||Caves.Octaves<1||Caves.Octaves>12))throw new ArgumentException("Invalid cave parameters.");
            if(EnableWorms&&(Worms.SpawnCellSize<1||Worms.WormCount<1||Worms.WormCount>64||Worms.MinLength<1||Worms.MaxLength<Worms.MinLength||Worms.MaxLength>2000||Worms.MinRadius<1||Worms.MaxRadius<Worms.MinRadius||Worms.MaxRadius>32))throw new ArgumentException("Invalid worm parameters.");
            if(EnableOres&&(Ores.Layers==null||Ores.Layers.Length==0))throw new ArgumentException("At least one ore layer is required when ores are enabled.");
            if(Layout.PrimaryConfigs==null||Layout.SecondaryConfigs==null||Layout.OceanWidth<0||Layout.SpawnForestMinWidth<1)throw new ArgumentException("Invalid layout parameters.");
        }
    }
}
