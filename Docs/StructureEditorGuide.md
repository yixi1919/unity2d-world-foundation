# 结构编辑器使用说明

## 打开与体验

1. 保持 Unity Editor 打开，等待编译完成。
2. 菜单 `Tools > RandomMap > Structure Editor` 打开窗口，可拖动停靠。
3. 双击 `Assets/WorldContent/Structures/Templates/HybridCastle.asset` 打开混合城堡样例。
4. 点击“世界预览”，创建附加预览场景。进入 Play 后可通过预览按钮操作门、宝箱、家具和 Boss 状态。
5. “种子预览”查看受控随机结果；相同种子和 ID 得到一致结果。“预览世界原点”可检查负坐标及跨区块。
6. 原世界位于 SampleScene。检查原世界时关闭 StructurePreview 附加场景，避免预览相机盖住主相机。

## 窗口与操作

- 顶部：新建、复制模板、保存、撤销、重做、校验、种子预览、世界预览。
- 左侧：方块、墙、物件、锚点；工具、写入模式、搜索、吸附、图层显示、区块参考线。
- 中间画布：左键绘制或放置；中键或 Alt 平移；滚轮缩放。物件用选择工具选中后拖动。
- 右侧：尺寸、锚点、放置规则、预览原点、选中物件参数、校验结果。点击校验条目定位。
- Ctrl+S 保存；Ctrl+Z 撤销；Ctrl+Y 重做；Ctrl+C / Ctrl+V 复制粘贴区域；方向键移动选区；Delete 删除。
- Pencil 画笔、Rectangle 矩形、Line 直线、Fill 填充、Eyedropper 吸管、Select 选择。
- Keep 保留原地形；Replace 写入模板；Clear 清空。前景和墙分别处理，清空前景不会自动删除墙。
- 左键绘制，右键点击或拖动擦除当前层；物件层右键删除指针下最上面的物件，锁定当前层时不允许擦除。
- 左侧“清空所有物块”“清空所有墙体”“删除所有物件”只影响对应图层，确认后执行且支持撤销。
- Keep 的小点只是保留原地形的编辑提示，不是物块。默认显示，可用“显示 Keep 保留标记”关闭；墙层显示墙的 Keep 状态。手动绘制时选择方块或墙层，将“写入模式”设为 Keep，再用画笔、矩形或填充等工具左键绘制。
- 宽高输入按 Enter 或离开输入框后才提交；只有最终尺寸缩小时才提示裁切。
- 右侧“锚点快捷定位”九宫格支持四角、四边中点和中心；锚点使用合法的整数格坐标，偶数尺寸中心会取邻近格。
- 占位墙采用浅色、物块采用深色，不同类型有不同色相。Tools > RandomMap > Recolor Placeholder Tiles and Walls 会覆盖当前占位方块和墙图并重建图集；使用正式美术后不要执行此命令。
- 缩小模板会裁切超出边界的格子，物件保留原位置；窗口会提示确认。

## 尺寸与显示

- 1 格 = 1 Unity 单位。64×64 指标准图像像素，标准 Sprite 使用 64 PPU、Point 过滤。
- 默认区块 32×32 格；模板左下角为局部原点，整数坐标为格子边界，中心为整数 + 0.5。
- Position 是物件锚点；Size 用格数表示；Pivot 为 0～1 的归一化坐标。支持任意尺寸 Sprite 和 Prefab。
- 格子写入大世界数据，由区块 Mesh/UV 渲染；屋顶、门、家具、敌人等独立显示。

## Sprite 与素材库

素材库：`Assets/Resources/WorldContent/Catalog.asset`。

- `Assets/WorldContent/Art/Tiles` 为方块，`Walls` 为墙。
- `Props/Architecture` 为建筑部分，`Doors`、`Chests`、`Furniture`、`Decoration` 为其他物件；`Actors` 为角色占位图。
- 原 `Assets/Sprite/64` 用作复制源。方块对应固定 BlockType，物件通过稳定 Id 对应 Sprite/Prefab。
- 替换图像时保留 Id；移动文件、修改显示名不会改变身份。配置好 Size、Pivot、排序、碰撞与支撑。
- Sprite 导入使用 Sprite、Point、64 PPU；当前编辑器素材配置为可读。
- `Setup World Content` 更新方块图集和材质，保留已有素材定义。新增 BlockType 后重新生成。
- 新物件定义需要独立 Id、名称、Kind、Sprite/Prefab、Size、Pivot、Collision、Support 等参数。
- 样例屋顶启用了 TrianglePlaceholder 三角占位网格。换成真实异形 Sprite 时关闭该标记，设置自己的碰撞多边形。
- Prefab 可带自身渲染、碰撞和逻辑；出生点 Prefab 代表要生成的角色。

## 身份和存档

- “复制模板”生成新模板 ID、新物件局部 ID，并复制放置规则；复制物件同样生成新局部 ID。
- 编辑同一个模板时保留 ID；不要手工复用其他模板的 ID。
- 保存更新注册集合；`Upgrade and Validate Templates` 可升级、检查、注册所有模板。
- `Assets/LocalContent` 是被 Git 和公开导出忽略的本机试画目录，其中模板不会自动进入公共运行时注册集合。可继续双击编辑；需要正式发布时，移动到公共素材目录、校验并注册，再重新审计。
- 新世界使用当前模板，旧世界读取已保存快照，修改模板不会重塑旧世界建筑。
- WorldId 隔离世界存档；相同种子不代表同一存档。继续旧世界时保持 RuntimeBootstrap 的 WorldId。
- 随机结果、门状态、宝箱物品、家具破坏和 Boss 击败状态持久保存。
- 快照冻结布局和规则；显示图像仍从当前素材库查找。保留旧定义 Id，避免旧世界物件缺失。

## 碰撞、支撑与功能

- Collision：None、Box、Polygon、OneWay、Trigger，分别为无碰撞、矩形、多边形、单向、触发器。
- Polygon 点相对物件锚点，单位为格，至少三个点；随物件旋转翻转。
- Support：None、Floor、Wall、Ceiling；OnSupportLost 决定失去支撑时保留或销毁。
- Door 的 Interact 开关并切换碰撞；AlternateSprite 可显示打开图像。
- Chest 的 TakeAllItems 返回物品 ID，保存已取空状态；InitialItems 为固定物品，Loot/Weight/LootRolls 用于随机抽选。
- Furniture 的 Break 保存销毁；Destructible 决定是否可破坏。
- EnemySpawn/BossSpawn 配置角色 Prefab；接近可触发生成，阻止重复，普通敌人可冷却重生，Boss 击败后不再生成。
- 真实 AI、玩家交互和背包 UI 仍需连接项目游戏系统。

## 受控随机

- Probability：出现概率，1 表示总是出现。
- Choices：候选 DefinitionId 和 Weight；无候选时使用主 DefinitionId。
- GroupId：同组共享随机判定来源，关联出现/样式；应使用兼容参数。
- OffsetRange：确定性随机偏移范围，单位为格。
- 候选应具有兼容占地、Pivot、碰撞及支撑；校验会提示不兼容配置。固定格子主体不受槽位随机影响。

## 世界放置参数

- GridSpacing：候选间隔；Threshold：筛选阈值。
- Surface / SurfaceOffset：地表放置及偏移；UndergroundY：地下高度。
- Clearance：结构间隙；MinDistanceFromOrigin：距原点最小距离；MaxInstances：数量上限；Priority：预留顺序。
- AllowedBiomes：允许群系；AnchorX/Y 表示落点对应的模板位置。
- FoundationDepth：主体下补空最大深度；FoundationBlock：填充方块，已有地面保持原样。
- ClearPadding：主体外清空宽度，清除前景、墙与液体；地基区域优先补空。
- 地基、清空范围会进入快照和区块索引，支持跨区块。默认均为零，先预览再用于新世界。

## 验证入口

- 窗口“校验”检查身份、缺失定义、占地、碰撞、概率、候选兼容、越界及重叠。
- `Tools > RandomMap > Verify Structure Data` 执行数据、跨区块和存档断言。
- 打开预览进入 Play 后执行 `Verify Structure Play Mode` 检查功能物件、重载和出生状态。
- 查看 Console；存在 Error 时修复后重新验证。验证使用独立测试/预览存档命名空间。
