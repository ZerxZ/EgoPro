# EgoPro 美术风格与渲染技术规范：HD-2D + Voxel

> **核心视觉锚点**：**HD-2D（高清 2D 像素/立绘纸片人 + 电影级实时光影与景深） × Voxel（精细体素 3D 箱庭世界与立体决斗场）**，基于 **Godot 4.7.2 Forward+（D3D12）+ Jolt Physics + PhantomCamera3D** 构建。

---

## 1. 为什么选择 `HD-2D + Voxel`？

| 维度 | `HD-2D + Voxel` 在 EgoPro 中的价值 |
| :--- | :--- |
| **高辨识度美学** | 锐利干净的 3D 体素箱庭场景 + 温暖/戏剧化的现代 PBR 实时光影、体积雾与移轴景深（Tilt-Shift DoF）+ 鲜活的 2D 像素/立绘角色，兼顾怀旧 RPG 亲切感与次世代质感 |
| **三大场景态无缝统一** | 日常探索（体素箱庭）、口上剧情（实景体素景深虚化 + 高清 2D 差分立绘）、OCG 决斗（体素立体决斗场 + HD-2D 怪兽投影）共享同一套渲染管线与灯光系统，切态零割裂 |
| **社区 Mod 创作极低门槛** | 相比写实 3D 骨骼蒙皮，体素模型（MagicaVoxel `.vox` → `.glb`）与 2D 像素精灵/立绘（`.png`）制作门槛极低，天然契合 Era / YGOPro 社区二创与 Mod 扩展 |

---

## 2. 四大视觉支柱与 Godot 4.7 实现规范

### 2.1 体素世界与决斗场（Voxel 3D Environment）
- **建模与比例规范**：
  - 统一世界尺度：`1.0 Godot Unit = 1.0 米`，默认体素栅格精度为 **16 voxels / meter**（建筑与地形块）与 **32 voxels / meter**（精细桌面道具、卡店柜台、决斗盘细节）。
  - 资产来源：MagicaVoxel（`.vox`）导出优化网格（`.glb`，合并共面、顶点色或 1D Palette 贴图），静态大场景以 `GridMap` + `MeshLibrary` 模块化拼装，特色地标/互动家具以独立 `.tscn` 预制体摆放。
- **材质规范**：
  - 禁止模糊双线性过滤：调色板/体素像素纹理统一使用 **Nearest（`TEXTURE_FILTER_NEAREST`）**，开启适当粗糙度（Roughness `0.65–0.90`）与金属度分化（金属卡盘边框/玻璃橱窗/发光魔法纹路可加 Emission 自发光配合 Glow 辉光）。
  - 物理碰撞：依托 Godot 4.7 默认 **Jolt Physics**，地形与体素障碍物使用简洁 Box/Convex 碰撞体（禁止对高面数体素网格直接生成逐三角网格碰撞）。

### 2.2 HD-2D 角色与怪兽实体（2D Sprites in 3D Space）
- **探索角色（3D 箱庭行走态）**：
  - 使用 `CharacterBody3D` + `Sprite3D`（或 `AnimatedSprite3D`）：
    - `texture_filter = TEXTURE_FILTER_NEAREST`（保持像素锐利不糊）；
    - `shaded = true`（真实接收场景主光、点光源与环境光）；
    - `alpha_cut = ALPHA_CUT_DISCARD`（支持真实写入深度缓冲并正确投射/接收实时阴影，杜绝半透明排序穿帮）；
    - `billboard = BILLBOARD_DISABLED`（默认面向镜头微倾或 Y-Billboard 视场景而定，保证景深与阴影方向稳定）；
    - 可选附加 2D 法线贴图（Normal Map）与边缘补光 Shader，使纸片人在暗部与逆光下具备立体轮廓。
- **怪兽召唤投影（DuelStage HD-2D 实体化）**：
  - 决斗场格位上方通过 `Sprite3D` 呈现 **怪兽立体纸片/卡图投影**（支持攻击表示竖立 / 守备表示横置或半透明护盾特效、入场升起光柱粒子、破坏碎裂 Shader）。
- **剧情立绘舞台（CanvasLayer 2D 叠加层）**：
  - 触发 `.erk` 口上时，3D 体素箱庭作为**实时动态背景**（`PhantomCamera3D` 平滑推近角色并加大景深虚化），屏幕前方的 `CanvasLayer` 呈现高清 2D 差分立绘、对话框、富文本节奏标签（`[-]`/`[>]`/`[shake]`）与选项按钮。

### 2.3 电影级 HD-2D 摄影棚灯光与后处理（Forward+）
- **摄像机与运镜**：
  - 统一通过已安装的 **`addons/phantom_camera`**（`PhantomCamera3D` + `PhantomCameraHost`）管理全部镜头切换与缓动过渡（探索跟随镜头 ↔ 对话特写镜头 ↔ 决斗盘俯视/召唤特写镜头）。
  - 默认采用**长焦微俯视视角**（FOV `28°–36°`，俯角 `25°–35°`），强化微缩箱庭立体感与移轴效果。
- **景深与环境（`WorldEnvironment` + `CameraAttributesPractical`）**：
  - **移轴景深（Tilt-Shift DoF）**：开启 `dof_blur_near_enabled` 与 `dof_blur_far_enabled`，焦平面动态锚定当前主角、对话对象或决斗盘中心；
  - **光影与大气**：`DirectionalLight3D` 随 `WorldClock`（清晨 / 上午 / 午后 / 傍晚 / 深夜）平滑插值色温、太阳角度与阴影长度；搭配 `SSAO`、`Glow`（柔和辉光，点亮体素路灯/魔法阵/卡片稀有度闪光）、`Volumetric Fog`（轻量空气透视）与 `ACES` / `AgX` Tonemapping。

### 2.4 三大场景态视觉规划

| 场景态 | 3D Voxel 舞台层 | HD-2D / 2D 表现层 | 镜头表现（`PhantomCamera3D`） |
| :--- | :--- | :--- | :--- |
| **`EraWorldStage`**（日常探索） | 街道、卡店、学院、房间等 Voxel 3D 箱庭；昼夜光影与天气粒子 | 玩家与 NPC 的 2D 像素 `Sprite3D` 纸片人 + 头顶互动气泡 | 平滑跟随主角，进出建筑/切时段自然过渡 |
| **`EraDialogueStage`**（口上剧情） | 保持当前 Voxel 实景（实时光影、微风/雨雪粒子继续运行） | 叠加高清 2D 差分立绘舞台 + 富文本流 + `.erk` 选项浮层 | 镜头平滑推近并加深远景 DoF 虚化，突出前景人物 |
| **`DuelStage`**（OCG 决斗） | 3D Voxel 决斗场台座（双方怪兽/魔陷/额外/墓地/场地槽位 + 连锁光柱） | 格位上方 HD-2D 怪兽投影 + 扇形手牌 UI + Era 联动立绘切入浮窗 | 常规斜俯视棋盘，王牌召唤/连锁/直接攻击动态拉近特写 |

---

## 3. 前端渲染与资产目录约定（严格遵守前后端分离）

```text
res://frontend/
├── stages/
│   ├── era_world/        # Voxel 箱庭探索场景与角色控制器（仅表现 + 输入）
│   ├── era_dialogue/     # 高清 2D 差分立绘与富文本对话叠加层
│   ├── duel_arena/       # Voxel 3D 决斗盘 + HD-2D 怪兽投影 + 手牌/决策 UI
│   └── deck_shop/        # 卡组构筑与卡店 UI
├── camera/               # PhantomCamera3D 预设与景深锚点控制器
├── shaders/              # HD-2D 纸片人补光、体素发光、卡片闪膜、碎裂/转场 Shader
└── assets/
    ├── voxels/           # .glb 体素模块与 MeshLibrary（GridMap 套件）
    ├── sprites/          # 2D 像素行走精灵（Nearest 滤波）
    ├── portraits/        # 高清 2D 角色差分立绘
    └── vfx/              # 像素/体素风粒子贴图与音效
```

> **架构与 Mod 铁律**：
> 1. `res://frontend/` 中的全部 3D Voxel 场景、HD-2D `Sprite3D`、镜头与 Shader 均只负责**视觉表现与输入采集**，严禁持有权威游戏状态或编写 OCG/Era 数值逻辑；所有状态变更均通过 `BackendBridge`（C# Autoload）与纯 C# 后端交互。
> 2. **Mod 外部资产一等支持**：所有场景、体素模型、精灵、立绘与音频一律通过逻辑 Key 经由 VFS 覆盖层解析，支持运行时直接加载 `mods/<id>/assets/` 下的外部 `.glb`（`GLTFDocument`）、`.png`（`Image.load_from_file`）与 `.ogg` 音频，无需 Mod 打包 `.pck`（详见 [MOD_AND_EXTERNAL_SCRIPTS.md](MOD_AND_EXTERNAL_SCRIPTS.md)）。
