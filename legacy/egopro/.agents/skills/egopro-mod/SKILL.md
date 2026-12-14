---
name: egopro-mod
description: 为 EgoPro 创建、修改、排查和验证外置 Mod，包括人物与口上、开局与剧情、卡组、主题、行动及语言包。适用于工坊不识别模组、角色不出现、剧场不进分支、覆盖或重载未生效等问题。引擎和编辑器本体开发见 egopro-dev。
---

# EgoPro 模组创作

先找用户实际打开的工作区。以它的 `egopro.project.json` 和启用顺序为准。下文将项目根目录写作 `<项目>`，示例用默认目录名。代码路径相对 EgoPro 仓库，技能资源相对本文件。外置项目没有仓库时，仍可使用模板和工坊验证。

## 确认入口

1. 找到用户希望看到的变化和触发路径。先查目标工作区已有的声明、脚本、翻译和同名覆盖。新内容使用独立前缀，有意修改现有实体时保留原 ID，仅覆盖目标字段。维护现有 Mod 时保留其目录、存档键和分支 ID。
2. 在 `<项目>/<mods_dir>/<目录名>/mod.ers` 声明模组。新建时让目录名和清单 `id` 一致，使用小写字母、数字和下划线。保留作者选择的默认启用状态。普通外置包用 `set_bundle(false)`，显式要求随 Godot 导出时才改。工坊安装 ZIP 可能以清单 ID 重新命名目录。
3. 把配置和带键原文写入 Mod 的 `data/**/*.erc`，把宿主已调用的公式或钩子写入 `scripts/**/*.ers`，把台词和分支写入 `scripts/**/*.erk`。模组内部子目录名固定。用 UTF-8，语法分隔符使用半角。遇到语法或编译诊断时查项目的 `erascript` 技能，再核对当前宿主实际注册的接口。
   - `.erc` 仅用 Xmake 风格调用。剧场可用 `@CAST` 换人，用 `MIN_DP`、`MIN_STAMINA` 展示选项门槛。实际消费由世界操作核验，保留无门槛的退出分支。详见[剧场指令](../../../docs/STORY_RUNTIME.md)。
   - 核心内容保持[校外路线](../../../docs/OPEN_CIRCUIT.md)可用。学院限定支线不得成为公共技能、骑乘、开店和 WC 的唯一入口。季赛及车库仍属规划，避免调用尚未实现的接口。

## 选择最小改动

- **DIY 写卡**。阅读[卡片声明和导出](../../../docs/CARD_AUTHORING.md)。每张卡独立使用 `cards/*.ers`，用 CardForge 生成到新目录。卡片定义不要放在 `scripts/`，不要向本地参考卡库写入。

- **创建有剧情的角色**。可直接复制 [signal_post 整个目录](assets/signal_post/) 至新工作区的 `mods/signal_post/`，目标已存在时避免嵌套或覆盖。它在示例项目的星辉决斗大厅加入邮差知羽，含两条可选分支和中英文本，无外部图片依赖。改名时一并替换清单、文件名、角色与事件 ID、剧本路径、台词说话人和翻译键。迁往其他世界时换成该项目存在的房间和卡组。
- **写人物、开局、卡组、主题、行动或翻译**。按任务阅读[内容接口](references/content.md)对应小节。只有主题需求时，保留清单和主题声明即可，避免顺带添加模板人物。
- **排查加载、分发和热重载**。查[装载与验收](references/loading.md)。单独声明 `vn_scene`、`ui_entry` 或导出函数前，先找出谁会使用这个 ID。若宿主缺少入口，明确指出缺口。用户要扩展宿主时再转入 `egopro-dev`。

修改范围限于目标 Mod 和授权的测试工作区。保留用户的其他模组、排序、存档和原始卡库。脚本使用宿主提供的沙箱接口，禁止直接存取文件、数据库或调用系统命令。示例用原创数据和已获授权的素材，新增演示卡号从未占用的 `90000001+` 段选择。

## 验证交付

有源码时从仓库根执行。下列验证脚本使用 Python 3.9+、.NET 10 和现有 Debug 后端测试构建产物。产物缺失或源码更新时先执行 `dotnet build backend/EgoPro.Backend.Tests`。文本工具适用于带 `data/` 的模组，单独调用时只看该目录内原文和译文。

```powershell
$skill = ".agents/skills/egopro-mod"
$mod = "$skill/assets/signal_post"
dotnet run --project backend/EgoPro.TextCatalog -- $mod
python "$skill/scripts/check_mod.py" $mod --scene npc.signal_post_yu --choice send
python "$skill/scripts/check_mod.py" $mod --scene npc.signal_post_yu --choice keep --locale en-US
```

验证自己的包时把 `$mod`、场景和选项换成实际值。多个选择点依次重复 `--choice`。省略 `--scene` 检查挂载、合并配置和脚本预载。脚本只在 `.external/` 新建临时工作区，显式启用待测包，结束后清理。它能检验指定剧本的执行，无法替代在目标项目实测热重载、档案恢复、资源、主题画面或决斗。详细范围见[验证说明](references/loading.md#隔离验证)。

交付时给出 Mod 路径、依赖、启用方法、游戏内入口、验证结果和未验证内容。涉及老存档时说明是否需要新档、重新进入对话或重启。
