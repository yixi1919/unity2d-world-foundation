using System;
using System.Collections.Generic;
using RandomMap.Core;

namespace RandomMap.Generation
{
    /// <summary>
    /// 最小诊断模式：每 Chunk 一行 [GEN] 摘要 + 暴跌 [WARNING]。
    ///
    /// 用法：
    ///   1. 在 Terrain/Cave/WormDigger/CA 的 Execute 末尾调用 RecordSolid()
    ///   2. 在 ChunkRenderer.BuildMesh 末尾调用 Flush()
    ///   3. 在运行时 Awake 中设置 Enabled=true, Log=Debug.Log
    ///
    /// 不产生任何中间日志。每 Chunk 仅 1 行输出。
    /// </summary>
    public static class ChunkGenerationDebugger
    {
        public static bool Enabled;
        public static Action<string> Log;

        // ── 每 Chunk 的阶段 solid 计数 ──
        static readonly Dictionary<ChunkCoordinate, (int terrain, int afterCave, int afterWorm, int afterCA)> _stats = new();
        public static void Reset(){lock(_stats)_stats.Clear();Enabled=false;Log=null;}

        public static void RecordTerrain(ChunkCoordinate pos, int solid)
        {
            if (!Enabled) return;
            lock (_stats) { _stats[pos] = (solid, -1, -1, -1); }
        }

        public static void RecordCave(ChunkCoordinate pos, int solid)
        {
            if (!Enabled) return;
            lock (_stats)
            {
                if (_stats.TryGetValue(pos, out var s))
                    _stats[pos] = (s.terrain, solid, -1, -1);
            }
        }

        public static void RecordWorm(ChunkCoordinate pos, int solid)
        {
            if (!Enabled) return;
            lock (_stats)
            {
                if (_stats.TryGetValue(pos, out var s))
                    _stats[pos] = (s.terrain, s.afterCave, solid, -1);
            }
        }

        public static void RecordCA(ChunkCoordinate pos, int solid)
        {
            if (!Enabled) return;
            lock (_stats)
            {
                if (_stats.TryGetValue(pos, out var s))
                    _stats[pos] = (s.terrain, s.afterCave, s.afterWorm, solid);
            }
        }

        /// <summary>
        /// 在 Mesh 构建完成后调用。输出 [GEN] 行 + 可选 [WARNING]。
        /// </summary>
        public static void Flush(ChunkCoordinate pos, int meshQuads, int solidTiles, int visibleTiles)
        {
            if (!Enabled || Log == null) return;

            (int terrain, int afterCave, int afterWorm, int afterCA) s;
            lock (_stats)
            {
                if (!_stats.TryGetValue(pos, out s))
                    s = (-1, -1, -1, -1);
                _stats.Remove(pos);
            }

            // ── [GEN] 行 ──
            Log($"[GEN] {pos.ToKey()} " +
                $"TerrainSolid={s.terrain} " +
                $"AfterCave={s.afterCave} " +
                $"AfterWorm={s.afterWorm} " +
                $"AfterCA={s.afterCA} " +
                $"SolidInMesh={solidTiles} " +
                $"Visible={visibleTiles} " +
                $"MeshQuads={meshQuads}");

            // ── [WARNING] 暴跌检测 ──
            if (s.terrain > 100)
            {
                CheckDrop(pos, "Cave",    s.terrain,  s.afterCave);
                CheckDrop(pos, "Worm",    s.afterCave, s.afterWorm);
                CheckDrop(pos, "CA",      s.afterWorm, s.afterCA);
                CheckDrop(pos, "Mesh(visible vs solid)", s.afterCA > 0 ? s.afterCA : s.terrain, visibleTiles);
            }
        }

        static void CheckDrop(ChunkCoordinate pos, string stage, int before, int after)
        {
            if (before <= 0 || after < 0) return;
            float drop = (float)(before - after) / before;
            if (drop > 0.5f)
                Log($"[WARNING] {pos.ToKey()} {stage} removed {drop:P0} solids: {before} → {after}");
        }

        /// <summary>只计数 solid（typeId != 0）。单次遍历。</summary>
        public static int CountSolid(BlockData[] blocks, int count)
        {
            int n = 0;
            for (int i = 0; i < count; i++)
                if (blocks[i].typeId != 0)
                    n++;
            return n;
        }
    }
}
