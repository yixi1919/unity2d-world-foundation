using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Structure.Generators
{
    /// <summary>
    /// 小木屋生成器。
    ///
    /// 生成一个简单的矩形木屋:
    ///   - Planks 地板
    ///   - Wood 墙壁（有门洞）
    ///   - Wood 天花板
    ///   - WoodWall 背景墙
    ///   - 可选窗户（种子决定）
    ///
    /// 为什么背景墙用 wallId 而非 typeId:
    ///   Terraria 中墙壁是独立图层。当前 BlockData 有 wallId 字段。
    ///   设置 wallId 使背景可见但不阻挡实体。
    /// </summary>
    public readonly struct SmallCabinGenerator : IStructureGenerator
    {
        public StructureType Type => StructureType.SmallCabin;

        public void Generate(ref ChunkGenerationContext ctx, StructureInstance instance)
        {
            var bounds = instance.Bounds;
            var chunk  = ctx.ChunkData.Bounds;

            if (!bounds.GetChunkIntersection(chunk,
                    out int lx0, out int ly0, out int lx1, out int ly1))
                return;

            var rand = new DeterministicRandom(instance.Seed);

            // ── 相对坐标（结构空间） ──
            int relMinX = bounds.MinX;
            int relMinY = bounds.MinY;
            int width   = bounds.Width;
            int height  = bounds.Height;

            // 门的位置（底部中心 ± 随机偏移）
            int doorRelX = width / 2 + rand.NextInt(-1, 2);
            // 窗户位置
            bool hasWindow = rand.NextFloat(0f, 1f) > 0.4f;
            int windowRelX = hasWindow
                ? (doorRelX > width / 2 ? 1 : width - 2)
                : -1;
            int windowRelY = height > 4 ? rand.NextInt(2, height - 1) : 2;

            for (int lx = lx0; lx < lx1; lx++)
            {
                int worldX = chunk.BlockMinX + lx;
                int relX   = worldX - relMinX;

                for (int ly = ly0; ly < ly1; ly++)
                {
                    int worldY = chunk.BlockMinY + ly;
                    int relY   = worldY - relMinY;

                    ref var block = ref ctx.GetBlock(lx, ly);

                    // ── 地板 ──
                    if (relY == 0)
                    {
                        block.typeId = (ushort)BlockType.Planks;
                        continue;
                    }

                    // ── 天花板 ──
                    if (relY == height - 1)
                    {
                        block.typeId = (ushort)BlockType.Wood;
                        continue;
                    }

                    // ── 墙壁 ──
                    if (relX == 0 || relX == width - 1)
                    {
                        // 门下留空
                        if (relX == doorRelX && relY <= 2)
                            continue; // 门洞 → Air
                        // 窗户留空
                        if (hasWindow && relX == windowRelX && relY == windowRelY)
                            continue;

                        block.typeId = (ushort)BlockType.Wood;
                        continue;
                    }

                    // ── 背景墙（内部所有非墙壁位置） ──
                    if (relX > 0 && relX < width - 1 && relY > 0 && relY < height - 1)
                    {
                        block.wallId = (byte)WallType.WoodWall;
                    }
                }
            }
        }
    }
}
