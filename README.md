# EgoPro · 自我异界箱庭

独立决斗者在星辉城接手楼下的卡店，楼上就是住家。重构保留原作的人物、世界和交互。当前可试玩标题、大厅、六位住民的会话、故事开局、卡组试手、对战 WindBot 与原生 AI 观战。店铺经营、完整居民日程、真人双打和地图等仍在迁移。

[工程目录](docs/ARCHITECTURE.md) · [逐项设计保留与差距](docs/DESIGN_CONTINUITY.md) · [后续路线](docs/ROADMAP.md) · [测试说明](docs/TESTING.md) · [产品原则](PRODUCT.md) · [NAI 5 制图工具](tools/nai/README.md)

## 打开工程

在 Rider 或 Visual Studio 打开 [EgoPro.slnx](EgoPro.slnx)。Godot 4.7.2 .NET 只需导入 [apps/game/project.godot](apps/game/project.godot)。首次启动前，从仓库根执行下方命令。准备 .NET 10 SDK、同级目录 `../EraScript` 与 `../YGOProSharp`，以及 YGOProSharp 提供的本机原生 OCGCore。

```powershell
dotnet build EgoPro.slnx -m:1
godot --path apps/game --headless --import
godot --path apps/game
```

这里的 `godot` 指 .NET 版控制台可执行文件。只改客户端可运行 `dotnet build apps/game/EgoPro.Game.csproj`。[资源构建](apps/game/Resources.targets)从仓库根的内容包和共享组件生成游戏资源。改完源内容先重建，再于编辑器中刷新或重开。大厅「热载」重新读取已生成的内容，不会直接编辑 PCK。

## 从大厅开始

- 天文台进入海边学院。默认涂山三姐妹同台。点击人物交谈，横滑换人，左侧「换人」可任选一到三人或整组切换到随附的[龙宫三姐妹](content/mods/ryugu_sisters/)。整组可进入初遇对话。
- 在「换人 → 纪念卡」切换「怪兽卡」，可在卡框、全身图、全身图带效果三种版式间轮换。浏览不改变当前同台成员。
- 「开始游戏」进入涂山契约、决斗者登记和《潮汐来信》。三选一后，林飒与白栞各拿一副剩余卡组。卡店代班和两次邀约可收集三条线索，跨日后仍可继续，再选择回信。
- 大厅「卡组」可选本体六套预组。启用龙宫包后可选第七套[龙宫三姐妹 · 同源之誓](content/mods/ryugu_sisters/data/free_decks/04_ryugu_oath.erc)。「编辑草稿」进入[卡组工坊](modules/decks/README.md)，左侧检视，中间组牌，右侧查卡。预组与卡池默认按怪兽、魔法、陷阱排列，小卡用加粗色框区分卡种。可按条件筛选、收藏、查关联卡、撤销、试手和交换 YDK／YDKE。「开局」直接带当前草稿试战，返回继续编辑。
- 工坊「保存」可选最多三张封面展示卡。合规的自组牌重启后仍可试手、自由决斗或给 AI 使用。未完成的配方在「配方」中继续编辑。退出游戏前请保存要留存的草稿。
- 「自由决斗」与 WindBot 单打。「AI 观战」可选单打或四席双打，逐席换人、换卡组，同一副牌可以重复选。横屏左上切换斜视或俯视，右下控制操作栏或观战播放。观战可点开公开卡片、暂停、变速、离场，结算后可原阵容再战或调整阵容。
- 工坊、试手、实战与观战默认用全身图展示可见卡片。大厅设置和试手页可切换[卡框版、全身图版和全身图带效果版](docs/CARD_FRAMES.md)，大厅设置还可切换「潮汐星盘」与「星轨」卡套，重启后保留所选样式。点按卡片预览可放大，详情栏保留完整效果文。用「星钢机神 · 双轨同调」试手可查看黎明裁决者的两段效果。用「Ego · 自我共鸣构筑」试手可查看星摆灵狐的双刻度和双轨巡隼的连接箭头。单打按队伍、卡号和效果序号标记本回合已确认的发动，同名副本尚未分开。「减少动态效果」会关闭卡背氛围光。
- 默认使用独立的 `user://profiles`，Windows 下在 `%APPDATA%/EgoPro-Next/profiles`。大厅偏好和个人档案分开保存。不读写归档版进度。

## 三个入口

| 目标 | 路径 | 用法 |
|---|---|---|
| 运行游戏 | [apps/game](apps/game/) | Godot 主场景 [entry.tscn](apps/game/bootstrap/entry.tscn) |
| 独立原生对战 | [apps/headless](apps/headless/README.md) | `dotnet run --project apps/headless -- --mode both --rounds 1` |
| 检阅住民、脚本与卡组 | [apps/workbench](apps/workbench/README.md) | `dotnet run --project apps/workbench -- --resident ryugu_aori --preview` |

[项目内容](content/projects/starcity/)和[扩展包](content/mods/)由 EraScript 声明。开发协作见 [AGENTS.md](AGENTS.md)，开发和内容技能见 [egopro-dev](.agents/skills/egopro-dev/SKILL.md) 和 [egopro-mod](.agents/skills/egopro-mod/SKILL.md)。[旧工程](legacy/README.md)保留改造前源码与原文档，仅用于核对设计。

本项目无内购，决斗学院是可选身份。自有代码和说明采用 [AGPL-3.0-or-later](LICENSE)，完整条款见 [COPYING](COPYING)。[第三方说明](THIRD_PARTY_NOTICES.md)单列引擎、依赖和素材的授权范围。仓库外部资料、个人档案和参考游戏不随新版打包。
