# 住民扩展

[龙宫三姐妹](ryugu_sisters/) 是当前随附的完整示例。涂山三姐妹属于[本体](../projects/starcity/data/residents/)。开局宿敌使用独立的 rival 声明，住民数量不会影响三套故事初始的分配。

每包一份 `mod.ers`。依次写 mod、set_name、set_enabled、set_bundle 四个字面量调用。目录名与 ID 一致。每位住民一份 `data/residents/*.erc`，每场对话一份 `scripts/scenes/*.erk`，立绘与初遇图放在 `art/scenes/<ID>.png`。住民配置需提供名称、立绘、家庭、角色职责、会话与大厅问候。多人初遇用 `welcome_` 开头的事件，实际说话人集合与当前出场成员集合匹配后才显示群聊。

立绘沿用 832 × 1216 透明 PNG，事件 CG 使用 1216 × 832。可用 [NAI 5 工具](../../tools/nai/README.md)预览提示词和检查图像。关联扩展怪兽后可在住民 ERC 中用 `set_full_portrait` 提供独立全身图，见[龙宫包](ryugu_sisters/README.md)。

[工作台](../../apps/workbench/README.md)可以检阅多个包。[游戏资源白名单](../../apps/game/Resources.targets)当前只收录龙宫包。关闭任一开关会停止运行时装载，白名单仍会复制这些文件。清单不执行代码，扩展不能覆盖现有脚本或注册任意系统。住民可以附带纪念卡、使用内建联动模板的三效果怪兽及自由预组。详见[龙宫卡面和声明](ryugu_sisters/README.md)。旧版工坊、剧情钩子、覆盖优先级、主题和任意外部效果脚本尚未迁入。

```powershell
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
```
