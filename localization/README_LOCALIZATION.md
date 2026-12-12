# 本地化与翻译模板

## 导出与校验

在仓库根目录执行下列命令。第二个参数是新文件路径。工具拒绝覆盖已存在的文件。模板请放在语言包扫描目录之外。

```powershell
dotnet run --project backend/EgoPro.TextCatalog -- .
dotnet run --project backend/EgoPro.TextCatalog -- . "$env:TEMP/egopro-strings.json"
```

工具读取指定根目录下的 `data/`、`localization/`，通过实际的 EraScript 配置解析器导出 ParaTranz JSON 数组。同时检查常量键调用及已有翻译的命名占位符。可以把项目路径换成一个拥有独立 `data/` 的 Mod 目录来单独处理它。工具按目录独立扫描，不自动把其他 Mod 合并进模板。输出的已译数量只统计与当前导出原文匹配的键。

模板覆盖 `ui_text` 及工具登记的角色、城市、房间、行动、主题、图鉴、商店、迷宫和星域字段。脚本运行时拼出的键、直接书写的剧本台词、外部卡库、旧存档日志和诊断消息需要单独处理。未填的译文可保留为空。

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

语言文件放在项目或已启用 Mod 的 `localization/<locale>/` 下，后加载的同语言同键覆盖前值。支持扁平 JSON、ParaTranz JSON、GNU PO、CSV、TSV 和 ZIP。优先使用明确的语言目录，如 `ja-JP/ui.po`。ZIP 内也保留语言子目录。多语言表格见 [common.csv](common.csv)。

内容快照先查当前语言，再查同语种变体，然后采用 `.erc` 原文、调用处提供的实体默认值或键名。通用翻译接口 `Translate` 和旧 `tr` 调用另有英文与中文回退。使用带原文的内容接口可避免跨语种误回退。

切换语言后查看当前打开的界面，再打开一次同一分支。已生成的日志不会被追溯改写。桌面端支持文件监听，移动端按项目提供的手动重载入口刷新。检查项目和 Mod 的最终叠加效果时，用临时项目运行 [UI 回归](../docs/TESTING.md)。
