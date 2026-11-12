using UnityEngine;

namespace RandomMap.Core
{
    [CreateAssetMenu(menuName = "RandomMap/Structure Placement Profile")]
    public class StructurePlacementProfile : ScriptableObject
    {
        [Min(1)] public float GridSpacing = 700;
        [Range(0,1)] public float Threshold;
        public bool Surface = true;
        public int SurfaceOffset;
        [Min(0)] public int FoundationDepth;
        public BlockType FoundationBlock = BlockType.StoneBrick;
        [Min(0)] public int ClearPadding;
        public int UndergroundY = -180;
        [Min(0)] public int Clearance = 20;
        [Min(0)] public int MinDistanceFromOrigin = 300;
        [Min(1)] public int MaxInstances = 1;
        public int Priority = 100;
        public BiomeType[] AllowedBiomes;
        public StructurePlacementConfig Build(StructureTemplate t)
        {
            var c = StructurePlacementConfig.FixedTemplate(t.Type, t.Width, t.Height, Surface);
            c.GridSpacing = Mathf.Max(1, GridSpacing); c.Threshold = Threshold;
            c.SurfaceOffsetY = SurfaceOffset; c.UndergroundY = UndergroundY;
            c.Clearance = Clearance; c.MinDistanceFromOrigin = MinDistanceFromOrigin;
            c.MaxInstances = MaxInstances; c.Priority = Priority; c.AllowedBiomes = AllowedBiomes;
            c.AnchorX = t.AnchorX; c.AnchorY = t.AnchorY;
            return c;
        }
    }
}
