using System;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// 世界基础数学工具。
    ///
    /// 纯静态、无状态、线程安全。
    /// 所有坐标转换、边界检测、确定性 Hash 都在这里。
    ///
    /// 核心方法：
    ///   - FloorDiv / Mod     — 处理负数坐标的"整除"和"取余"
    ///   - Block ↔ Chunk       — 坐标转换
    ///   - World → Block       — 连续到离散
    ///   - IsInBounds          — 边界检测
    ///   - Hash                — 确定性随机种子
    ///   - RandomFromHash      — 从 Hash 产生确定性随机值
    /// </summary>
    public static class WorldMath
    {
        // ═══════════════════════════════════════
        //  整数数学（处理负数）
        // ═══════════════════════════════════════

        /// <summary>
        /// 向下取整除法。C# 的 / 向零取整，这里实现数学上的 floor 除法。
        /// 例如: FloorDiv(-1, 32) = -1，而非 C# 默认的 0。
        /// </summary>
        public static int FloorDiv(int a, int b)//向下取整
        {
            int q = a / b;
            if ((a ^ b) < 0 && a % b != 0)
                q--;
            return q;
        }

        /// <summary>
        /// 数学取模：结果始终在 [0, b) 范围内。
        /// C# 的 % 可能返回负数，这里修正。
        /// 例如: Mod(-1, 32) = 31。
        /// </summary>
        public static int Mod(int a, int b)//取正数的余数
        {
            int r = a % b;
            return r < 0 ? r + b : r;
        }

        /// <summary>切比雪夫距离绝对值。</summary>
        public static int ChebyshevMagnitude(int x, int y)//取绝对值大的
        {
            int ax = Math.Abs(x);
            int ay = Math.Abs(y);
            return ax > ay ? ax : ay;
        }

        // ═══════════════════════════════════════
        //  Chunk ↔ Block
        // ═══════════════════════════════════════

        /// <summary>BlockCoordinate → ChunkCoordinate。</summary>
        public static ChunkCoordinate BlockToChunk(BlockCoordinate block, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new ChunkCoordinate(
                FloorDiv(block.x, ws.ChunkSizeX),
                FloorDiv(block.y, ws.ChunkSizeY));
        }

        /// <summary>ChunkCoordinate → 该 Chunk 的原点 BlockCoordinate。</summary>
        public static BlockCoordinate ChunkToOriginBlock(ChunkCoordinate chunk, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new BlockCoordinate(
                chunk.x * ws.ChunkSizeX,
                chunk.y * ws.ChunkSizeY);
        }

        /// <summary>Chunk 内局部坐标 → BlockCoordinate。</summary>
        public static BlockCoordinate ComposeBlock(
            ChunkCoordinate chunk, int localX, int localY, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new BlockCoordinate(
                chunk.x * ws.ChunkSizeX + localX,
                chunk.y * ws.ChunkSizeY + localY);
        }

        /// <summary>BlockCoordinate → 局部 Tile 坐标。</summary>
        public static void BlockToLocal(
            BlockCoordinate block, out int localX, out int localY, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            localX = Mod(block.x, ws.ChunkSizeX);
            localY = Mod(block.y, ws.ChunkSizeY);
        }

        /// <summary>完整分解：BlockCoordinate → (Chunk, localX, localY)。</summary>
        public static void DecomposeBlock(
            BlockCoordinate block,
            out ChunkCoordinate chunk,
            out int localX,
            out int localY,
            WorldSettings settings = null)
        {
            chunk = BlockToChunk(block, settings);
            BlockToLocal(block, out localX, out localY, settings);
        }

        /// <summary>将局部 Tile 坐标 clamp 到 Chunk 有效范围内。</summary>
        public static void ClampLocal(ref int localX, ref int localY, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            localX = Mathf.Clamp(localX, 0, ws.ChunkSizeX - 1);
            localY = Mathf.Clamp(localY, 0, ws.ChunkSizeY - 1);
        }

        // ═══════════════════════════════════════
        //  World ↔ Block
        // ═══════════════════════════════════════

        /// <summary>世界空间坐标 → BlockCoordinate（Floor）。</summary>
        public static BlockCoordinate WorldToBlock(WorldCoordinate world, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new BlockCoordinate(
                Mathf.FloorToInt(world.x / ws.TileSize),
                Mathf.FloorToInt(world.y / ws.TileSize));
        }

        /// <summary>世界空间坐标 → BlockCoordinate（四舍五入）。</summary>
        public static BlockCoordinate WorldToBlockRound(WorldCoordinate world, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new BlockCoordinate(
                Mathf.RoundToInt(world.x / ws.TileSize),
                Mathf.RoundToInt(world.y / ws.TileSize));
        }

        /// <summary>世界空间坐标 → ChunkCoordinate。</summary>
        public static ChunkCoordinate WorldToChunk(WorldCoordinate world, WorldSettings settings = null)
        {
            return BlockToChunk(WorldToBlock(world, settings), settings);
        }

        /// <summary>世界空间坐标 → Block 坐标（直接使用 Vector2）。</summary>
        public static BlockCoordinate WorldToBlock(Vector2 worldPos, WorldSettings settings = null)
        {
            return WorldToBlock(new WorldCoordinate(worldPos), settings);
        }

        /// <summary>Vector3 版本（忽略 Z）。</summary>
        public static BlockCoordinate WorldToBlock(Vector3 worldPos, WorldSettings settings = null)
        {
            return WorldToBlock(new WorldCoordinate(worldPos.x, worldPos.y), settings);
        }

        // ═══════════════════════════════════════
        //  边界检测
        // ═══════════════════════════════════════

        /// <summary>Block 是否在世界范围内。</summary>
        public static bool IsBlockInBounds(BlockCoordinate block, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return (uint)block.x < (uint)ws.WorldWidthInBlocks
                && (uint)block.y < (uint)ws.WorldHeightInBlocks;
        }

        /// <summary>Chunk 是否在世界范围内。</summary>
        public static bool IsChunkInBounds(ChunkCoordinate chunk, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return (uint)chunk.x < (uint)ws.WorldWidthInChunks
                && (uint)chunk.y < (uint)ws.WorldHeightInChunks;
        }

        /// <summary>Clamp Block 到世界边界内。</summary>
        public static BlockCoordinate ClampBlockToBounds(BlockCoordinate block, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new BlockCoordinate(
                Mathf.Clamp(block.x, 0, ws.WorldWidthInBlocks  - 1),
                Mathf.Clamp(block.y, 0, ws.WorldHeightInBlocks - 1));
        }

        /// <summary>Clamp Chunk 到世界边界内。</summary>
        public static ChunkCoordinate ClampChunkToBounds(ChunkCoordinate chunk, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return new ChunkCoordinate(
                Mathf.Clamp(chunk.x, 0, ws.WorldWidthInChunks  - 1),
                Mathf.Clamp(chunk.y, 0, ws.WorldHeightInChunks - 1));
        }

        // ═══════════════════════════════════════
        //  Chunk 范围内 Block 遍历
        // ═══════════════════════════════════════

        /// <summary>获取 Chunk 在 X 轴上的 Block 范围 [inclusive, exclusive)。</summary>
        public static void GetChunkBlockRangeX(ChunkCoordinate chunk,
            out int blockStartX, out int blockEndX, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            blockStartX = chunk.x * ws.ChunkSizeX;
            blockEndX   = blockStartX + ws.ChunkSizeX;
        }

        /// <summary>获取 Chunk 在 Y 轴上的 Block 范围 [inclusive, exclusive)。</summary>
        public static void GetChunkBlockRangeY(ChunkCoordinate chunk,
            out int blockStartY, out int blockEndY, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            blockStartY = chunk.y * ws.ChunkSizeY;
            blockEndY   = blockStartY + ws.ChunkSizeY;
        }

        /// <summary>Chunk 内 block X 数量。</summary>
        public static int ChunkBlockCountX(WorldSettings settings = null)
        {
            return (settings ?? WorldSettings.Instance).ChunkSizeX;
        }

        /// <summary>Chunk 内 block Y 数量。</summary>
        public static int ChunkBlockCountY(WorldSettings settings = null)
        {
            return (settings ?? WorldSettings.Instance).ChunkSizeY;
        }

        /// <summary>将 Chunk 内的局部 2D 坐标转为扁平化 1D 索引（行优先）。</summary>
        public static int LocalToFlatIndex(int localX, int localY, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            return localY * ws.ChunkSizeX + localX;
        }

        /// <summary>将扁平化 1D 索引转回局部 2D 坐标。</summary>
        public static void FlatIndexToLocal(int flatIndex, out int localX, out int localY,
            WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            localX = flatIndex % ws.ChunkSizeX;
            localY = flatIndex / ws.ChunkSizeX;
        }

        // ═══════════════════════════════════════
        //  确定性 Hash 与 随机
        // ═══════════════════════════════════════

        /// <summary>
        /// 基于坐标和种子生成确定性 hash 值。
        ///
        /// 使用 FNV-1a 风格 hash，保证：
        ///   - 相同 (x, y, seed) 永远产生相同值
        ///   - 不同坐标产生高度不同的值
        ///   - 可用于多线程生成（无状态）
        /// </summary>
        public static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)seed;
                h ^= (uint)x * 0x9E3779B9;
                h = (h ^ (h >> 16)) * 0x85EBCA6B;
                h ^= (uint)y * 0x9E3779B9;
                h = (h ^ (h >> 13)) * 0xC2B2AE35;
                h ^= h >> 16;
                return h;
            }
        }

        /// <summary>
        /// 基于 Block 坐标和种子生成确定性 hash。
        /// </summary>
        public static uint HashBlock(BlockCoordinate block, int seed)
        {
            return Hash(block.x, block.y, seed);
        }

        /// <summary>
        /// 基于 Chunk 坐标和种子生成确定性 hash。
        /// </summary>
        public static uint HashChunk(ChunkCoordinate chunk, int seed)
        {
            return Hash(chunk.x, chunk.y, seed);
        }

        /// <summary>
        /// 从 hash 值生成 [0, 1) 的浮点数。
        /// </summary>
        public static float HashToFloat(uint hash)
        {
            return (hash & 0x007FFFFFu) / 8388607.0f;
        }

        /// <summary>
        /// 从 hash 值生成 [min, max) 的浮点数。
        /// </summary>
        public static float HashToFloatRange(uint hash, float min, float max)
        {
            return min + HashToFloat(hash) * (max - min);
        }

        /// <summary>
        /// 从 hash 值生成 [0, maxExclusive) 的整数。
        /// </summary>
        public static int HashToInt(uint hash, int maxExclusive)
        {
            return (int)(hash % (uint)maxExclusive);
        }

        /// <summary>
        /// 从 hash 值生成 [minInclusive, maxExclusive) 的整数。
        /// </summary>
        public static int HashToIntRange(uint hash, int minInclusive, int maxExclusive)
        {
            return minInclusive + HashToInt(hash, maxExclusive - minInclusive);
        }

        /// <summary>
        /// 确定性两值选择。
        /// </summary>
        public static bool HashToBool(uint hash)
        {
            return (hash & 1) == 1;
        }

        /// <summary>
        /// 以给定概率返回 true。
        /// </summary>
        public static bool HashToChance(uint hash, float probability)
        {
            return HashToFloat(hash) < probability;
        }

        /// <summary>
        /// 基于坐标+种子创建 System.Random，供需要完整随机 API 的场景使用。
        /// </summary>
        public static System.Random CreateRandom(int x, int y, int seed)
        {
            return new System.Random(unchecked((int)Hash(x, y, seed)));
        }

        /// <summary>
        /// 基于 Block 创建 System.Random。
        /// </summary>
        public static System.Random CreateRandom(BlockCoordinate block, int seed)
        {
            return CreateRandom(block.x, block.y, seed);
        }

        // ═══════════════════════════════════════
        //  Chunk 流式加载辅助
        // ═══════════════════════════════════════

        /// <summary>
        /// 计算需要加载的 Chunk 矩形范围（以 center 为中心，半径以 Chunk 为单位）。
        /// 所有坐标 clamp 到世界边界内。
        /// </summary>
        public static void GetLoadRect(
            ChunkCoordinate center, int chunkRadius,
            out ChunkCoordinate min, out ChunkCoordinate max,
            WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            int cx = center.x;
            int cy = center.y;

            int minX = Math.Max(0, cx - chunkRadius);
            int minY = Math.Max(0, cy - chunkRadius);
            int maxX = Math.Min(ws.WorldWidthInChunks  - 1, cx + chunkRadius);
            int maxY = Math.Min(ws.WorldHeightInChunks - 1, cy + chunkRadius);

            min = new ChunkCoordinate(minX, minY);
            max = new ChunkCoordinate(maxX, maxY);
        }

        /// <summary>
        /// 计算两个 Chunk 之间需要加载多少个 Chunk。
        /// </summary>
        public static int GetLoadRectChunkCount(ChunkCoordinate min, ChunkCoordinate max)
        {
            int w = max.x - min.x + 1;
            int h = max.y - min.y + 1;
            return w * h;
        }

        // ═══════════════════════════════════════
        //  调试
        // ═══════════════════════════════════════

        [System.Diagnostics.Conditional("UNITY_EDITOR")]
        public static void LogCoordinateInfo(BlockCoordinate block, WorldSettings settings = null)
        {
            var ws = settings ?? WorldSettings.Instance;
            DecomposeBlock(block, out var chunk, out int lx, out int ly, ws);
            Debug.Log(
                $"Block({block.x}, {block.y}) -> " +
                $"Chunk({chunk.x}, {chunk.y}) + Local({lx}, {ly}) " +
                $"| InBounds={IsBlockInBounds(block, ws)}");
        }
    }
}
