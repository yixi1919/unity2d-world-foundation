using System.Collections.Generic;
using RandomMap.Core;
using UnityEngine;

namespace RandomMap.Runtime
{
    public static class ChunkSupplementRenderer
    {
        public static void Add(GameObject root, ChunkData chunk, float cellSize, TileAtlasConfig atlas, Material material, WorldContentCatalog catalog)
        {
            if (catalog == null) return;
            var vertices = new List<Vector3>(); var uv = new List<Vector2>(); var triangles = new List<int>();
            int width = chunk.Bounds.SizeX, height = chunk.Bounds.SizeY;
            for (int y = 0; y < height; y++) for (int x = 0; x < width; x++)
            {
                var b = chunk.Blocks.Raw[y * width + x];
                if (b.wallId == 0 || atlas == null) continue;
                int index = System.Array.FindIndex(catalog.Walls,w => (byte)w.Type == b.wallId);
                if (index < 0) continue;
                int cell = catalog.Blocks.Length + index; int col = cell % atlas.Columns, row = cell / atlas.Columns;
                Rect r = new Rect(col/(float)atlas.Columns,1f-(row+1)/(float)atlas.Rows,1f/atlas.Columns,1f/atlas.Rows);
                int start = vertices.Count;
                vertices.Add(new Vector3(x*cellSize,y*cellSize,0.1f)); vertices.Add(new Vector3((x+1)*cellSize,y*cellSize,0.1f));
                vertices.Add(new Vector3((x+1)*cellSize,(y+1)*cellSize,0.1f)); vertices.Add(new Vector3(x*cellSize,(y+1)*cellSize,0.1f));
                uv.Add(new Vector2(r.x,r.y)); uv.Add(new Vector2(r.xMax,r.y)); uv.Add(new Vector2(r.xMax,r.yMax)); uv.Add(new Vector2(r.x,r.yMax));
                triangles.AddRange(new[] {start,start+1,start+2,start,start+2,start+3});
            }
            if (vertices.Count > 0)
            {
                var mesh = new Mesh { name = "WallMesh" };
                if(vertices.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices); mesh.SetUVs(0,uv); mesh.SetTriangles(triangles,0); mesh.RecalculateBounds();
                var walls = new GameObject("Walls"); walls.transform.SetParent(root.transform,false);
                walls.layer=root.layer;
                walls.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = walls.AddComponent<MeshRenderer>(); renderer.sharedMaterial = material; renderer.sortingOrder = -20;
            }
            // 每行合并连续实心格，避免每格一个 Collider。
            for (int y = 0; y < height; y++)
            {
                int start = -1;
                for (int x = 0; x <= width; x++)
                {
                    bool solid = false;
                    if (x < width)
                    { var b = chunk.Blocks.Raw[y*width+x]; var def = catalog.Block((BlockType)b.typeId); solid = b.typeId != 0 && (def == null || def.Solid); }
                    if (solid && start < 0) start = x;
                    if (!solid && start >= 0)
                    {
                        var box = root.AddComponent<BoxCollider2D>(); box.size = new Vector2((x-start)*cellSize,cellSize);
                        box.offset = new Vector2((start+x)*0.5f*cellSize,(y+0.5f)*cellSize); start = -1;
                    }
                }
            }
        }
    }
}
