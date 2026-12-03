# EgoProMaker — 类 RPG Maker 可视化创作工作台架构设计

> **定位**：把 **EgoPro（eraOCG2 + YGOPro + HD-2D Voxel）** 打造成像 **RPG Maker** 一样低门槛、开箱即用的 **叙事 + 卡牌决斗 + HD-2D 箱庭创作工具（`EgoProMaker`）**。创作者无需碰 C# 编译或 Godot 底层细节，在统一可视化工作台里即可制作角色、口上事件、体素箱庭地图、DIY 卡牌与独立 Mod，并一键试玩与免 `.pck` 导出。

---

## 1. 设计理念：为什么以 Godot 4.7 EditorPlugin 作为 `EgoProMaker` 载体

| 对比维度 | 传统 RPG Maker | **EgoProMaker（Godot 4.7 插件 + EraScript/YGOProSharp 工具链）** |
| :--- | :--- | :--- |
| **编辑器形态** | 独立闭源编辑器（数据库 + 事件流 + 地图画笔） | **Godot 4.7 顶部独立主屏标签 `EgoProMaker`**（与 `2D / 3D / 脚本` 并列），底层直通 Forward+ 渲染与 3D 视口 |
| **数据与脚本** | JSON 数据库 + JS 插件 | **纯文本三态 EraScript（`.erc` 数据 / `.erk` 口上事件 / `.ers` 逻辑）+ OCGCore 卡牌脚本（`.lua`）**，天然 Git 友好、热重载、零 `.pck` |
| **核心玩法** | 回合制 RPG 战斗 | **真 OCGCore 1v1/2v2 立体决斗 + Era 好感养成 + Gal 差分立绘剧场** |
| **复用能力** | 封闭生态 | 直接复用上游 `EraScript.Studio` / `EraScript.Lsp` 与 `YGOProSharp` DIY 卡包审计体系，同时 **100% 保持零科乐美版权合规（BYOD 中立引擎）** |

---

## 2. 六大核心模块规划（RPG Maker 对应关系）

```mermaid
flowchart LR
    subgraph Maker["EgoProMaker（Godot 4.7 EditorPlugin 主屏工作台）"]
        DB["1. 数据库编辑器\n角色 / 素質 / 道具 / 卡组 (.erc)"]
        EV["2. 口上与事件流编辑器\n@TALK / @CHOICE / @IF / @DO (.erk)"]
        SC["3. EraScript & Lua 脚本中心\n高亮 / 大纲 / 模板 (.ers / .lua)"]
        MAP["4. HD-2D Voxel 箱庭与决斗场编辑器\n体素摆件 / 光照 / 相机预设"]
        CARD["5. DIY 卡牌工坊\n原创卡号 90000001+ / CDB + Lua + 卡图"]
        EXP["6. 一键试玩与零 .pck Mod 打包器\n校验 / 导出 mods/<id>/"]
    end

    DB --> Backend["纯 C# 后端\nEraScript 编译器 + YGOProSharp 规则核"]
    EV --> Backend
    SC --> Backend
    CARD --> Backend
    MAP --> Godot["Godot 4.7 Forward+ 预览与试玩"]
    EXP --> ModDir["开放目录 mods/<id>/ (零 .pck)"]
```

### 模块一：数据库编辑器（Database — `.erc`）
- 对应 RPG Maker 的「数据库（角色 / 职业 / 道具 / 状态 / 地图）」。
- 双向读写 `content/data/**/*.erc` 与 `mods/<id>/data/**/*.erc`：
  - **角色页（`chara`）**：名称、称号、立绘差分目录、默认卡组、初始属性（体力/气力/好感）、素質列表（`talent`）、绑定口上文件。
  - **地点页（`location`）**：关联 HD-2D Voxel 场景、是否允许触发决斗、BGM 与时间段光照预设。
  - **道具与素質页（`item` / `talent` / `flag`）**：表单化编辑，自动生成规范 `.erc` 源码，杜绝手写语法错误。

### 模块二：口上与事件流编辑器（Event & Kojo Editor — `.erk`）
- 对应 RPG Maker 的「事件指令列表」。
- 支持 **代码模式 ↔ 积木/指令流模式** 双向切换：
  - 可视化插入 `@TALK`（下拉选角色 + 实时预览差分表情立绘）、`@CHOICE`（分支选项 + 好感增减）、`@IF / @ELSE`、`@DO`、`@DUEL`（发起指定对手与卡组的立体决斗并分流胜负分支）。
  - 右侧符号大纲实时列出所有 `@EVENT` / `@KOJO` / `@CHOICE` 入口，点击即跳转。

### 模块三：EraScript & Lua 脚本中心（已落地的 Day-1 核心）
- 已实现于 [`addons/egopro_maker/`](file:///C:/RiderProject/EgoPro/addons/egopro_maker/egopro_maker_plugin.gd)：
  - 自动向 Godot `EditorSettings` (`docks/filesystem/textfile_extensions`) 注册 `ers,erc,erk,lua,ydk,conf`，让所有 EraScript 与 Lua 文件**直接显示在 Godot 文件系统面板**并可双击进入脚本页。
  - 注册两套原生 `EditorSyntaxHighlighter`：
    - [`EraScriptSyntaxHighlighter`](file:///C:/RiderProject/EgoPro/addons/egopro_maker/erascript_syntax_highlighter.gd)：高亮 `@TALK`/`@EVENT`/`@KOJO`/`@CHOICE` 指令、`.erc` 配置段关键字（`chara`/`talent`/`item`/`location`/`deck`）、现代 C#/TS/Jai 关键字、字符串、注释与函数调用。
    - [`LuaSyntaxHighlighter`](file:///C:/RiderProject/EgoPro/addons/egopro_maker/lua_syntax_highlighter.gd)：高亮 Lua 关键字、OCGCore 全局 API（`Duel`/`Card`/`Effect`/`Group`/`Auxiliary`）与 `EFFECT_*`/`LOCATION_*`/`EVENT_*`/`CATEGORY_*` 常量。
  - 提供顶部主屏 **`EgoProMaker`** 集成工作台（文件分类树 + 语法高亮速编器 + `Ctrl+S` 保存 + 事件/函数跳转大纲 + 4 类一键新建模板 + 一键启动决斗试玩）。

### 模块四：HD-2D Voxel 箱庭与决斗场编辑器
- 对应 RPG Maker 的「地图编辑器」。
- 基于 Godot 3D 视口 + `GridMap`/体素摆件资产库，提供：
  - 决斗场主题切换（琥珀咖啡馆 / 星辉遗迹 / 学院天台）；
  - 移轴景深（`PhantomCamera3D`）、暖冷色调方向光、HD-2D 角色站位点可视化拖拽；
  - 导出为纯数据 `.erc` 场景配置，Mod 无需重新打包 Godot `.pck`。

### 模块五：原创 DIY 卡牌工坊（Zero-Konami 合规）
- 表单编辑卡名、属性、种族、等级/阶级/Link、攻守与效果文本，强制校验原创卡号段 **`90000001+`**。
- 一键生成或同步 `c<id>.lua` 效果脚本模板、卡图占位图与 `.cdb` DIY 扩展包，支持在内置 `YGOProSharp` 沙箱中直接发起 AI 规则测试。

### 模块六：一键试玩、热重载与零 `.pck` Mod 发布
- **一键试玩**：直连 `DuelStage` 或指定 `@EVENT` 入口，跳过前置流程直接测试剧情/决斗联动。
- **发布校验**：自动执行 EraScript 编译校验（`ERA001–ERA303`）、沙箱禁用 API 扫描（禁止 `os`/`io`/`debug`）及版权红线扫描，输出标准 `mods/<mod_id>/` 目录即可分发给玩家。

---

## 3. Emuera 绿包直跑 + RPG Maker 独立制作器打包分发体系

为了同时兼顾 **Emuera 社区「解压即玩、脚本明文随时可改、拖入目录即启动」** 的自由度，以及 **RPG Maker「创作者免装底层引擎、内置运行时模板 3 秒一键导出成品包」** 的低门槛体验，EgoPro 采用 **「极薄引擎壳 + 外置明文工程目录」双发行形态**：

### 3.1 形态一：`EgoPro_Player_win64`（Emuera 风格绿色玩家包）

- `EgoPro.pck` **严格排除** `content/`、`mods/`、`external_data/`、`docs/`、`backend/`，只保留 Godot 引擎 UI/Shader/3D 棋盘壳子；
- 游戏脚本、角色数据、立绘与 Mod 全量外置为可读目录，玩家/Modder 改完 `.erk`/`.erc`/`.ers`/`.lua` 无需任何重新打包：

```text
MyEgoProGame/
├── EgoPro.exe                   # 通用引擎运行时（双击启动同级工程；支持拖入任意工程文件夹或 --project <dir>）
├── EgoPro.pck                   # 极薄引擎壳（零剧情/零口上/零版权素材）
├── data_EgoPro_windows_x86_64/  # .NET 10 托管程序集与 ocgcore.dll
├── egopro.project.json          # 工程清单（对标 game.rmmzproject：标题/版本/作者/入口口上/打包模式）
├── content/                     # 【明文外置】.erc 数据 / .erk 口上 / .ers 逻辑 / 原创 DIY .lua / 立绘
├── mods/                        # 【明文热插拔】玩家放入 mods/<id>/ 即生效，零 .pck
├── saves/                       # 【便携存档】类似 Emuera sav/，整包拷贝即可带走进度
├── external_data/               # 【BYOD 合规空壳】仅含 README_BYOD.txt，严禁内置第三方版权卡库
└── README_PLAYER.txt            # 自动生成的游玩与 Mod 说明
```

### 3.2 形态二：`EgoProMaker_win64`（RPG Maker 风格独立制作器）

- 创作者无需安装 Godot 编辑器或 .NET SDK，双击 `EgoProMaker.exe`（或对 `EgoPro.exe` 传入 `--maker`）即直接进入独立桌面工作台（[`standalone_maker.tscn`](file:///C:/RiderProject/EgoPro/frontend/maker/standalone_maker.tscn)）：

```text
EgoProMaker_win64/
├── EgoProMaker.exe              # 独立桌面制作器（免装 Godot！支持打开任意外部工程文件夹）
├── EgoProMaker.pck
├── data_EgoPro_windows_x86_64/
├── templates/
│   └── windows_x64/             # 预置的 EgoPro Player 运行时模板（供「📦 打包发布游戏」秒速复制）
├── egopro.project.json          # 默认起步示例工程清单
└── content/                     # 100% 原创起步示范脚本（.erc / .erk / .ers / .lua）
```

- **一键部署流程**：创作者点击顶部 **`📦 打包发布游戏 (Emuera/RPGMaker)`**，由纯 C# [`GameDeployService`](file:///C:/RiderProject/EgoPro/backend/EgoPro.Backend/GameDeployService.cs) 执行：
  1. 将 `templates/windows_x64/EgoPro.exe` + `EgoPro.pck` 自动重命名为创作者指定的 `<GameName>.exe` + `<GameName>.pck` 并复制托管运行时；
  2. 将当前工程的 `content/` 与 `mods/` 明文外置输出（同时内置版权合规过滤器，自动拦截 `cards.cdb`、`*.ypk`、`pics/`、`.import`、`.uid`）；
  3. 写入更新后的 `egopro.project.json`、`saves/`、`external_data/README_BYOD.txt` 与 `README_PLAYER.txt`，全程 3 秒完成且不依赖 Godot Export Templates。

### 3.3 一键构建双发行包（仓库开发侧）

- 导出预设已配置于 [`export_presets.cfg`](file:///C:/RiderProject/EgoPro/export_presets.cfg)（Preset 0 为 `EgoPro Player`，Preset 1 为 `EgoProMaker`）；
- 一键构建脚本位于 [`tools/build_release.ps1`](file:///C:/RiderProject/EgoPro/tools/build_release.ps1)，运行后自动产出 `dist/EgoPro_Player_win64/` 与 `dist/EgoProMaker_win64/`。

---

## 4. 分阶段演进路线

| 阶段 | 里程碑 | 核心交付物 | 状态 |
| :--- | :--- | :--- | :--- |
| **Phase 1（当前）** | **基础工作台、脚本支持与 Emuera/RPGMaker 双打包** | `.gdignore` 净化、`ers/erc/erk/lua` 文件显示与双语法高亮、`EgoProMaker` 插件 + 独立桌面版 `standalone_maker.tscn`、`EgoProWorkspaceLocator` + `GameDeployService` + `export_presets.cfg` + `tools/build_release.ps1` | **已完成** |
| **Phase 2** | **可视化数据库与口上表单** | `.erc` 角色/地点表单编辑器 + `.erk` `@TALK` 立绘实时预览 + 接入 `EraScript.Cli` 编译报错面板 | 规划中 |
| **Phase 3** | **DIY 卡牌工坊与事件积木流** | 表单生成 `.cdb` + `.lua` + 原创卡组 `.ydk` 编辑器 + `@CHOICE`/`@DUEL` 节点连线视图 | 规划中 |
| **Phase 4** | **Voxel 箱庭地图画笔与 Mod 导出器** | 决斗场/咖啡馆体素布景可视化编辑 + 可选 `.erabundle` 编译发布 | 规划中 |
