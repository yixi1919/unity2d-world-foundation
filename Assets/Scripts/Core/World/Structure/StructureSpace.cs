using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>模板位置以格为单位；图片像素不参与世界坐标计算。</summary>
    public static class StructureSpace
    {
        public const int PixelsPerCell = 64;
        public const int DefaultChunkSize = 32;
        public const float DefaultCellSize = 1f;

        public static Vector2 ToWorld(Vector2 localCells, Vector2Int origin, float cellSize)
            => (localCells + (Vector2)origin) * cellSize;

        public static Vector2 ToLocal(Vector2 world, Vector2Int origin, float cellSize)
            => world / cellSize - (Vector2)origin;

        public static Vector2 Snap(Vector2 cells, float step)
        {
            if (step <= 0f) return cells;
            return new Vector2(Mathf.Round(cells.x / step) * step, Mathf.Round(cells.y / step) * step);
        }

        public static Rect ObjectBounds(Vector2 anchor, Vector2 size, Vector2 pivot, bool flipX=false, bool flipY=false, float rotation=0)
        {
            Vector2 min = Vector2.one * float.PositiveInfinity, max = Vector2.one * float.NegativeInfinity;
            var q = Quaternion.Euler(0,0,rotation);
            for(int i=0;i<4;i++)
            {
                Vector2 point=Vector2.Scale(new Vector2(i%2,i/2)-pivot,size);
                point=Vector2.Scale(point,new Vector2(flipX?-1:1,flipY?-1:1));
                point=anchor+(Vector2)(q*(Vector3)point); min=Vector2.Min(min,point);max=Vector2.Max(max,point);
            }
            return Rect.MinMaxRect(min.x,min.y,max.x,max.y);
        }

        public static Vector2Int ChunkAt(Vector2 cells, int width = DefaultChunkSize, int height = DefaultChunkSize)
            => new Vector2Int(WorldMath.FloorDiv(Mathf.FloorToInt(cells.x), width),
                WorldMath.FloorDiv(Mathf.FloorToInt(cells.y), height));
    }
}
