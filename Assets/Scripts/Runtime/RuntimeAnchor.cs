using UnityEngine;

namespace RandomMap.Runtime
{
    /// <summary>
    /// 世界空间位置锚点 — 纯位置提供者，不计算 Chunk 坐标。
    ///
    /// Chunk 坐标由 WorldStreamingSystem.UpdatePlayerChunk 统一计算，
    /// 保证只有一条转换链 worldPos → block → chunk，避免双重计算源导致不一致。
    ///
    /// 挂载到 player 或其他需要世界流式加载跟随的 GameObject。
    /// </summary>
    public class RuntimeAnchor : MonoBehaviour
    {
        [SerializeField] bool logMovement;
        public static RuntimeAnchor Instance { get; private set; }

        /// <summary>
        /// 当前世界空间位置。每帧在 LateUpdate 更新。
        /// WorldStreamingSystem 读取此值计算玩家所在 Chunk。
        /// </summary>
        public Vector2 WorldPosition { get; private set; }

        /// <summary>上一帧世界位置。</summary>
        public Vector2 LastPosition { get; private set; }

        /// <summary>本帧位置是否发生变化。</summary>
        public bool HasMoved { get; private set; }

        void Awake()
        {
            Instance = this;
            WorldPosition = transform.position;
            LastPosition = WorldPosition;

            if(logMovement)Debug.Log($"[RuntimeAnchor] Init: worldPos=({WorldPosition.x:F2}, {WorldPosition.y:F2})");
        }

        void LateUpdate()
        {
            LastPosition = WorldPosition;
            WorldPosition = transform.position;

            HasMoved = WorldPosition != LastPosition;

            if (HasMoved && logMovement)
            {
                Debug.Log($"[RuntimeAnchor] Moved: " +
                          $"({LastPosition.x:F2}, {LastPosition.y:F2}) → " +
                          $"({WorldPosition.x:F2}, {WorldPosition.y:F2})");
            }
        }
        void OnDestroy(){if(Instance==this)Instance=null;}
    }
}
