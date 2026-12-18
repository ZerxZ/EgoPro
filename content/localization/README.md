# 语言资源与译文约定

## 已接入的剧情资源

剧本保留逻辑键。Godot 桥接层使用当前语言逐级回退到父标签、`zh` 和通用目录。目录标签写成小写，分段用连字符。配音限定在剧本所属包，图片限定在通用基础图所属包。

| 资源 | 日语目录示例 | 通用资源 |
|---|---|---|
| 声音 | `audio/voices/ja/intro/intro.wind.ogg` | `audio/voices/intro/intro.wind.ogg` |
| 背景 | `art/locales/ja/scenes/harbor.png` | `art/scenes/harbor.png` |
| 立绘 | `art/locales/ja/actors/hayate/coat/smile.webp` | `art/actors/hayate/coat/smile.webp` |

每个语言目录内先选静态 WebP，再选同名 PNG。非默认外观需要同包通用 `normal.webp` 或 `normal.png`。阅读进度只记录逻辑状态。详见[内容模块](../../modules/content/README.md)。

## 制作文本译文包

译文放在各自内容包根目录的 `localization/<语言>.json`。这个目录只存说明。[星辉城日语示例](../projects/starcity/localization/ja.json)覆盖标题、开场、通用抽卡口上、宿敌、活动和部分卡文，[龙宫日语示例](../mods/ryugu_sisters/localization/ja.json)覆盖三位住民的资料、问候、初遇及关联怪兽卡。两份都是部分译文。

在 EgoPro 根目录运行[工作台](../../apps/workbench/README.md)。导出命令向标准输出写入按键排序的 ParaTranz JSON 数组。先把模板保存在包外，填写后再把需要的词条保存为 UTF-8 的 `ja.json` 或 `ja-jp.json`。在 Windows PowerShell 中可用下面的写法避免重定向生成 UTF-16 文件。

```powershell
dotnet build apps/workbench
$template = dotnet run --no-build --project apps/workbench -- --export-text '@base'
if ($LASTEXITCODE -eq 0) {
    [IO.File]::WriteAllLines((Join-Path $PWD 'starcity-template.json'), [string[]]$template, [Text.UTF8Encoding]::new($false))
}
dotnet run --no-build --project apps/workbench -- --export-text ryugu_sisters
dotnet run --no-build --project apps/workbench -- --locale ja-JP --scene intro --preview
dotnet run --no-build --project apps/workbench -- --locale ja --resident ryugu_aori --preview
```

每条保留导出的 `key` 和 `original`，只改 `translation`。可以省略未翻译的条目。文件名用小写和连字符。项目与 Mod 各自只翻译本包拥有的源码。

```json
[
  {
    "key": "data/text/ui.erc:text.title.story",
    "original": "潮汐来信",
    "translation": "潮風の便り"
  }
]
```

## 词条与演出

| 来源 | 示例键 |
|---|---|
| [界面标签](../projects/starcity/data/text/ui.erc) | `data/text/ui.erc:text.title.story` |
| [跨场景文案](../projects/starcity/scripts/text/lobby.erk) | `scripts/text/lobby.erk:text.title.line` |
| [场景内具名文本](../projects/starcity/scripts/scenes/reply_wait.erk) | `scripts/scenes/reply_wait.erk:text.reply` |
| [剧情的第一段可见文字](../projects/starcity/scripts/scenes/intro.erk) | `scripts/scenes/intro.erk:line.937DC0AAF733BBFE.1` |
| [Mod 合说](../mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk) | `scripts/scenes/welcome_ryugu.erk:line.welcome.chorus.1` |
| [决斗短句](../projects/starcity/scripts/duel/default.erk) | `scripts/duel/default.erk:duel.draw.B1873D0C9C885C28` |

- 剧情先按原剧本执行，再提取每句中的可见文字，从 1 起编号。每段保留原来的 `{name}` 等占位符和换行。动作、镜头、配音、等待和跳转由原剧本控制。决斗口上每句限 1–48 个字符，不能换行。
- 建议给需长期维护的台词写稳定的 `[ID: welcome.chorus]`。没有 ID 时用原始台词计划的摘要。同一个 ID 经片段多次展开时可带摘要后缀。使用工作台导出的完整键，避免手算编号和摘要。
- `{#reply}` 这类本地引用已在原文中展开。按钮从 `text.reply` 读取，包含该短语的整句另有 `line.*` 词条。两处分别翻译，句子可以调整语序。合说行的 `AS` 自定义署名可单独翻译，例如 `line.welcome.chorus.speaker`。没有 `AS` 时直接使用译后的角色名。

## 角色、活动和卡片

工作台导出每个项目和 Mod 自己的相对路径。即使扩展在游戏里挂载到了 `data/cards/mods/ryugu_sisters/`，译文仍按包内原始路径查找。

| 可翻译内容 | 示例键 |
|---|---|
| 宿敌姓名 | `data/rivals/01_hayate.erc:rival.hayate.name` |
| 住民姓名、家族、职业 | `data/residents/01_ryugu_aori.erc:resident.ryugu_aori.role` |
| 活动标题、说明 | `data/activities/03_shop.erc:activity.shop.description` |
| 本体卡名 | `data/cards/astral_mecha/90000301.erc:card.c90000301.name` |
| 扩展卡的第三条效果 | `data/cards/90001001.erc:card.c90001001.effects.3` |

- 发言者、回看和大厅显示译名。剧本读取原名，选择角色仍传角色 ID。家族分组使用原始分组值，部分翻译或重名不会改变初始阵容。
- 活动只翻译标题和说明。场景 ID 与 DP 变动取自原配置。
- 卡片可翻译名称、素材、限制、各条效果、条件、处理和灵摆效果。效果从 1 起编号，前缀 `①：` 等由卡片模块生成。`{requirement}`、`{resolution}` 必须保留。纯模板可省略，让原模板组合已翻译的条件和处理。卡号、效果索引、能力、数值、印刷编号、署名和 Lua 不参与翻译。外部客户端卡库沿用自身文本。

```powershell
dotnet run --project apps/workbench -- --activity shop --locale ja --preview
dotnet run --project apps/workbench -- --card 90000301 --locale ja-JP --preview
dotnet run --project apps/workbench -- --card 90001001 --locale ja --preview
```

## 增量更新与复核

在 EgoPro 根目录按上面的步骤重新导出 `starcity-template.json`。下列 PowerShell 命令调用同级 EraScript 仓库的 CLI。复核报告放在 `build/`，防止工作台把它当作语言包读取。

```powershell
$cli = "../EraScript/src/EraScript.Cli"
$source = "starcity-template.json"
$pack = "content/projects/starcity/localization/ja.json"
dotnet run --project $cli -- i18n status $source $pack
dotnet run --project $cli -- i18n diff $source $pack --json
dotnet run --project $cli -- i18n check $source $pack --allow-missing
dotnet run --project $cli -- i18n sync $source $pack --out build/ja.json --review build/ja.review.json
```

`added` 表示旧包中没有这个键，部分译文包会有很多此类条目。`changed` 表示键相同但原文已更新。`invalid` 表示译文的占位符或标签不符。`removed` 表示旧键已经移除。同步后只有原文相同且校验通过的译文会进入新表。其他有效键的译文留空，运行时继续按语言回退。

查看报告里的 `previous.translation` 与 `source.original`，确认适用后再填入新表。未写稳定 ID 的台词修改后可能同时出现旧键移除和新键加入。按原文比对，不要盲目复用旧译。完整发布时对新表运行不带 `--allow-missing` 的 `check`，随后通过工作台复验场景、卡片和扩展。龙宫包要用 `--export-text ryugu_sisters` 的独立模板和本包的 `ja.json` 重复以上步骤。

## 预览、装包与排错

工作台正常检阅时校验所有已启用包中的语言文件。不传 `--locale` 显示原文。导出只编译源码，旧译文损坏时仍可重新取得原文模板。遇到过期原文或未知键，先重新导出所属包，对照新原文复核译文。重复键、跨包引用、占位符不符和新增演出标签会被拒绝。

修改后重新构建游戏。启动或重载内容时，[资源桥](../../apps/game/bridge/PackFiles.cs)按 Godot 当前语言读取文件。以 `ja_JP` 为例，逐条查找 `ja-jp.json`、`ja.json`、`zh.json`，缺项或空译文回到原文。无关语言的文件不会影响本次启动。所选语言链中的无效文件会使加载失败，重载失败保留旧快照。仅更换译文不会改变阅读版本，续读仍停在原来的句子和节拍。

[内容测试](../../tests/EgoPro.Content.Tests/StoryLanguageTests.cs)、[工作台测试](../../tests/EgoPro.Workbench.Tests/LanguageReviewTests.cs)和[续读测试](../../tests/EgoPro.Journey.Tests/ReadingLanguageTests.cs)分别验证归属、导出预览与书签。运行[无界面验证](../../docs/TESTING.md)检查生成目录内的实际译文。
