# 剧场委托

在剧场按 `A`，打开「委托板」。选中委托后先看人物、地点、步骤和 DP，再按「接受委托」。同一人可以同时参与几项不同的委托。

| 委托 | 接取后的行动顺序 |
|---|---|
| 街区采访 | 与目标对话一次。多人群聊要把对方勾进名单 |
| 约一场练习赛 | 先对话，再向同一人发起一场剧场决斗 |
| 赛后复盘 | 先与目标完成决斗，再见面聊一次 |

要指定对象，先在剧场选中同室角色。未选人时优先推荐同室角色，空房间则推荐有已知位置的角色。接单后，「选中角色」或「前往见面」会沿用地图的移动与耗时规则，并切换为该角色的单人互动。人物换房间后可以重新定位。

决斗以剧场的实际对手为准，胜负不限。仅打开决斗菜单、未打出回合、对战店内顾客、处理突发事件或作为双打搭档均不推进对手目标。每次行动在每个匹配的委托上最多前进一步。

按顺序完成后，从委托板领取报酬。每项委托每个游戏日只能领取一次，隔天重新开放。进行中和待领取的委托会跨日保留。中途放弃会清空该项的当前进度。世界存档保存委托状态，卡店保存 DP。

## 用 EraScript 添加委托

1. 在项目或 Mod 的 `data/` 下创建 `.erc`，使用独立且长期稳定的 `ui_entry` ID。委托使用 `commission` 类型。步骤用 `+` 连接 `talk` 和 `duel`，区分大小写，长度上限为 80 个字符。非法步骤会使该条目不可用。

```ers
ui_entry("dispatch_repeat")
    set_kind("commission")
    set_label("再约一局")
    set_detail("同一位对手，打完两局再回来登记。")
    set_action("duel+duel")
    set_order(40)
```

2. 在项目的 [委托报酬脚本](../scripts/story/commissions.ers) 中为这个 ID 增加分支。Mod 通过同名导出函数覆盖时要保留其他仍需开放的委托报价。

```ers
if (id == "dispatch_repeat") { return 200 }
```

3. 报酬函数返回 1 至 1,000,000 的整数 DP。无有效报价的委托暂停接单。已接取的对象、步骤和报酬会保留到领取或放弃。停用提供该委托的 Mod 时，这笔委托不再显示或推进，恢复同一 ID 后可以继续。
4. 译名使用 `ui.entry.dispatch_repeat.label` 和 `ui.entry.dispatch_repeat.detail`。缺译时使用原文。操作与状态的原文在 [界面文案](../data/text/rpg/commissions.erc)。

## 回归

```powershell
dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj --filter FullyQualifiedName~WorldCommissionTests
dotnet build EgoPro.csproj
./tools/test_ui.ps1 -Godot $Godot -Cases commission_smoke
```

界面用例只在临时项目运行。需要图形渲染时为最后一条命令追加 `-Rendered`。
