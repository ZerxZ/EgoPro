<p align="center">
  <img src="assets/branding/egoaltersphere_logo_zh.png" alt="EgoAlterSphere 自我异界箱庭" width="460" />
</p>

# EgoPro · 自我异界箱庭

EgoPro 是一套卡牌决斗模拟器和 EraScript 项目启动器。仓库随附的星辉城示例把建档、选牌、立绘剧场、经营和决斗连在一起。可以直接试用示例、打开外部项目，或只体验卡组编辑与人机对战。

## 第一次运行

从源码启动需要 **Godot 4.7.2 .NET、.NET 10 SDK** 和两个同级仓库。保留下面的目录关系，项目引用和构建脚本依赖这些相对路径。

```text
工作目录/
├── EgoPro/         project.godot、EgoPro.csproj
├── EraScript/      src/EraScript、Runtime、Generators
└── YGOProSharp/    Server、WindBot、AgentBridge、NativeApi 和对应的原生库
```

[EraScript](https://github.com/ZerxZ/EraScript) 负责语言与运行时。[YGOProSharp](https://github.com/ZerxZ/YGOProSharp) 需要包含 `NativeApi.Edo`、`NativeApi.Kcg` 和目标系统的三套原生库。首次检出有子模块的版本时使用 `git clone --recurse-submodules`。升级前记录两个上游的提交，避免源码和原生库错配。

在 EgoPro 根目录运行以下命令。这里用 `godot` 代表 Godot .NET 可执行文件。

```powershell
dotnet build EgoPro.csproj
godot --path .
```

也可以在 Godot 项目管理器导入 [project.godot](project.godot)，构建 C# 后按 F5。入口为 [main.tscn](frontend/main/main.tscn)。发行版解压后运行随包程序即可，开发工具只在源码构建时需要。

## 选一种玩法

- **故事模式**。点大厅头像建立独立决斗者档案。可听完契约或直接选牌，另外两套预组由两位宿敌领取。也可以保留建档卡组。剧场按 `A` 打开行动总览，按 `G` 选互动对象，按 `M` 或 `P` 打开地图。参见[第一天、住家、经营与委托](docs/EGOALTERSPHERE_DESIGN.md)和[宿敌路线](docs/RIVAL_ART_AND_STORY.md)。
- **决斗与观战**。在备战页选牌和规则核心。默认使用传统 OCGCore，EDO OCG 与 KCG OCG 可直接选择，实验性的 EgoOCG 需要开发者模式。进入对局后按 `V` 切换 2D 和 3D。详见[核心差异与限制](docs/OCG_CORES.md)和[决斗、试手与卡组编辑](docs/DUEL_CONTROLS.md)。
- **创作与 Mod**。从工坊管理项目和扩展。可先试用默认关闭的[渡口开局](mods/harbor_opening/README.md)，再参考[伙伴活动](mods/era_training/README.md)与[角色 Mod](mods/ryugu_sisters/README.md)。测试请使用独立档案。

## 外部工程与数据

示例清单为 [egopro.project.json](egopro.project.json)。外部项目用 `scripts/` 保存规则与对话，`data/` 保存配置和原文，`localization/` 保存译文，`package/` 保存可选资源包，`mods/` 保存扩展。工作区一般使用自己的 `saves/`，切换前请核对工程路径与存档。

```powershell
# 已导出的 Windows 启动器
./EgoPro.exe --project "D:/MyStory"

# 从源码调试外部项目，关掉游戏后在当前终端清除设置
$env:EGOPRO_PROJECT_DIR = "D:/MyStory"
godot --path .
Remove-Item Env:EGOPRO_PROJECT_DIR
```

[工程定位器](backend/EgoPro.Backend/EgoProWorkspaceLocator.cs)优先读取宿主显式路径、命令行项目参数、环境变量，随后检查可执行文件旁的工程、Godot 工程和工作目录。外部卡库、卡片脚本与卡图属于独立数据源，使用设置中的素材目录或 `external_data/` 挂载。单独复制卡组文件不会附带这些数据。

## 开发与维护

| 我想做什么 | 从这里开始 |
|---|---|
| 让 AI 修改游戏或独立写 Mod | [项目开发 $egopro-dev](.agents/skills/egopro-dev/SKILL.md) · [创作与验证 $egopro-mod](.agents/skills/egopro-mod/SKILL.md) · [可运行的角色示例](.agents/skills/egopro-mod/assets/signal_post/) |
| 研究搭档或设计双打 | [《卡片力量》3、6、SP 对照与设计建议](docs/TAG_FORCE_DESIGN.md) · [决斗操作](docs/DUEL_CONTROLS.md) |
| 修改卡面或区分标题和正文 | [字体与排版](docs/UI_FONTS.md) · [卡面来源、署名与分发限制](docs/CARD_SKIN_CREDITS.md) |
| 修改数值、角色、卡组或委托 | [EraScript 内容架构](docs/ERASCRIPT_ARCHITECTURE.md) · [数据索引](data/README_DATA.txt) · [脚本入口](scripts/README_SCRIPTS.txt) |
| 修改开局、分支、口上和场景 | [故事运行时](docs/STORY_RUNTIME.md) · [涂山立绘记录](docs/TUSHAN_SISTERS_ART_AND_DESIGN.md) |
| 做翻译或主题 | [本地化与语言包](localization/README_LOCALIZATION.md) · [主题及入口](data/ui/README.md) |
| 维护组件和页面 | [EgoGui](egogui/README.md) · [产品设计约束](PRODUCT.md) |
| 验证构建、授权与发布 | [回归清单](docs/TESTING.md) · [发布指南](docs/CI_AND_RELEASE_GUIDE.md) · [第三方声明](THIRD_PARTY_NOTICES.md) |
| 开始贡献或了解重构 | [协作规范](AGENTS.md) · [重构路线与验收标准](docs/ROADMAP.md) |

本地构建包含用户指定的卡面包。目录、数量和使用边界见[来源核对](docs/CARD_SKIN_CREDITS.md)。其中有单机使用限制和待查来源，当前构建不能视为已获公开分发授权。

## 许可证

EgoPro 自有源码与随附说明使用 **GNU Affero General Public License 第 3 版或以后版本**（`AGPL-3.0-or-later`），与 [EDOPro 主项目](https://github.com/edo9300/edopro/blob/master/LICENSE) 的主许可证一致。参见[许可声明](LICENSE)与[完整条款](COPYING)。

本项目受高桥和希的漫画作品及相关卡牌游戏启发，与原作作者、Studio Dice、集英社、KONAMI 和 Project Ignis 无官方关联。第三方库、Spine Runtimes、外部项目与美术资源按各自条款处理。请仅加载有权使用的素材，发布前核对[随包声明和对应源码](THIRD_PARTY_NOTICES.md)。
