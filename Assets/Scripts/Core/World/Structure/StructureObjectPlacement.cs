using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace RandomMap.Core
{
    public static class ContentIdentity
    {
        public static string NewId() => Guid.NewGuid().ToString("N");
        public static string Hash(string text)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
        public static uint Seed(int seed, string id, string purpose)
        {
            uint h = 2166136261;
            foreach (char c in seed.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + id + ":" + purpose)
                h = unchecked((h ^ c) * 16777619);
            return h;
        }
        public static float Unit(int seed, string id, string purpose) => (Seed(seed, id, purpose) >> 8) / 16777216f;
    }

    [Serializable]
    public class WeightedObjectChoice
    {
        public string DefinitionId;
        [Min(0)] public float Weight = 1;
    }

    [Serializable]
    public class StructureObjectPlacement
    {
        public string LocalId;
        public string DefinitionId;
        public Vector2 Position;
        public bool FlipX;
        public bool FlipY;
        [Range(-180,180)] public float Rotation;
        public Vector2 OffsetRange;
        [Range(0, 1)] public float Probability = 1;
        public string GroupId;
        public WeightedObjectChoice[] Choices = Array.Empty<WeightedObjectChoice>();
        public string Resolve(int seed)
        {
            string salt = string.IsNullOrEmpty(GroupId) ? LocalId : GroupId;
            if (ContentIdentity.Unit(seed, salt, "presence") >= Probability) return null;
            if (Choices == null || Choices.Length == 0) return DefinitionId;
            // 稳定排序，数组重排不改变候选结果。
            var choices = new List<WeightedObjectChoice>(Choices);
            choices.Sort((a, b) => string.CompareOrdinal(a.DefinitionId, b.DefinitionId));
            float total = 0; foreach (var c in choices) total += Mathf.Max(0, c.Weight);
            if (total <= 0) return null;
            float pick = ContentIdentity.Unit(seed, salt, "choice") * total;
            foreach (var c in choices) { pick -= Mathf.Max(0, c.Weight); if (pick < 0) return c.DefinitionId; }
            return choices[choices.Count - 1].DefinitionId;
        }
        public Vector2 ResolvedPosition(int seed) => Position + new Vector2(
            (ContentIdentity.Unit(seed, LocalId, "offset-x") * 2 - 1) * OffsetRange.x,
            (ContentIdentity.Unit(seed, LocalId, "offset-y") * 2 - 1) * OffsetRange.y);
    }

    [Serializable]
    public class StructureTemplateSnapshot
    {
        public string TemplateId;
        public int FormatVersion = 2;
        public int Width, Height, AnchorX, AnchorY;
        public int FoundationDepth, ClearPadding;
        public BlockType FoundationBlock;
        public StructureType Type;
        public StructureCell[] Cells;
        public StructureCellMode[] WallModes;
        public StructureObjectPlacement[] Objects;
        public StructureObjectDefinition[] Definitions = Array.Empty<StructureObjectDefinition>();
        public Vector2 VisualMin;
        public Vector2 VisualMax;
        public StructureCell GetCell(int x, int y)
            => (uint)x < (uint)Width && (uint)y < (uint)Height ? Cells[y * Width + x] : default;
        public string ContentHash => ContentIdentity.Hash(JsonUtility.ToJson(this));
    }
}
