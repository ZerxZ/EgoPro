# EgoPro Mod 与外部脚本架构规范（零 `.pck` 门槛 + 零内置库沙箱）

> **核心原则**：Mod 与外部脚本不是后期外挂，而是 EgoPro 从 **M0 起的一等公民架构基石**。社区作者无需安装 Godot 编辑器或编译 C#，只需向 `mods/<mod_id>/` 放入纯文本脚本（`.erc` / `.erk` / `.ers`）、OCG 卡包（`.cdb` + `.lua`）与通用资产（`.glb` / `.png` / `.ogg`），即可即插即用地扩展角色、口上、剧情、玩法逻辑、卡牌、翻译与 **HD-2D + Voxel** 场景！
>
> **版权与 BYOD 合规声明**：EgoPro 本仓库与官方发行包**严格零科乐美（Konami）素材与材料**——不内置、不分发任何第三方受版权保护的 `cards.cdb`、官方卡片脚本、官方卡图、商标、角色或卡名。内置示例内容全部采用 100% 原创角色、原创体素/像素占位美术与原创演示卡号段（`90000001+`）；所有外部数据包均遵循 **BYOD（Bring Your Own Data）** 原则由用户自行在本地目录导入。

---

## 1. 外部工程标准 5 目录规范与 Mod 结构（支持热重载与 `.zip` 语言包）

EgoPro 本体是中立启动器 / 规则模拟器，所有具体游戏工程与 Mod 统一采用以下开放目录规范（支持 `FileSystemWatcher` 实时防抖热重载与 `F5` 手动热载）：

```text
MyExternalGame/
├── egopro.project.json          # 外部工程清单（Schema v2）
├── scripts/                     # 全部游戏 EraScript 脚本（.ers 通用逻辑 + .erk 口上事件）
│   ├── game_rules.ers
│   └── duel_events.erk
├── data/                        # 全部游戏静态数据（.erc / .json / monster_genders.json）
│   ├── characters.erc
│   └── monster_genders.json     # 怪兽性别覆写表（未列出默认全部无性别）
├── localization/                # 本地化目录（支持散文件 + .zip 语言压缩包，详情见 LOCALIZATION_GUIDE.md）
│   ├── common.csv               # 多语种矩阵（zh-CN / en-US / ja-JP）
│   ├── en-US/ui.json            # 英语 ParaTranz JSON 示例
│   ├── ja-JP/ui.po              # 日语 GNU Gettext .po 示例
│   └── ja-JP-pack.zip           # 免解压直读的 .zip 语言包
├── package/                     # 可选 Godot .pck 资源包（启动器按字母顺序自动 LoadResourcePack）
│   └── custom_theme.pck
└── mods/
    └── example_starlight_mod/   # 开放模组目录（后加载覆盖基础工程，同样支持热重载）
        ├── mod.json
        ├── scripts/             # .ers / .erk
        ├── data/                # .erc / .json / monster_genders.json
        ├── localization/        # 散文件或 .zip 翻译覆盖包
        └── package/             # 可选模组 .pck 资源包
```

### `mod.json` 最小契约
```json
{
  "id": "example.starlight_cafe",
  "name": "星光咖啡馆扩展包",
  "version": "1.0.0",
  "author": "Community",
  "kind": "content",
  "api_version": "1",
  "dependencies": [],
  "load_after": ["core"],
  "load_order": 100
}
```
- 支持 6 种清晰 Mod 形态（可组合）：`content`（综合包）、`character`（角色/口上）、`diy_cards`（DIY 卡包）、`voxel_scene`（体素地图/决斗场主题）、`asset_pack`（立绘/精灵/音频替换）、`language_pack`（独立翻译与字体包）。

---

## 2. 逻辑资产寻址与运行时外部资产加载（VFS Overlay）

为保证任何外部 Mod 无需依赖 Godot `res://` 编译期导入，EgoPro 实行 **逻辑 ID 寻址 + 优先级覆盖链（Overlay VFS）**：

- **覆盖优先级**：`core` < `mods`（按依赖拓扑 + `load_order` 升序） < `asset_pack` < `language_pack`。
- **绝对禁止硬编码 `res://` 路径**：存档、`.erc`、`.erk`、`.ers` 一律引用逻辑 Key（如 `voxel:cafe_counter`、`sprite:aria_walk`、`portrait:aria/smile`、`bgm:morning_bossa`），由 `AssetOverlayRegistry` 映射到最终磁盘绝对路径或内置 `res://` 兜底资源。
- **Godot 4.7 前端运行时直读管线（纯表现层，LRU 缓存管理）**：

| 外部资产类型 | 支持格式 | Godot 4.7 运行时加载方式 | 自动后处理规范 |
| :--- | :--- | :--- | :--- |
| **Voxel 3D 模型** | `.glb` / `.gltf` | `GLTFDocument` + `GLTFState.append_from_file()` | 强制材质 `TEXTURE_FILTER_NEAREST`；按包围盒或预设规则生成轻量 Jolt 碰撞体 |
| **HD-2D 像素精灵** | `.png` / `.webp` | `Image.load_from_file()` → `ImageTexture` | 绑定至 `Sprite3D`（`Nearest`、`shaded = true`、`ALPHA_CUT_DISCARD`） |
| **高清差分立绘 / 卡图** | `.png` / `.webp` / `.jpg` | `Image.load_from_file()`（后台线程解码 + 显存 LRU） | `Linear` 滤波，支持表情差分自动回退至 `normal` / 卡图兜底 |
| **外部音频（BGM/SE）** | `.ogg` / `.mp3` / `.wav` | `AudioStreamOggVorbis.load_from_file()` 等 | 按轨道分类缓存，支持循环点配置 |
| **数据驱动体素场景** | `.erc`（`location` / `duel_arena`） | 后端解析布局 JSON/DTO → 前端实例化体素模块与光源 | Mod 只需放 `.glb` + `.erc` 即可新增可探索箱庭与决斗场，无需手搓 `.tscn` |

> **关于 Godot `.pck`**：常规 Mod **不需要也不鼓励**打包 `.pck`（避免引擎小版本不兼容与任意 GDScript 注入风险）；仅在未来需要高级自定义 Shader/VFX 时作为独立“显式授权高阶视觉包”评估，且严禁在 `.pck` 中注入任意可执行脚本绕过沙箱。

---

## 3. 外部脚本执行、安全沙箱与共存机制

### 3.1 Era 外部脚本（`EraScript`：`.erc` / `.erk` / `.ers`）
- **分层编译管线**：`EraWorkspace` 自动将 `core` 与全部已启用 Mod 纳入统一工作台，按 **`.erc`（角色/素質/地点/道具）→ `.ers`（通用逻辑）→ `.erk`（`@` 统一指令口上）** 顺序拓扑编译，跨 Mod 共享白名单（Mod B 可安全引用 Mod A 注册的素質、角色与导出函数）。
- **绝对零标准库沙箱**：
  - 底层运行在 `EraScript` 零 Lua 内置库 VM（默认 `LuaCSharp`，可选 `NuLua` Lua 5.4 / Luau 等后端）；
  - 彻底屏蔽 `os` / `io` / `debug` / `package` / `string` / `table` / `math` / `dofile` / `loadfile` / `require` 及一切宿主机文件系统/网络权限；
  - 编译期 **`ERA223`** 强拦截自定义 `<T>` 泛型体操与 `setmetatable`/`getmetatable`/`rawget`/`rawset` 等底层元表反射操作，保证 Mod 代码直白可读且杜绝元表逃逸；
  - 启用 **`EraSandboxLimits`**（指令步数预算 + 单次执行超时熔断），防止写错 `while (true)` 的 Mod 卡死游戏主线程。
- **零冲突 Hook 扩展与覆盖**：
  - 多个 Mod 通过 `@TALK(PRIORITY: 250)` / `@DUEL("summon", PRIORITY: 300)` / `@EVENT(...)` 注册到同一 `EraHookRegistry`，按优先级排序执行；
  - 钩子返回 `true`（`@RETURN true`）即表示已接管演出并阻断低优先级默认口上，返回 `false` / 无返回则继续透传，**无需修改或覆盖基础游戏源码**。
- **可选静默提示配置**：Mod 开发者可通过 `.luarc.json`（`"diagnostics.disable": ["ERA401"]`）或 `EraDiagnosticOptions` 按需关闭非阻塞风格提示，而真实语法/语义/安全 `Error` 始终精确报错到具体 Mod 文件与行号。

### 3.2 OCG 外部卡牌脚本与 `.ypk` 卡包（`YGOProSharp` DIY 卡包）
- 通过 `YGOProSharp.Core.DiyPackageManager` 加载各 Mod 的 `diy/*.cdb`、`diy/script/c*.lua` 及 `.ypk` / `.zip` 扩展包（内置 `AuditArchiveEntries` / `AuditLuaScript` 拦截路径穿越、压缩炸弹与危险 Lua 调用，支持 `InspectYpkArchive` 预览、`ImportPackageFromYpk` 原子导入与 `CoreServer.ReloadAssets()` 无锁热重载），保持基础 `cards.cdb` **100% 只读**；
- 规则改写走合法 `ocgcore` DIY Lua，角色数值/口上/HD-2D 演出联动走 `EraDuelBridge` → `.erk`/`.ers` 钩子。

---

## 4. 故障隔离、存档安全与开发期热重载

1. **单 Mod 故障隔离（Fail-Soft）**：
   - 启动加载或热重载时，若某个 Mod 出现 `.erc`/`.erk`/`.ers` 编译错误、依赖缺失或运行期超限异常，引擎仅**隔离并禁用该 Mod**，同时在 Mod 管理器面板展示精确到 `mod_id + 文件 + 行号` 的诊断信息，**绝不导致游戏闪退**。
2. **存档与 Mod 解耦**：
   - SQLite `GameState` 仅保存语言无关、路径无关的逻辑 Key（角色 ID、卡号、素質 Key、已读口上 ID、自定义扩展键值）；卸载某 Mod 后读档自动安全降级/忽略缺失的扩展项，不坏档。
3. **开发期一键热重载**：
   - 修改外部 `mods/<id>/` 下的 `.erc` / `.erk` / `.ers`、ParaTranz 翻译文件、`.png` 立绘或 `.glb` 体素模型后，触发热重载即可在不重启游戏的前提下重新编译工作台、刷新 `AssetOverlayRegistry` 缓存并立即预览效果。
