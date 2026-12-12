# 装载与验收

## 挂载

- 使用桌面端 `--project <项目目录>` 或该进程的 `EGOPRO_PROJECT_DIR` 选择项目。显式项目路径优先。先看项目的 `egopro.project.json` 和 `mods_dir`，默认 Mod 清单位于 `mods/<文件夹名>/mod.json`，与 `data/`、`scripts/` 等子目录同级。Mod 根和项目根不同，不能直接把 Mod 当整个游戏来启动。
- 以 [signal_post/mod.json](../assets/signal_post/mod.json) 为清单样例。工坊支持 `content`、`character`、`story`、`diy_cards`、`asset_pack`、`language_pack` 类别。`api_version` 是字符串，`load_order` 是整数，`enabled` 是布尔值。扫描器可能给缺失或损坏的清单填默认值，先解析 JSON 并检查显示的 ID。
- `Studio/StudioManifestService.ScanMods` 跳过点号开头目录。工坊状态在 Mod 根目录上一层的 `mod_load_order.json`，按**文件夹名**匹配。`disabled_mod_folders` 先禁用，`ordered_mod_folders` 中其余项强制启用并按数组顺序先加载，剩余项遵循各自的 `enabled`，按 `load_order` 和目录名排序。`dependencies` 不会自动解决先后关系。保持用户已有排序，只在独立测试项目中自行设定顺序。
- `Content/EraGameContentRegistry` 依次读探测到的默认数据、工作区、各启用 Mod 的 `data/`。同一目录下递归按路径排序。同类型同 ID 的后续声明增量覆盖已提供的字段，`extends` 的父项要先出现。列表的替换、追加和移除取决于对应配置类型。项目和每个 Mod 的 `scripts/` 各自先枚举 `.ers` 再枚举 `.erk`，最终按玩法宿主的分派规则执行。译文分层先读 ZIP 后读散文件，后读的有效翻译覆盖同键。

## 隔离验证

[检查脚本](../scripts/check_mod.py) 需在 EgoPro 源码根目录调用。它在 `.external/` 新建临时目录，复制默认项目和待测包的配置、EraScript 及语言文件。只使用仓库已构建的 Debug 后端和 .NET 10 编译临时测试程序，不会加载 Mod 提供的程序集。前置构建命令和可运行示例见 [SKILL.md](../SKILL.md#验证交付)。

| 运行目标 | 实际检查范围 |
| --- | --- |
| 默认 | 对单个 Mod 设临时启用顺序，调用 `LoadFromWorkspace` 和 `ReloadExternalScripts` 检查合并诊断及脚本预载。输出数量包含默认项目。 |
| `--scene 场景ID` | 从 `content.DialogueScenes` 取指定场景，按其 `Script` 和 `Entry` 直接调用 `StartEventAsync`。路径须指向实际存在的 `mods/<文件夹名>/scripts/<相对路径>.erk`。按需重复 `--choice 选项ID`，选项缺失、锁定、未使用或脚本报错均失败。上限 128 步。 |
| `--scene npc.角色ID` | 在启动上述剧本前，额外调用 `SelectTargetNpcTyped` 选择新建默认世界初始房间内的角色，并检查目标已解锁。其他地图或剧情解锁角色请在对应阶段另测。 |
| `--locale en-US` | 输出该语言的台词、选项和锁定原因。说话人只输出 `SpeakerKey`，需在游戏内核对译名和界面显示。 |

上述检查跳过了 `DuelBackendService.ResolveDialogueScene` 的入口选择和回退。要确认真实入口可达，请在游戏中[单选目标并打开分支对话](content.md#角色与口上)，确认实际发言人、站位和选项。

预载和剧场测试会运行待测脚本，仅对用户认可的源码执行。该工作区只提供示例项目和一个包，不模拟多包依赖、媒体资源、原生卡效和所有玩法宿主。仅有翻译的包还应核对真实语言条目数。单包文本工具遇到仅由宿主提供的键或父项时，改用完整工作区验证，避免为了通过单包检查复制整份基础配置。

## 热重载与导出

1. 在独立工作区的工坊启用目标包，先走完整入口。桌面端按需开启 `hot_reload_enabled`，移动端手动重载。修改一个可见字段，核对 `project_hot_reloaded` 的 `success`、`reload_count` 和错误信息，再进入对应玩法验证。配置或前置脚本编译失败会保留先前快照，后续玩法的装载结果仍需实测。
2. 关掉该包并重载，确认新建测试档恢复默认入口。存档可能保留已有角色、位置和解锁状态。更换长剧情或卸载包前结束对话并另存，剧场断点依赖来源路径与脚本摘要。普通图片变更不触发监听，手动重载后重开面板。同路径已挂载 PCK 的替换需要重启检查。
3. 外置 ZIP 保持根目录直接含 `mod.json` 和内容子目录，或恰好一层 Mod 目录。不要附上存档、工坊排序、测试项目和用户卡库。内置 Godot 导出另查 `addons/project_mods/plugin.gd`，只收集 `res://mods/` 下标记 `bundle: true` 的清单及白名单内容。当前白名单不含符号链接、`.zip` 和 `.lua`，内置译文用散文件，需要 Lua 效果的包须验证外置分发路径。
