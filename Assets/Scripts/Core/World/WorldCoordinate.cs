using System;
using UnityEngine;

namespace RandomMap.Core
{
    /// <summary>
    /// World 坐标 — 世界空间中的连续浮点位置。
    ///
    /// 用于实体位置、摄像机、物理等连续空间概念。
    /// 可以与 BlockCoordinate（离散格子）和 Vector2/Vector3（Unity）自由转换。
    /// </summary>
    [System.Serializable]
    public struct WorldCoordinate : IEquatable<WorldCoordinate>
    {
        public float x;
        public float y;

        // ──────────────────────────
        //  构造
        // ──────────────────────────

        public WorldCoordinate(float x, float y)
        {
            this.x = x;
            this.y = y;
        }

        public WorldCoordinate(Vector2 v) : this(v.x, v.y) { }

        public static WorldCoordinate zero  => new WorldCoordinate(0f, 0f);
        public static WorldCoordinate one   => new WorldCoordinate(1f, 1f);

        // ──────────────────────────
        //  Block 转换
        // ──────────────────────────

        /// <summary>Floor 到最近的 BlockCoordinate（世界坐标所在格子的索引）。</summary>
        public readonly BlockCoordinate ToBlockCoordinate()
        {
            var ws = WorldSettings.Instance;
            return new BlockCoordinate(
                Mathf.FloorToInt(x / ws.TileSize),
                Mathf.FloorToInt(y / ws.TileSize));
        }

        /// <summary>四舍五入到最近的 BlockCoordinate。</summary>
        public readonly BlockCoordinate RoundToBlockCoordinate()
        {
            var ws = WorldSettings.Instance;
            return new BlockCoordinate(
                Mathf.RoundToInt(x / ws.TileSize),
                Mathf.RoundToInt(y / ws.TileSize));
        }

        /// <summary>此坐标所在的 Chunk。</summary>
        public readonly ChunkCoordinate Chunk => ToBlockCoordinate().Chunk;

        /// <summary>Block 中心对应的 WorldCoordinate。</summary>
        public static WorldCoordinate FromBlockCenter(BlockCoordinate block)
        {
            return new WorldCoordinate(block.CenterWorld);
        }

        /// <summary>Block 左下角对应的 WorldCoordinate。</summary>
        public static WorldCoordinate FromBlockMin(BlockCoordinate block)
        {
            return new WorldCoordinate(block.MinWorld);
        }

        // ──────────────────────────
        //  边界
        // ──────────────────────────

        /// <summary>是否在世界边界内。兼容 CenterWorld 的负坐标。</summary>
        public readonly bool IsInBounds()
        {
            var ws = WorldSettings.Instance;
            var bounds = new WorldBounds(ws);
            return bounds.ContainsWorld(this);
        }

        /// <summary>Clamp 到世界边界内。兼容 CenterWorld 的负坐标。</summary>
        public readonly WorldCoordinate ClampToBounds()
        {
            var ws = WorldSettings.Instance;
            var bounds = new WorldBounds(ws);
            return new WorldCoordinate(
                Mathf.Clamp(x, bounds.WorldMinX, bounds.WorldMaxX - 0.0001f),
                Mathf.Clamp(y, bounds.WorldMinY, bounds.WorldMaxY - 0.0001f));
        }

        // ──────────────────────────
        //  数学
        // ──────────────────────────

        public readonly float Magnitude => Mathf.Sqrt(x * x + y * y);
        public readonly float SqrMagnitude => x * x + y * y;

        public readonly float Distance(WorldCoordinate other) => (this - other).Magnitude;
        public readonly float SqrDistance(WorldCoordinate other) => (this - other).SqrMagnitude;

        public readonly WorldCoordinate Normalized
        {
            get
            {
                float m = Magnitude;
                if (m < 1e-6f) return zero;
                return new WorldCoordinate(x / m, y / m);
            }
        }

        // ──────────────────────────
        //  序列化
        // ──────────────────────────

        public override readonly string ToString() => $"World({x:F2}, {y:F2})";

        // ──────────────────────────
        //  相等
        // ──────────────────────────

        public readonly bool Equals(WorldCoordinate other)
            => Mathf.Approximately(x, other.x) && Mathf.Approximately(y, other.y);

        public override readonly bool Equals(object obj)
            => obj is WorldCoordinate c && Equals(c);

        public override readonly int GetHashCode()
            => x.GetHashCode() ^ (y.GetHashCode() << 2);

        public static bool operator ==(WorldCoordinate a, WorldCoordinate b) => a.Equals(b);
        public static bool operator !=(WorldCoordinate a, WorldCoordinate b) => !a.Equals(b);

        // ──────────────────────────
        //  运算
        // ──────────────────────────

        public static WorldCoordinate operator +(WorldCoordinate a, WorldCoordinate b)
            => new WorldCoordinate(a.x + b.x, a.y + b.y);
        public static WorldCoordinate operator -(WorldCoordinate a, WorldCoordinate b)
            => new WorldCoordinate(a.x - b.x, a.y - b.y);
        public static WorldCoordinate operator *(WorldCoordinate a, float scalar)
            => new WorldCoordinate(a.x * scalar, a.y * scalar);
        public static WorldCoordinate operator *(float scalar, WorldCoordinate a)
            => new WorldCoordinate(a.x * scalar, a.y * scalar);
        public static WorldCoordinate operator /(WorldCoordinate a, float scalar)
            => new WorldCoordinate(a.x / scalar, a.y / scalar);
        public static WorldCoordinate operator -(WorldCoordinate a)
            => new WorldCoordinate(-a.x, -a.y);

        // ──────────────────────────
        //  Unity 互操作
        // ──────────────────────────

        public static implicit operator Vector2(WorldCoordinate w) => new Vector2(w.x, w.y);
        public static implicit operator Vector3(WorldCoordinate w) => new Vector3(w.x, w.y, 0f);
        public static implicit operator WorldCoordinate(Vector2 v) => new WorldCoordinate(v.x, v.y);
        public static explicit operator WorldCoordinate(Vector3 v) => new WorldCoordinate(v.x, v.y);
    }
}
