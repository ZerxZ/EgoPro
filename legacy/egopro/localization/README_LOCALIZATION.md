# 本地化与翻译模板

以下链接与命令以 EgoPro 源码仓库为基准。使用已导出的工作区时，可以直接按“原文与译文”示例添加语言文件，无需构建工具。

## 导出与校验

在仓库根目录执行。第一条仅检查项目，第二条另存模板，第三条单独检查一个 Mod。模板请放在语言包扫描目录外。

```powershell
dotnet run --project backend/EgoPro.TextCatalog -- .
dotnet run --project backend/EgoPro.TextCatalog -- . "$env:TEMP/egopro-$([guid]::NewGuid()).json"
dotnet run --project backend/EgoPro.TextCatalog -- mods/era_training
```

[文本目录工具](../backend/EgoPro.TextCatalog/Program.cs)按指定根目录的 `data/` 和 `localization/` 做独立扫描，不会合并项目与所有 Mod。传入新文件名时才输出 ParaTranz JSON 数组。工具按字面量检查常用接口调用，按**名称集合**比较原文与非空译文的命名占位符。已译数量仅统计与当前原文匹配的非空键。

| 退出码 | 含义 |
| --- | --- |
| 0 | 已完成检查，若指定模板路径则已写入 |
| 1 | 有配置诊断、常量键缺失或占位符不符，先处理报错再导出 |
| 2 | 参数数量、`data/` 目录或输出路径有误，模板不能覆盖已有文件 |

模板覆盖 `ui_text` 及 [SourceStrings](../backend/EgoPro.TextCatalog/SourceStrings.cs) 登记的角色、城市、房间、行动、主题、图鉴、商店、迷宫和星域字段。脚本运行时拼出的键、直接书写的剧本台词、外部卡库、旧存档日志和诊断消息需要单独处理。未填的译文可保留为空。

## 原文与译文

在 `data/text/shop/example.erc` 声明一个原文模板。

```text
ui_text("shop.example.receipt")
    set_text("{player} 购买了 {count} 包。")
```

对应的 `localization/en-US/shop.json` 可以使用扁平 JSON。

```json
{
  "shop.example.receipt": "{player} bought {count} packs."
}
```

命名参数用英文字母、数字和下划线，区分大小写，可变换顺序。只插值一遍，玩家名中的大括号或美元符号照常显示。未知参数保留在文本里，便于排查漏传字段。

- GDScript 使用 `BackendBridge.ui_text(key)` 或 `BackendBridge.format_ui_text(key, {"player": name, "count": n})`。
- 已有 EgoGui 页面使用 `ViewText.Get`、`ViewText.Format`。后端使用当前内容快照的 `UiText`、`FormatText`。
- 世界脚本使用 `Story.text("key")`。剧场选项键为 `vn.<事件 ID>.choice.<选项 ID>`，锁定原因追加 `.reason`。详见 [剧场指南](../docs/STORY_RUNTIME.md)。
- 角色名用 `chara.<id>.name`，房间说明用 `room.<id>.description`，主题名用 `ui.theme.<id>.name`，入口标题用 `ui.entry.<id>.label`。不要翻译或重命名存档 ID。

## 加载顺序和回退

语言文件放在项目或已启用 Mod 的 `localization/<locale>/` 下，如 `ja-JP/ui.po`。运行时[工作区扫描](../backend/EgoPro.Backend/EgoProWorkspaceLocator.cs)先读项目，再读启用的 Mod。每一层先读 ZIP，再读 JSON、PO、CSV 和 TSV 散文件。同一语种、同一键以后加载的有效条目为准。文本目录工具仅按单个目录内的路径排序，有重叠时还需确认运行时结果。

- [加载器](../backend/EgoPro.Backend/ExternalLocalizationManager.cs)接受扁平 JSON、`{"locale":"ja-JP","entries":{...}}` 结构和 ParaTranz 数组。ParaTranz 中的空 `translation` 会跳过。多语言 CSV 的首列为键，后续列写语言代码，见 [common.csv](common.csv)。
- ZIP 内建议保留语言子目录。单语包也可用 `manifest.json` 的 `locale` 指定默认语言。损坏的 ZIP 可能被跳过，检查实际加载语种和译文条数。
- [Godot 内置 Mod 导出插件](../addons/project_mods/plugin.gd)只收集白名单中的文件。若希望译文随内置 Mod 导出，请使用散文件。外部工作区仍可读取 ZIP。

[内容快照](../backend/EgoPro.Backend/Content/EraTextCatalog.cs)先查当前语言，再查同语种变体，然后采用 `.erc` 原文、调用处提供的实体默认值或键名。通用翻译接口 `Translate` 和旧 `tr` 调用另有英文与中文回退。使用带原文的内容接口可避免跨语种误回退。

切换语言后查看当前打开的界面，再打开一次同一分支。已生成的日志不会被追溯改写。桌面端支持文件监听，移动端按项目提供的手动重载入口刷新。检查项目和 Mod 的最终叠加效果时，用临时项目运行 [UI 回归](../docs/TESTING.md)。
