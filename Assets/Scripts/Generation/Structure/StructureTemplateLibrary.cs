using RandomMap.Core;
using RandomMap.Generation.Structure.Generators;
using System;
using UnityEngine;

namespace RandomMap.Generation.Structure
{
    public static class StructureTemplateLibrary
    {
        static StructureTemplate[] registered = Array.Empty<StructureTemplate>();
        public static void RegisterSamples()
        {
            var set = Resources.Load<StructureTemplateSet>("WorldContent/TemplateSet");
            registered = set != null && set.Templates != null ? (StructureTemplate[])set.Templates.Clone() : Array.Empty<StructureTemplate>();
            Array.Sort(registered, (a,b) => string.CompareOrdinal(a.TemplateId, b.TemplateId));
            Register(StructureType.Castle, true);
            Register(StructureType.Dungeon, false);
            foreach (var t in registered)
                if (t.Type != StructureType.Castle && t.Type != StructureType.Dungeon)
                    Register(t.Type, true);
        }

        public static void RegisterConfigured(StructureTemplateSet set)
        {
            registered=set!=null&&set.Templates!=null?(StructureTemplate[])set.Templates.Clone():Array.Empty<StructureTemplate>();
            registered=Array.FindAll(registered,t=>t!=null);
            Array.Sort(registered,(a,b)=>string.CompareOrdinal(a.TemplateId,b.TemplateId));
            var types=new System.Collections.Generic.HashSet<StructureType>();
            foreach(var t in registered)if(types.Add(t.Type))Register(t.Type,t.Type!=StructureType.Dungeon);
        }

        public static StructureTemplate Choose(StructureType type, int seed)
        {
            var candidates = Array.FindAll(registered, t => t != null && t.Type == type);
            if (candidates.Length == 0) return type == StructureType.Castle || type == StructureType.Dungeon ? LoadOrCreate(type) : null;
            return candidates[ContentIdentity.Seed(seed, type.ToString(), "template") % (uint)candidates.Length];
        }

        static void Register(StructureType type, bool surface)
        {
            var template = Choose(type, 0);
            var placement = template.Placement != null ? template.Placement.Build(template) : StructurePlacementConfig.FixedTemplate(type, template.Width, template.Height, surface);
            placement.AnchorX = template.AnchorX;
            placement.AnchorY = template.AnchorY;
            StructureRegistry.Register(placement, new TemplateStructureGenerator(template));
        }

        public static StructureTemplate LoadOrCreate(StructureType type)
        {
            var asset = Resources.Load<StructureTemplate>("Structures/" + type);
            if (asset != null)
            {
                if (asset.Type != type)
                    throw new InvalidOperationException($"结构模板 {asset.name} 的类型为 {asset.Type}，期望 {type}。");
                if (!asset.TryValidate(out var error))
                    throw new InvalidOperationException($"结构模板 {asset.name} 无效：{error}");
                return asset;
            }
            return CreateSample(type);
        }

        public static StructureTemplate CreateSample(StructureType type)
        {
            var t = ScriptableObject.CreateInstance<StructureTemplate>();
            t.Type = type;
            t.Resize(type == StructureType.Castle ? 48 : 64, type == StructureType.Castle ? 24 : 40);
            t.AnchorX = t.Width / 2;
            for (int y = 0; y < t.Height; y++)
            for (int x = 0; x < t.Width; x++)
            {
                var cell = new StructureCell { Mode = StructureCellMode.Clear };
                bool edge = x == 0 || x == t.Width - 1 || y == 0 || y == t.Height - 1;
                bool floor = type == StructureType.Dungeon && y > 0 && y % 10 == 0;
                bool divider = type == StructureType.Dungeon && x > 0 && x % 16 == 0 && y % 10 > 2;
                bool tower = type == StructureType.Castle && (x < 8 || x >= t.Width - 8) && y > 3;
                bool gate = type == StructureType.Castle && y < 6 && x >= t.Width / 2 - 2 && x <= t.Width / 2 + 2;
                if ((edge || floor || divider || tower) && !gate)
                {
                    cell.Mode = StructureCellMode.Replace;
                    cell.Block = BlockData.CreateWithWall(BlockType.StoneBrick, WallType.StoneWall);
                }
                else if (x > 0 && x < t.Width - 1 && y > 0 && y < t.Height - 1 && !gate)
                {
                    cell.Mode = StructureCellMode.Replace;
                    cell.Block = BlockData.CreateWithWall(BlockType.Air, WallType.StoneWall);
                }
                t.Cells[y * t.Width + x] = cell;
            }
            t.Upgrade();
            t.TemplateId = "builtin." + type.ToString().ToLowerInvariant();
            return t;
        }
    }
}
