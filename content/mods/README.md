# 住民扩展

[龙宫三姐妹](ryugu_sisters/) 是当前随附的完整示例。涂山三姐妹属于[本体](../projects/starcity/data/residents/)。开局宿敌使用独立的 rival 声明，住民数量不会影响三套故事初始的分配。

每包一份 `mod.ers`。依次写 mod、set_name、set_enabled、set_bundle 四个字面量调用。目录名与 ID 一致。每位住民一份 `data/residents/*.erc`，每场对话一份 `scripts/scenes/*.erk`，立绘与初遇图放在 `art/scenes/<ID>.webp` 或同名 PNG。住民配置需提供名称、立绘、家庭、角色职责、会话 ID。大厅问候写在[个人会话](ryugu_sisters/scripts/scenes/talk_ryugu_aori.erk)的 `@TEXT greeting`，可选纪念卡题词用 `@TEXT inscription`。详情见[内容模块](../../modules/content/README.md)。多人初遇用 `welcome_` 开头的事件，实际说话人集合与当前出场成员集合匹配后才显示群聊。

会话和决斗口上写到最后一句即可。提前结束用大写 `@RETURN`。会话中用 `[-]` 等玩家点击，`[WAIT 0.3]` 等 0.3 秒，正文末尾加 `[>]` 自动继续。比如 `等等[-]我找到了。[>]` 只在「等等」后停一次。活动结束仍需手动确认。决斗口上只显示正文。`@TEXT` 按原文展示。通用登场、字幕和语音组件尚未接入。

住民还可带同名的决斗口上，例如 [龙宫青音](ryugu_sisters/scripts/duel/02_ryugu_aone.erk)。放在 `scripts/duel/`，须与同包 `data/residents/` 的 ERC 文件主名相同。只允许本人发言，不能替换 `default.erk`。事件与回退规则见[内容读取](../../modules/content/README.md)。

立绘优先使用 832 × 1216 透明 WebP。每种表情一张完整立绘，放在 `art/actors/<立绘ID>/default/<表情>.webp`。事件 CG 使用 1216 × 832。可用 [NAI 5 工具](../../tools/nai/README.md)预览提示词和检查图像。关联扩展怪兽后可在住民 ERC 中用 `set_full_portrait` 提供独立全身图，见[龙宫包](ryugu_sisters/README.md)。

可在扩展根目录添加 [`localization/ja.json`](ryugu_sisters/localization/ja.json)。用 `dotnet run --project apps/workbench -- --export-text ryugu_sisters` 导出本包原文，译文只允许引用本包的文件。见[语言资源](../localization/README.md)。

扩展卡片使用原始路径，例如 `data/cards/90001001.erc:card.c90001001.effects.3`。在工作台加 `--card 90001001 --locale ja --preview` 检查按原顺序显示的三条效果。

[工作台](../../apps/workbench/README.md)可以检阅多个包。[游戏资源白名单](../../apps/game/Resources.targets)当前只收录龙宫包。关闭任一开关会停止运行时装载，白名单仍会复制这些文件。清单不执行代码，扩展不能覆盖现有脚本或注册任意系统。住民可以附带纪念卡、使用内建联动模板的三效果怪兽及自由预组。详见[龙宫卡面和声明](ryugu_sisters/README.md)。可在 `data/themes/` 按[界面主题约定](../../modules/content/README.md#界面主题)追加预设。旧版工坊、剧情钩子、覆盖优先级和任意外部效果脚本尚未迁入。

```powershell
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
```
