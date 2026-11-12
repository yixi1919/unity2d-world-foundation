using System;

namespace RandomMap.Core
{
    /// <summary>
    /// Primary/Secondary biome pair for a single world column.
    ///
    /// Primary = the macro skeleton biome (Forest, Snow, Desert, Jungle, Corruption, Ocean).
    /// Secondary = an optional sub-biome pocket (Plains, Savannah, Taiga, Swamp, Mushroom, Tundra).
    ///             BiomeType.None when no secondary is present.
    ///
    /// BiomePass resolves: use Secondary if present, otherwise use Primary.
    /// This gives Terraria-style big regions with local micro-biome variety.
    /// </summary>
    [Serializable]
    public readonly struct BiomeCell
    {
        public readonly BiomeType Primary;
        public readonly BiomeType Secondary;

        public BiomeCell(BiomeType primary, BiomeType secondary = BiomeType.None)
        {
            Primary   = primary;
            Secondary = secondary;
        }

        /// <summary>Effective biome: secondary if present, otherwise primary.</summary>
        public BiomeType Effective => Secondary != BiomeType.None ? Secondary : Primary;

        public override string ToString()
            => Secondary != BiomeType.None
                ? $"{Primary}/{Secondary}"
                : Primary.ToString();
    }
}
