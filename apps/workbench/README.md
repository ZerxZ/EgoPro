# 作者工作台 · 内容检阅

这是独立的 .NET 10 只读命令行工具。可以从角色找到有其台词的活动、回信和剧情，再逐句预览。活动的标题、描述提供地点线索。正式地图关联、角色拖放和可视化编辑器仍在设计。

## 编辑器配置目录

在 VS Code 使用 EraScript 0.4.7 或更高版本打开仓库或 `content` 目录。进入[教学卡包](../../content/projects/starcity/data/boosters/starter_pack.erc)，悬停 `set_cover` 查看卡号类型和封面规则，在块内按 `Ctrl+Space` 查看可用字段。打开的目录需包含 [erascript.schema.json](../../content/erascript.schema.json)。只打开 `projects/starcity` 会使编辑器看不到上级目录。

工作台从 [PackSchema](../../modules/content/Schema/PackSchema.cs) 和 [CardData](../../modules/cards/CardData.cs) 读取同一批生成描述符。添加或修改 C# 绑定后，从仓库根执行以下 PowerShell 命令。`--export-schema` 只向标准输出写 JSON，不加载游戏、存档或待编辑的内容包。

```powershell
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
dotnet build apps/workbench -m:1
if ($LASTEXITCODE) { throw "工作台构建失败" }
$json = (dotnet run --no-build --project apps/workbench -- --export-schema) -join [Environment]::NewLine
if ($LASTEXITCODE -or !($json | ConvertFrom-Json).blocks) { throw "配置目录导出失败" }
Set-Content -LiteralPath content/erascript.schema.json -Value $json -Encoding UTF8
```

将目录随绑定一起提交。[同步测试](../../tests/EgoPro.Workbench.Tests/SchemaTests.cs)核对文件和工作台输出。编辑器检查参数类型，跨卡池重复、封面归属和概率总和仍由工作台加载内容时检查。

## 检阅和预览

在仓库根执行以下命令。

```powershell
dotnet run --project apps/workbench
dotnet run --project apps/workbench -- --rival hayate
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
dotnet run --project apps/workbench -- --resident tushan_qingzhi --scene welcome_tushan --preview
dotnet run --project apps/workbench -- --rival hayate --activity shop --preview
dotnet run --project apps/workbench -- --scene intro --preview
dotnet run --project apps/workbench -- --locale ja-JP --scene intro --preview
dotnet run --project apps/workbench -- --locale ja-JP --card 90000301 --preview
dotnet run --project apps/workbench -- --locale ja --card 90001001 --preview
dotnet run --project apps/workbench -- --export-text '@base'
dotnet run --project apps/workbench -- --export-text ryugu_sisters
dotnet run --project apps/workbench -- --reply sail --preview
dotnet run --project apps/workbench -- --project ./content/projects/starcity
dotnet test tests/EgoPro.Workbench.Tests/EgoPro.Workbench.Tests.csproj
```

默认检阅[星辉城示例](../../content/projects/starcity/)，同时加载 [content/mods](../../content/mods/) 下清单启用且允许随包发布的住民 Mod。外部项目可用 `--project 目录`。只有额外指定 `--mods 目录` 才会引入扩展。该参数指向各 Mod 文件夹的父目录。

`--locale` 按指定语言检阅，未指定时显示原文。检阅会检查所有已启用包内的译文。`--export-text` 只接受 `--project`、`--mods` 路径选项，按项目或 Mod 单独向标准输出写入原文 JSON。导出跳过已有译文，可以在原文变更后重新生成模板。详见[译文包与键](../../content/localization/README.md)。

原文变化后，按包重新导出模板。用 `ers i18n diff` 查看变化，`ers i18n sync` 生成待复核的新表。参见[增量更新与复核](../../content/localization/README.md#增量更新与复核)。

`--card 卡号` 按正整数卡号显示名称和印刷编号，加 `--preview` 可查看按效果顺序拼合的完整卡文。允许搭配项目路径、扩展目录和语言选项。卡号检阅与场景筛选分开执行。`--activity shop --locale ja --preview` 可查看译后的活动说明和台词署名。

`--rival` 查询两位宿敌，`--resident` 查询住民所在家族、职业、立绘、个人会话及有其台词的所有场景。加 `--preview` 后还会显示大厅问候。筛选值是区分大小写的稳定 ID。多个筛选项取交集，预览保留对话双方的全部台词，`{name}` 等占位符按原样显示。输出中的序号是台词顺序。

`--resident ryugu_aone --preview` 同时列出[个人口上](../../content/mods/ryugu_sisters/scripts/duel/02_ryugu_aone.erk)的抽卡阶段、发动和连锁候选。预览包含通用回退，个人口上不占用剧情列表。

未筛选时列出全部预组 ID，分别显示故事初始与自由追加。星辉城的三套初始参与宿敌发牌，三套自由追加仅供自由使用。进入[原生对局](../headless/README.md)时可用 `--start` 指定其中一副。

检阅先验证全包，再筛选。复用 [PackReader](../../modules/content/PackReader.cs) 的配置、发牌脚本和对话沙箱，以及 [CardBook](../../modules/cards/) 的卡号与配方校验。编译诊断按源文件显示。重复卡号会列出两个文件。针对每个卡号、宿敌和住民的立绘 ID，按精确大小写检查 `art/cards/<卡号>.png` 和 `art/scenes/<立绘ID>.webp` 等资源。立绘和场景兼容同名 PNG。工作台检查 PNG 或静态 WebP 的文件头和尺寸，并核对外观、表情与语言变体的包归属。实际纹理解码及 Lua 效果结算仍需运行游戏验证。

工具不启动 Godot，不读取档案，不写入内容包。退出码 0 表示成功，1 表示工程问题或筛选无匹配，2 表示命令参数错误。
