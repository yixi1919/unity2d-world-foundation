#if UNITY_EDITOR
using System;
using RandomMap.Core;
using RandomMap.Generation;
using RandomMap.Generation.Layout;
using RandomMap.Generation.Passes;
using RandomMap.Runtime;
using UnityEditor;
using UnityEngine;

namespace RandomMap.Editor
{
    public static class WorldGenerationVerification
    {
        static int assertions;
        static void Check(bool ok, string message) { assertions++; if (!ok) throw new Exception(message); }

        [MenuItem("Tools/RandomMap/Verify World Generation")]
        public static void Run()
        {
            if (Application.isPlaying) throw new InvalidOperationException("Run generation verification outside Play Mode.");
            var settings = ScriptableObject.CreateInstance<WorldSettings>();
            settings.SetCenterWorld(true);
            var previous = WorldSettings.SwapCurrent(settings);
            assertions = 0;
            var timer = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                VerifyHalo(settings);
                foreach (int seed in new[] { 123456, -923 }) VerifyOrder(settings, seed);
                VerifyViews(settings);
                VerifySaveVersions(settings);
                Debug.Log($"[WorldGenerationVerification] PASS: {assertions} assertions, {timer.ElapsedMilliseconds} ms. Halo/global reference, seed order/reload, view load/unload, save versions.");
            }
            finally { WorldSettings.SwapCurrent(previous); UnityEngine.Object.DestroyImmediate(settings); }
        }

        // Compare tilewise halo CA against independently evolved 4x4-chunk region.
        static void VerifyHalo(WorldSettings settings)
        {
            int w = settings.ChunkSizeX, h = settings.ChunkSizeY;
            int width = w * 4, height = h * 4;
            var src = new BlockData[width * height];
            BlockData Cell(int x, int y)
            {
                uint hash = unchecked((uint)(x * 73856093 ^ y * 19349663));
                return hash % 13 == 0 ? new BlockData { typeId = (ushort)BlockType.Dirt } :
                    hash % 7 < 4 ? new BlockData { typeId = (ushort)BlockType.Stone } : BlockData.Air;
            }
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++) src[y * width + x] = Cell(x - w * 2, y - h * 2);
            var dst = new BlockData[src.Length];
            var cfg = CellularAutomataPassConfig.Default;
            for (int i = 0; i < cfg.Iterations; i++)
            {
                for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
                {
                    var b = src[y * width + x]; int count = 0;
                    for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                        if ((dx != 0 || dy != 0) && x + dx >= 0 && x + dx < width && y + dy >= 0 && y + dy < height && src[(y + dy) * width + x + dx].typeId != 0) count++;
                    if (b.typeId == 0 && count >= cfg.BirthThreshold) b = new BlockData { typeId = (ushort)BlockType.Stone };
                    else if (b.typeId == (ushort)BlockType.Stone && count < cfg.DeathThreshold) b = BlockData.Air;
                    dst[y * width + x] = b;
                }
                (src, dst) = (dst, src);
            }
            ChunkData Sample(ChunkCoordinate p)
            {
                var c = new ChunkData(p);
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++) c.Blocks.Raw[y * w + x] = Cell(p.x * w + x, p.y * h + y);
                return c;
            }
            var pass = new CellularAutomataPass(new WorldData(settings), cfg, Sample);
            for (int cy = -1; cy <= 0; cy++) for (int cx = -1; cx <= 0; cx++)
            {
                var p = new ChunkCoordinate(cx, cy); var c = Sample(p);
                var ctx = new ChunkGenerationContext(new WorldSeed(1), p, settings, c, 0, pass.PassId, 1);
                pass.Execute(ref ctx);
                for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                    Check(c.Blocks.Raw[y * w + x].typeId == src[((cy + 2) * h + y) * width + (cx + 2) * w + x].typeId, "CA differs from global reference at chunk boundary");
            }
        }

        static void VerifyOrder(WorldSettings settings, int seedValue)
        {
            var seed = new WorldSeed(seedValue);
            var layout = WorldLayoutGenerator.Generate(seed, settings);
            GenerationPipeline Pipeline(out WorldData world)
            {
                world = new WorldData(settings) { Layout = layout, StructureManifest = new StructureManifest() };
                var p = new GenerationPipeline(settings, world, seed);
                WorldGenerationProfile.Register(p, world, seed, layout); return p;
            }
            var a = Pipeline(out var wa); var b = Pipeline(out var wb);
            var positions = new[] { new ChunkCoordinate(-1, -2), new ChunkCoordinate(0, -2), new ChunkCoordinate(-1, -1), new ChunkCoordinate(0, -1),
                new ChunkCoordinate(WorldMath.FloorDiv(wa.Bounds.BlockMinX, settings.ChunkSizeX), WorldMath.FloorDiv(wa.Bounds.BlockMinY, settings.ChunkSizeY)),
                new ChunkCoordinate(WorldMath.FloorDiv(wa.Bounds.BlockMaxX - 1, settings.ChunkSizeX), WorldMath.FloorDiv(wa.Bounds.BlockMaxY - 1, settings.ChunkSizeY)) };
            var expected = new ChunkData[positions.Length];
            for (int i = 0; i < positions.Length; i++) expected[i] = a.GenerateSync(positions[i]);
            for (int i = positions.Length - 1; i >= 0; i--)
            {
                var c = b.GenerateSync(positions[i]);
                for (int j = 0; j < c.Blocks.Raw.Length; j++) Check(c.Blocks.Raw[j].Equals(expected[i].Blocks.Raw[j]), "Generation depends on loading order");
            }
            wa.UnloadChunk(positions[0]);
            Check(wa.RestoreUnloadedChunk(positions[0]), "Unloaded chunk could not restore");
            Check(wa.TryGetChunk(positions[0], out var restored) && ReferenceEquals(restored, expected[0]), "Restore lost original data");
            wa.UnloadChunk(positions[0]);
            var regenerated = a.GenerateSync(positions[0]);
            for (int j = 0; j < regenerated.Blocks.Raw.Length; j++) Check(regenerated.Blocks.Raw[j].Equals(expected[0].Blocks.Raw[j]), "Regeneration differs");
            Check(wa.StructureManifest.GenerationVersion == WorldGenerationProfile.CurrentVersion, "New world version incorrect");
        }

        static void VerifySaveVersions(WorldSettings settings)
        {
            foreach (int generation in new[] { 1, WorldGenerationProfile.CurrentVersion })
            {
                using var stream = new System.IO.MemoryStream();
                using var writer = new System.IO.BinaryWriter(stream, System.Text.Encoding.UTF8, true);
                WorldManifestStore.Write(writer, 42, settings, new StructureManifest { GenerationVersion = generation }, "verification");
                writer.Flush(); stream.Position = 0;
                using var reader = new System.IO.BinaryReader(stream, System.Text.Encoding.UTF8, true);
                Check(WorldManifestStore.Read(reader, 42, settings, "verification").GenerationVersion == generation, "Generation version lost in save");
            }
            foreach (int version in new[] { 1, 2 })
            {
                using var stream = new System.IO.MemoryStream();
                using var writer = new System.IO.BinaryWriter(stream, System.Text.Encoding.UTF8, true);
                writer.Write(0x524D5354); writer.Write(version); writer.Write(42);
                writer.Write(settings.WorldWidthInBlocks); writer.Write(settings.WorldHeightInBlocks);
                if (version == 2) { writer.Write("verification"); writer.Write(0); }
                writer.Write(0); writer.Flush(); stream.Position = 0;
                using var reader = new System.IO.BinaryReader(stream, System.Text.Encoding.UTF8, true);
                Check(WorldManifestStore.Read(reader, 42, settings, "verification").GenerationVersion == 1, "Legacy save did not retain legacy generator");
            }
        }

        static void VerifyViews(WorldSettings settings)
        {
            var world = new WorldData(settings);
            var go = new GameObject("GenerationVerificationViews");
            var atlas = ScriptableObject.CreateInstance<TileAtlasConfig>();
            var texture = new Texture2D(4, 4);
            atlas.atlasTexture = texture; atlas.tilePixelSize = 1;
            atlas.entries = new[] { new TileAtlasEntry { blockType = BlockType.Stone, renderMode = TileRenderMode.Autotile } };
            try
            {
                var view = go.AddComponent<ChunkViewManager>(); view.Initialize(world, atlas);
                ChunkData Solid(ChunkCoordinate p) { var c = new ChunkData(p); for (int i = 0; i < c.Blocks.Raw.Length; i++) c.Blocks.Raw[i] = new BlockData { typeId = (ushort)BlockType.Stone }; return c; }
                var left = new ChunkCoordinate(-1, 0); var right = new ChunkCoordinate(0, 0);
                world.InsertChunk(Solid(left));
                Mesh Mesh() => go.transform.Find("Chunk_" + left.ToKey()).GetComponent<MeshFilter>().sharedMesh;
                var first = Mesh(); var uv = first.uv;
                world.InsertChunk(Solid(right)); var connected = Mesh();
                Check(connected != first, "Neighbor view did not refresh after load");
                bool changed = false; var next = connected.uv;
                for (int i = 0; i < next.Length; i++) changed |= next[i] != uv[i];
                Check(changed, "Autotile boundary UV did not update");
                world.UnloadChunk(right);
                var unconnected = Mesh().uv;
                for (int i = 0; i < uv.Length; i++) Check(uv[i] == unconnected[i], "Autotile boundary did not restore after unload");
                Check(world.RestoreUnloadedChunk(right), "Neighbor could not reload");
                var reloaded = Mesh().uv;
                for (int i = 0; i < next.Length; i++) Check(next[i] == reloaded[i], "Autotile boundary did not restore after reload");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); UnityEngine.Object.DestroyImmediate(atlas); UnityEngine.Object.DestroyImmediate(texture); }
        }
    }
}
#endif
