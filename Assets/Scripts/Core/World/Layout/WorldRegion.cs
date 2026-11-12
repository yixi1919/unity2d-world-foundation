using System;

namespace RandomMap.Core
{
    /// <summary>
    /// A horizontal band of a single biome type, defined by its X-coordinate range
    /// in world block coordinates.
    ///
    /// Design:
    ///   WorldLayout is a sorted list of WorldRegions that spans the entire world X axis.
    ///   Each region represents a "macro biome zone" — a large, contiguous area of one biome type.
    ///   Noise perturbation then adds organic wiggle to the boundaries at Chunk generation time.
    ///
    /// Immutable value type — cheap to copy, safe to store in collections.
    /// </summary>
    [Serializable]
    public readonly struct WorldRegion
    {
        /// <summary>Biome type for this region.</summary>
        public readonly BiomeType Biome;

        /// <summary>Inclusive left boundary (world block X coordinate).</summary>
        public readonly int MinX;

        /// <summary>Exclusive right boundary (world block X coordinate).</summary>
        public readonly int MaxX;

        public int Width  => MaxX - MinX;
        public int CenterX => MinX + Width / 2;

        public WorldRegion(BiomeType biome, int minX, int maxX)
        {
            if (maxX <= minX)
                throw new ArgumentException(
                    $"WorldRegion MaxX({maxX}) must be > MinX({minX})");
            Biome = biome;
            MinX  = minX;
            MaxX  = maxX;
        }

        /// <summary>Check if a world X coordinate falls within this region.</summary>
        public readonly bool Contains(int worldX)
            => worldX >= MinX && worldX < MaxX;

        public override readonly string ToString()
            => $"{Biome} [{MinX}, {MaxX}) w={Width}";
    }
}
