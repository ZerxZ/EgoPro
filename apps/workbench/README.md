# 作者工作台 · 内容检阅

这是独立的 .NET 10 只读命令行工具。可以从角色找到有其台词的活动、回信和剧情，再逐句预览。活动的标题、描述提供地点线索。正式地图关联、角色拖放和可视化编辑器仍在设计。

在仓库根执行以下命令。

```powershell
dotnet run --project apps/workbench
dotnet run --project apps/workbench -- --rival hayate
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
dotnet run --project apps/workbench -- --resident tushan_qingzhi --scene welcome_tushan --preview
dotnet run --project apps/workbench -- --rival hayate --activity shop --preview
dotnet run --project apps/workbench -- --scene intro --preview
dotnet run --project apps/workbench -- --reply sail --preview
dotnet run --project apps/workbench -- --project ./content/projects/starcity
dotnet test tests/EgoPro.Workbench.Tests/EgoPro.Workbench.Tests.csproj
```

默认检阅[星辉城示例](../../content/projects/starcity/)，同时加载 [content/mods](../../content/mods/) 下清单启用且允许随包发布的住民 Mod。外部项目可用 `--project 目录`。只有额外指定 `--mods 目录` 才会引入扩展。该参数指向各 Mod 文件夹的父目录。

`--rival` 查询两位宿敌，`--resident` 查询住民所在家族、职业、立绘、个人会话及有其台词的所有场景。加 `--preview` 后还会显示大厅问候。筛选值是区分大小写的稳定 ID。多个筛选项取交集，预览保留对话双方的全部台词，`{name}` 等占位符按原样显示。输出中的序号是台词顺序。

`--resident ryugu_aone --preview` 同时列出[个人口上](../../content/mods/ryugu_sisters/scripts/duel/02_ryugu_aone.erk)的抽卡阶段、发动和连锁候选。预览包含通用回退，个人口上不占用剧情列表。

未筛选时列出全部预组 ID，分别显示故事初始与自由追加。星辉城的三套初始参与宿敌发牌，三套自由追加仅供自由使用。进入[原生对局](../headless/README.md)时可用 `--start` 指定其中一副。

检阅先验证全包，再筛选。复用 [PackReader](../../modules/content/PackReader.cs) 的配置、发牌脚本和对话沙箱，以及 [CardBook](../../modules/cards/) 的卡号与配方校验。编译诊断按源文件显示。重复卡号会列出两个文件。针对每个卡号、宿敌和住民的立绘 ID，按精确大小写检查 `art/cards/<卡号>.png` 与 `art/scenes/<立绘ID>.png` 的文件名、PNG 文件头和尺寸。实际纹理解码及 Lua 效果结算仍需运行游戏验证。

工具不启动 Godot，不读取档案，不写入内容包。退出码 0 表示成功，1 表示工程问题或筛选无匹配，2 表示命令参数错误。
