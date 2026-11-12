using System;
using UnityEngine;

namespace RandomMap.Core
{
    public enum StructureCellMode : byte { Keep, Replace, Clear }

    [Serializable]
    public struct StructureCell
    {
        public StructureCellMode Mode;
        public BlockData Block;
    }

    [CreateAssetMenu(menuName = "RandomMap/Structure Template")]
    public class StructureTemplate : ScriptableObject
    {
        public StructureType Type;
        [Min(1)] public int Width = 16;
        [Min(1)] public int Height = 12;
        public int AnchorX = 8;
        public int AnchorY = 0;
        public int FormatVersion = 1;
        public StructureCell[] Cells = Array.Empty<StructureCell>();
        public string TemplateId;
        public StructureCellMode[] WallModes = Array.Empty<StructureCellMode>();
        public StructureObjectPlacement[] Objects = Array.Empty<StructureObjectPlacement>();
        public StructurePlacementProfile Placement;

        public void Upgrade()
        {
            if (string.IsNullOrEmpty(TemplateId)) TemplateId = ContentIdentity.NewId();
            if (FormatVersion == 1)
            {
                WallModes = new StructureCellMode[Width * Height];
                for (int i = 0; i < WallModes.Length && i < Cells.Length; i++) WallModes[i] = Cells[i].Mode;
                FormatVersion = 2;
            }
            if (Objects == null) Objects = Array.Empty<StructureObjectPlacement>();
            foreach (var o in Objects) if (string.IsNullOrEmpty(o.LocalId)) o.LocalId = ContentIdentity.NewId();
        }

        public StructureTemplateSnapshot Snapshot()
        {
            if (!TryValidate(out var error)) throw new InvalidOperationException(error);
            var data = new StructureTemplateSnapshot { TemplateId = TemplateId, Type = Type,
                Width = Width, Height = Height, AnchorX = AnchorX, AnchorY = AnchorY,
                Cells = Cells, WallModes = WallModes, Objects = Objects };
            data.VisualMax = new Vector2(Width, Height);
            if (Placement != null)
            {
                data.FoundationDepth = Mathf.Max(0, Placement.FoundationDepth);
                data.FoundationBlock = Placement.FoundationBlock;
                data.ClearPadding = Mathf.Max(0, Placement.ClearPadding);
                data.VisualMin = new Vector2(-data.ClearPadding, -Mathf.Max(data.ClearPadding, data.FoundationDepth));
                data.VisualMax += Vector2.one * data.ClearPadding;
            }
            var catalog = WorldContentCatalog.Load();
            var definitions = new System.Collections.Generic.Dictionary<string, StructureObjectDefinition>();
            foreach (var o in Objects)
            {
                var ids = new System.Collections.Generic.List<string> { o.DefinitionId };
                if (o.Choices != null) foreach (var c in o.Choices) ids.Add(c.DefinitionId);
                foreach (string id in ids)
                {
                    if (string.IsNullOrEmpty(id)) continue;
                    var d = catalog != null ? catalog.Object(id) : null;
                    if (d == null) throw new InvalidOperationException("物件定义不存在: " + id);
                    var copy = JsonUtility.FromJson<StructureObjectDefinition>(JsonUtility.ToJson(d));
                    copy.Sprite = null; copy.AlternateSprite = null; copy.Prefab = null;
                    definitions[id] = copy;
                    var r = StructureSpace.ObjectBounds(o.Position, d.Size, d.Pivot,o.FlipX,o.FlipY,o.Rotation);
                    data.VisualMin = Vector2.Min(data.VisualMin, r.min - o.OffsetRange);
                    data.VisualMax = Vector2.Max(data.VisualMax, r.max + o.OffsetRange);
                }
            }
            var sorted = new System.Collections.Generic.List<StructureObjectDefinition>(definitions.Values);
            sorted.Sort((a,b) => string.CompareOrdinal(a.Id,b.Id));
            data.Definitions = sorted.ToArray();
            return JsonUtility.FromJson<StructureTemplateSnapshot>(JsonUtility.ToJson(data));
        }

        public void Resize(int width, int height)
        {
            width = Math.Min(256, Math.Max(1, width));
            height = Math.Min(256, Math.Max(1, height));
            var next = new StructureCell[width * height];
            var nextWalls = new StructureCellMode[width * height];
            for (int y = 0; y < Math.Min(Height, height); y++)
                for (int x = 0; x < Math.Min(Width, width); x++)
                    if (Cells != null && y * Width + x < Cells.Length)
                    {
                        next[y * width + x] = Cells[y * Width + x];
                        if (WallModes != null && y * Width + x < WallModes.Length)
                            nextWalls[y * width + x] = WallModes[y * Width + x];
                    }
            Width = width;
            Height = height;
            Cells = next;
            WallModes = nextWalls;
            AnchorX = Math.Min(AnchorX, Width - 1);
            AnchorY = Math.Min(AnchorY, Height - 1);
        }

        public StructureCell GetCell(int x, int y)
        {
            if ((uint)x >= (uint)Width || (uint)y >= (uint)Height)
                return default;
            int index = y * Width + x;
            return Cells != null && index >= 0 && index < Cells.Length ? Cells[index] : default;
        }

        public bool TryValidate(out string error)
        {
            if (FormatVersion != 1 && FormatVersion != 2)
                error = $"不支持的模板版本 {FormatVersion}。";
            else if (Type == StructureType.None)
                error = "未指定结构类型。";
            else if (Width < 1 || Height < 1 || Width > 256 || Height > 256)
                error = "尺寸必须在 1 到 256 格之间。";
            else if (Cells == null || Cells.Length != Width * Height)
                error = $"格子数组长度不匹配：应为 {Width * Height}，实际为 {Cells?.Length ?? 0}。";
            else if ((uint)AnchorX >= (uint)Width || (uint)AnchorY >= (uint)Height)
                error = "锚点必须位于模板内部。";
            else if (FormatVersion == 2 && (string.IsNullOrEmpty(TemplateId) || WallModes == null || WallModes.Length != Cells.Length))
                error = "模板 ID 或墙层数据无效。";
            else
            {
                error = null;
                return true;
            }
            return false;
        }
    }
}
