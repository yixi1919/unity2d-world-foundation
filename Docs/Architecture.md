# 架构与接入

## 范围与程序集

`RandomMap.Foundation` 包含 Core、Generation、Runtime，`RandomMap.Foundation.Editor` 只在 Editor 编译。Core 当前仍通过结构生成接口等引用 Generation，CA 又读取运行时邻居接口，因此本次不把它们强行拆成互相循环的程序集。目录表达职责，不代表全部已经解耦为独立包。

| 目录 | 职责 |
| --- | --- |
| Core/World | 世界数据、区块、方块、坐标、群系与结构定义 |
| Generation | 布局、噪声、可执行阶段、生成与流送调度 |
| Runtime | 生命周期、渲染碰撞、存档、结构物件和演示控制 |
| Editor | 结构编辑器、资产设置、验证与构建入口 |

## 世界生命周期

`RuntimeBootstrap.OpenWorld(config, id, seed, target)` 创建设置副本，恢复配方，注册结构，建立布局/结构清单、管线、流送和视图。`IsOpen` 表示成功；失败时记录 `LastError`，触发 `WorldFailed` 并清理已创建资源。无参 `OpenWorld()` 使用 Inspector 配置。

`SaveWorld()` 主动保存，失败向调用者抛出异常。自动保存、暂停、退出使用捕获日志的保存路径。`CloseWorld()` 先保存，保存失败保留世界供重试；`CloseWorld(false)` 用于明确放弃当前未保存内容或清理失败初始化。`WorldOpened` 和 `WorldClosed` 可供游戏 UI 接入。

关闭会取消视图订阅、停用并销毁生成对象、释放 Mesh/材质和运行时设置，清理注册表并恢复上一个设置。Unity 的 Destroy 在 Play 中到帧末执行，旧对象先停用避免重开时重复碰撞。不要在同一时刻打开两个 Bootstrap。

## 修改世界

```csharp
var cell = new RandomMap.Core.BlockCoordinate(10, -20);
if (bootstrap.IsOpen && bootstrap.Data.TryGetBlock(cell, out var old))
{
    old.typeId = (ushort)RandomMap.Core.BlockType.Stone;
    bootstrap.Data.SetBlock(cell, old);
}
```

交互修改用 `SetBlock`，它保存编辑差量并触发重建；`SetBlockSilent` 面向生成，不应当作玩家挖掘入口。前景和墙独立，更改 `typeId` 时保留墙字段。未加载区块应先请求生成或等待流送，不应凭空创建空区块再冒充生成完毕。

## 扩展生成

普通调参通过 `WorldRecipe`，添加自定义阶段通过 `IGenerationPass`。继承 Bootstrap 的 `CreateLayout` 可替换宏观布局，`ConfigurePipeline` 可注册另一套阶段。新阶段必须具有稳定 PassId，随机性从世界种子、坐标和独立 salt 派生，不能依赖加载顺序或 Unity 全局 Random。

当前版本保留单一宏观群系构造器及枚举内容类型；没有承诺任意内容无需代码接入。自定义布局、代码阶段、方块 ID 或群系数据库变化后，需要维护生成版本和旧世界配方，而非仅改 Inspector 默认值。

## 性能边界

- 生成按每帧区块数量限额在主线程执行，限额不是毫秒预算。首次 CA 邻域计算仍可能较重。
- CA 前阶段数据使用128区块缓存；卸载世界数据默认最多保留256区块。超出缓存会重生成，并重新应用持久化编辑。
- 当前缓存淘汰不承诺严格 LRU；玩家编辑差量随修改量增长，仍需后续分区存档方案处理超大长期世界。
- 地形实体按行合并碰撞，碎片化地形可能产生大量 Collider。编辑会重建所在与相关邻块，尚无批量编辑合并重建 API。
- 视图仍将未加载邻居视为空气，加载后刷新。必要时让数据加载范围大于可见范围。
- 侧视内部实体全部绘制，不能照搬三维体素的“周围有实体就剔除”。目前支持四邻接拼接，凹角和材质混合是后续渲染扩展。

## 游戏系统接入点

在游戏层接入玩家、战斗、背包、任务、进度、飞行与灾变，不把这些写进 Core。门的 `Interact`、宝箱的 `TakeAllItems` 等接口可由游戏交互系统调用。返回物品 ID 后由游戏背包决定如何接收。出生点只提供生成和持久化入口，AI 与死亡上报由游戏实现。
