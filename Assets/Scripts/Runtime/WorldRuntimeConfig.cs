using RandomMap.Core;
using RandomMap.Generation;
using UnityEngine;

namespace RandomMap.Runtime
{
    [CreateAssetMenu(fileName="WorldRuntimeConfig",menuName="RandomMap/World Runtime Config")]
    public class WorldRuntimeConfig : ScriptableObject
    {
        public WorldSettings Settings;
        public WorldRecipe Recipe = new WorldRecipe();
        public StructureTemplateSet Templates;
        [Tooltip("Only demos need the built-in cabin/ruin/dungeon generators.")]
        public bool IncludeBuiltinSamples;
        [Range(2,32)] public int LoadRadius=4;
        [Range(1,16)] public int ActiveRadius=2;
        [Range(1,8)] public int GenerationsPerFrame=2;
    }
}
