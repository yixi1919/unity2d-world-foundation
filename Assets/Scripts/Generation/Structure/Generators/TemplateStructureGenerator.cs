using RandomMap.Core;

namespace RandomMap.Generation.Structure.Generators
{
    public sealed class TemplateStructureGenerator : IStructureGenerator
    {
        readonly StructureTemplate template;
        public StructureType Type => template.Type;

        public TemplateStructureGenerator(StructureTemplate template)
        {
            this.template = template;
        }

        public void Generate(ref ChunkGenerationContext ctx, StructureInstance instance)
        {
            var bounds = instance.Bounds;
            var snapshot = instance.Template;
            var chunk = ctx.ChunkData.Bounds;
            int padding = snapshot != null ? snapshot.ClearPadding : 0;
            int depth = snapshot != null ? snapshot.FoundationDepth : 0;
            var generationBounds = new StructureBoundingBox(bounds.MinX-padding, bounds.MinY-System.Math.Max(padding,depth), bounds.MaxX+padding, bounds.MaxY+padding);
            if (!generationBounds.GetChunkIntersection(chunk, out int x0, out int y0, out int x1, out int y1)) return;
            for (int y = y0; y < y1; y++)
            for (int x = x0; x < x1; x++)
            {
                int tx = chunk.BlockMinX + x - bounds.MinX;
                int ty = chunk.BlockMinY + y - bounds.MinY;
                ref var block = ref ctx.GetBlock(x, y);
                if (tx < 0 || tx >= bounds.Width || ty < 0 || ty >= bounds.Height)
                {
                    if (tx >= 0 && tx < bounds.Width && ty < 0 && ty >= -depth)
                    {
                        if (block.typeId == 0) { byte wall = block.wallId; block = BlockData.Create(snapshot.FoundationBlock); block.wallId = wall; }
                    }
                    else if (tx >= -padding && tx < bounds.Width+padding && ty >= -padding && ty < bounds.Height+padding)
                        block = BlockData.Air;
                    continue;
                }
                var cell = snapshot != null ? snapshot.GetCell(tx, ty) : template.GetCell(tx, ty);
                int width = snapshot != null ? snapshot.Width : template.Width;
                var walls = snapshot != null ? snapshot.WallModes : template.WallModes;
                var wallMode = walls != null && ty * width + tx < walls.Length ? walls[ty * width + tx] : cell.Mode;
                if (cell.Mode != StructureCellMode.Keep)
                {
                    byte oldWall = block.wallId;
                    block = cell.Mode == StructureCellMode.Clear ? BlockData.Air : cell.Block;
                    block.wallId = oldWall;
                }
                if (wallMode != StructureCellMode.Keep)
                    block.wallId = wallMode == StructureCellMode.Clear ? (byte)0 : cell.Block.wallId;
            }
        }
    }
}
