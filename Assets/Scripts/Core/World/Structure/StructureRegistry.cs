using System;
using System.Collections.Generic;

namespace RandomMap.Core
{
    /// <summary>
    /// 结构注册表 — 从 StructureType 查找 IStructureGenerator + StructurePlacementConfig。
    ///
    /// 与 BiomeTable / WorldDatabase 同为静态数据库。
    ///
    /// 为什么是静态类而非 ScriptableObject:
    ///   - 生成线程中不能访问 Unity API
    ///   - 静态只读字典无锁、零 GC
    ///   - 后续可通过 Editor 工具从 JSON/SO 初始化此静态类
    ///
    /// 注册顺序:
    ///   在应用启动时（WorldGenerationTester.Awake 或 Bootstrap），
    ///   调用 StructureRegistry.Register(type, config, generator)。
    ///   StructureReservePass 和 StructurePass 依赖此注册表。
    ///
    /// 线程安全: 所有写操作在启动阶段完成，后续只读。无锁。
    /// </summary>
    public static class StructureRegistry
    {
        static readonly Dictionary<StructureType, StructurePlacementConfig> configs    = new();
        static readonly Dictionary<StructureType, IStructureGenerator>      generators = new();
        static readonly List<StructureType> registeredTypes = new();

        /// <summary>所有已注册的结构类型（按 Priority 降序）。</summary>
        public static IReadOnlyList<StructureType> RegisteredTypes => registeredTypes;

        // ───────────────────────────────
        //  注册
        // ───────────────────────────────

        /// <summary>
        /// 注册一个结构类型。
        ///
        /// 必须在 StructureReservePass.Execute 之前调用。
        /// 通常在 Bootstrap / WorldGenerationTester.Awake 中完成注册。
        ///
        /// 线程安全: 所有 Register 应在单线程启动阶段完成。
        /// </summary>
        public static void Register(
            StructurePlacementConfig config,
            IStructureGenerator generator)
        {
            if (generator == null)
                throw new ArgumentNullException(nameof(generator));
            if (config.Type != generator.Type)
                throw new ArgumentException(
                    $"Config.Type ({config.Type}) 与 generator.Type ({generator.Type}) 不匹配。");

            var type = config.Type;
            registeredTypes.Remove(type);
            configs[type]    = config;
            generators[type] = generator;

            // 按 Priority 降序插入
            int insertIdx = 0;
            for (; insertIdx < registeredTypes.Count; insertIdx++)
            {
                if (config.Priority > configs[registeredTypes[insertIdx]].Priority)
                    break;
            }
            registeredTypes.Insert(insertIdx, type);
        }

        /// <summary>清空所有注册（仅用于测试）。</summary>
        public static void Clear()
        {
            configs.Clear();
            generators.Clear();
            registeredTypes.Clear();
        }

        // ───────────────────────────────
        //  查询
        // ───────────────────────────────

        /// <summary>获取放置配置。</summary>
        public static StructurePlacementConfig GetConfig(StructureType type)
        {
            if (configs.TryGetValue(type, out var cfg))
                return cfg;
            throw new KeyNotFoundException(
                $"StructureType.{type} 未注册。请先调用 StructureRegistry.Register()。");
        }

        /// <summary>获取生成器。</summary>
        public static IStructureGenerator GetGenerator(StructureType type)
        {
            if (generators.TryGetValue(type, out var gen))
                return gen;
            throw new KeyNotFoundException(
                $"StructureType.{type} 的 IStructureGenerator 未注册。请先调用 StructureRegistry.Register()。");
        }

        /// <summary>检查类型是否已注册。</summary>
        public static bool IsRegistered(StructureType type)
            => generators.ContainsKey(type);

        /// <summary>获取所有配置（供 StructureReservePass 遍历）。</summary>
        public static IEnumerable<StructurePlacementConfig> GetAllConfigs()
        {
            foreach (var type in registeredTypes)
                yield return configs[type];
        }
    }
}
