# RandomMap Foundation

面向 Unity 2022.3 的二维格子世界底座，提供确定性地形生成、区块流送、方块修改与存档，以及可视化结构模板编辑器。

它是开发横板沙盒、探索和建造游戏的起点，不是完整游戏。仓库中的颜色块、建筑和功能物件用于验证技术；具体游戏的剧情、战斗、生存与进度系统不属于本底座。

## 环境

- 本项目使用 **Unity 2022.3.51f1c1**，URP **14.0.11**。其他 Unity 版本需要自行验证迁移。
- Windows 独立构建需要安装 Windows Build Support。
- 使用 Unity Package Manager 恢复 `Packages/manifest.json` 和 `packages-lock.json` 中的依赖，需要联网。
- Unity MCP 是开发辅助依赖，不是运行游戏的前提；已固定到锁文件对应的提交，避免跟随 `main` 漂移。

## 第一次打开

1. 克隆仓库，用 Unity Hub 打开根目录，等待导入和编译。
2. 打开 `Assets/Scenes/FoundationDemo.unity`。如果尚未生成，在菜单运行 **Tools → RandomMap → Release → Create Foundation Demo**。
3. 点击 Play。示例会使用独立的 `foundation-demo-v1` 存档，不会打开原 SampleScene 的世界。
4. WASD 或方向键移动观察相机，Shift 加速，滚轮缩放；左键挖掘，右键放置石块，E 对指针下有碰撞的功能物件交互。
5. F5 或面板 Save 保存；Close 保存并关闭；Reopen 重新读取。编辑仅作用于已加载格子。

这是自由相机演示，不含受重力影响的玩家控制器。示例宝箱 API 返回物品 ID，尚无背包 UI；并非所有装饰都有碰撞或交互。

## 主要能力

| 模块 | 内容 |
| --- | --- |
| 世界数据 | 前景、背景墙、液体数据字段、方块与区块坐标、有限边界 |
| 生成管线 | 群系布局、地形、噪声洞穴、蠕虫隧道、跨区块 CA 平滑、矿石、地表与结构 |
| 运行时 | 位置跟随、区块加载卸载、显示与碰撞刷新、有上限的卸载数据缓存 |
| 保存 | WorldId 隔离、玩家编辑、生成配方快照、结构布局快照、门宝箱等状态 |
| 结构工具 | 分层绘制、擦除、撤销重做、受控随机、Sprite/Prefab 物件、地基与周边清空 |
| 验证 | 生成顺序一致性、负坐标与边界、结构与物件数据、关闭重开与修改恢复 |

## 配置自己的世界

右键 Project → **Create → RandomMap → World Runtime Config**，指定 `WorldSettings`、生成配方和结构集合，并拖到 `RuntimeBootstrap.configuration`。

- `WorldSettings`：区块与世界大小、每格世界尺寸、原点模式。当前居中世界要求宽高的区块数为偶数。
- `Recipe`：地形、洞穴、蠕虫、平滑、矿石、布局参数，以及阶段开关。
- `Templates`：允许参与生成的结构模板集合。未指定时不强制生成城堡或地牢。
- `IncludeBuiltinSamples`：是否额外使用小屋、废墟和地牢入口等代码样例，正式项目可关闭。
- `Follow Target`：区块流送跟随的 Transform。未指定时回退到 RuntimeAnchor，最后回退到世界入口自身。
- `WorldId` 与 Seed：世界身份与生成种子。创建新世界应换 WorldId，仅改 Seed 不能继续读取同一世界。

新世界保存生成配方；之后修改配置资产不会改变该存档的配方。世界尺寸、原点、种子等身份不匹配会拒绝加载。旧存档、内容 ID 与生成代码版本的边界见[存档说明](Docs/Saving.md)。

默认宏观布局仍采用横向群系链。其他布局可通过继承 `RuntimeBootstrap` 覆盖 `CreateLayout` 和 `ConfigurePipeline` 接入；不是所有布局都能只靠 Inspector 配置。

## 结构编辑器

菜单 **Tools → RandomMap → Structure Editor**，双击 `Assets/WorldContent/Structures/Templates/HybridCastle.asset` 体验样例。完整步骤见[结构编辑器使用说明](Docs/StructureEditorGuide.md)。

- 左键绘制，右键擦除当前层；前景、墙和物件互不连带删除。
- Keep 保留原世界数据，Replace 写入，Clear 清空。小点只是 Keep 标记，默认显示。
- 宽高按 Enter 或失焦后提交；右侧九宫格可快捷定位锚点。
- 世界预览使用附加场景；查看普通世界时应关闭预览，避免相机覆盖。
- 旧世界读取结构快照；修改模板后请用新的 WorldId 检查新布局。

## 验证与构建

在非 Play 状态执行 **Tools → RandomMap → Release → Verify All**。功能物件的运行验证另在结构预览 Play 状态执行 **Verify Structure Play Mode**。

批处理可以使用：

```powershell
& "C:/Program Files/Unity/Hub/Editor/2022.3.51f1c1/Editor/Unity.exe" `
  -batchmode -nographics -projectPath "D:/Projects/RandomMap" `
  -executeMethod RandomMap.Editor.FoundationReleaseTools.BatchVerifyAndBuild `
  -logFile "D:/Projects/foundation-build.log"
```

不要同时用另一个 Editor 打开同一目录。命令会生成示例、执行验证并构建 Windows 开发版本到 `Builds/FoundationDemo/`，结果用日志与退出码判断。独立构建不会包含编辑器程序集。

也可以运行 `Tools/Verify-Foundation.ps1 -UnityPath <Unity.exe路径> -ProjectPath <独立验收目录>`。该脚本仅为子进程补齐部分终端环境缺少的 `ALLUSERSPROFILE`，避免 UPM 在发现配置路径时失败，不更改系统环境设置。

## 接入游戏与当前边界

阅读[架构与接入](Docs/Architecture.md)、[收尾验收记录](Docs/FoundationRelease.md)及[项目复制说明](Docs/Forking.md)。

当前只支持一个活动运行世界；结构预览使用临时配置作用域。世界为有限矩形，**尚未实现左右闭环**；液体目前是数据与显示基础，没有流体模拟。运行生成在主线程分批执行，不保证大配置下无卡顿；自动拼接为四邻接16变体。不要把枚举占位类型、敌人出生标记或碰撞盒视为完整游戏系统。

## 仓库与授权

公开前执行 `Tools/Audit-Publication.ps1`，再用 `Tools/Export-Foundation.ps1 -Destination <新的项目外目录>` 导出。导出按明确的路径与文件类型范围筛选，拒绝审计发现，生成逐文件 SHA256 清单，不复制旧 Git 历史。规则与使用边界见[公开发布说明](Docs/Publication.md)。

`Assets/LocalContent` 用于本机试画模板，`LocalOnly` 用于本机资料；两者都不进入公共模板注册表或发布快照。缓存、构建输出、本机设置、文档生成依赖和个人设计资料也不进入公开内容。原文件仍保留在本机。

项目标识为 `RandomMap / RandomMapFoundation`。更改产品标识会改变 Unity 的存档根目录，旧存档不会自动迁移或删除；创建游戏工程时应再次设置独立产品标识。

本次没有替作者选择开源许可证。公开阅读与获得代码使用授权不同；正式公开或允许第三方复用前，作者应选择许可证并确认第三方包、字体及素材各自授权。包本身的许可证不由本 README 覆盖。
