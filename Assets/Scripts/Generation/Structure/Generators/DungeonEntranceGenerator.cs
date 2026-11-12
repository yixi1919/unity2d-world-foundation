using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Noise;

namespace RandomMap.Generation.Structure.Generators
{
    /// <summary>
    /// 地牢入口生成器。
    ///
    /// 生成一个通往地下的石砖入口:
    ///   - StoneBrick 门框（地表）
    ///   - StoneBrick 阶梯向下延伸
    ///   - IronWall 背景墙（内部）
    ///   - Torch 照明
    ///
    /// 为什么只生成入口而非整个地牢:
    ///   地牢本体在地下延伸数百格。入口位于地表，玩家由此进入。
    ///   地下部分由 DungeonPass（未来）生成，或由 CavePass 自然洞穴连接。
    ///   入口只是一个"标记"——告诉玩家这里可以通往地下。
    /// </summary>
    public readonly struct DungeonEntranceGenerator : IStructureGenerator
    {
        public StructureType Type => StructureType.DungeonEntrance;

        public void Generate(ref ChunkGenerationContext ctx, StructureInstance instance)
        {
            var bounds = instance.Bounds;
            var chunk  = ctx.ChunkData.Bounds;

            if (!bounds.GetChunkIntersection(chunk,
                    out int lx0, out int ly0, out int lx1, out int ly1))
                return;

            var rand = new DeterministicRandom(instance.Seed);

            int relMinX = bounds.MinX;
            int relMinY = bounds.MinY;
            int width   = bounds.Width;
            int height  = bounds.Height;
            int centerX = width / 2;

            // 入口宽度（3-5 格）
            int entranceW = 3 + rand.NextInt(0, 3);
            int entranceL = centerX - entranceW / 2;
            int entranceR = entranceL + entranceW;

            for (int lx = lx0; lx < lx1; lx++)
            {
                int worldX = chunk.BlockMinX + lx;
                int relX   = worldX - relMinX;

                for (int ly = ly0; ly < ly1; ly++)
                {
                    int worldY = chunk.BlockMinY + ly;
                    int relY   = worldY - relMinY;

                    ref var block = ref ctx.GetBlock(lx, ly);

                    bool isEntrance = relX >= entranceL && relX < entranceR;
                    bool isWall     = relX == 0 || relX == width - 1;
                    bool isFrame    = relX == entranceL - 1 || relX == entranceR;
                    bool isPillar   = (relX == entranceL - 1 || relX == entranceR)
                                   && relY < height;

                    // ── 门框 (StoneBrick 边框) ──
                    if (isFrame && relY >= 0 && relY < 4)
                    {
                        block.typeId = (ushort)BlockType.StoneBrick;
                        continue;
                    }

                    // ── 顶部横梁 ──
                    if (relY == height - 1 && relX >= entranceL - 1 && relX <= entranceR)
                    {
                        block.typeId = (ushort)BlockType.StoneBrick;
                        continue;
                    }

                    // ── 外墙 (StoneBrick) ──
                    if (isWall && relY >= 0)
                    {
                        block.typeId = (ushort)BlockType.StoneBrick;
                        continue;
                    }

                    // ── 阶梯 (StoneBrick, 向下延伸) ──
                    if (isEntrance && relY >= 0 && relY < height)
                    {
                        // 每 2 格降一级台阶
                        int stepLevel = relY / 2;
                        int stepX = entranceL + stepLevel;
                        if (stepX < entranceR && relX >= stepX)
                        {
                            block.typeId = (ushort)BlockType.StoneBrick;
                        }
                        // 其余为通道（保持 Air）
                        continue;
                    }

                    // ── Torch 照明 ──
                    if ((relX == entranceL - 1 || relX == entranceR)
                        && relY == 2 && relY < height)
                    {
                        block.wallId = (byte)WallType.IronWall;
                        // 柱子上放置火把
                        if (relY == 2)
                            block.typeId = (ushort)BlockType.Torch;
                        continue;
                    }

                    // ── 内部背景墙 ──
                    if (isEntrance && relY >= 0 && relY < height)
                    {
                        block.wallId = (byte)WallType.StoneWall;
                    }

                    // ── 地面 (入口下方 StoneBrick 地板) ──
                    if (relY == 0 && isEntrance)
                    {
                        block.typeId = (ushort)BlockType.StoneBrick;
                    }
                }
            }
        }
    }
}
