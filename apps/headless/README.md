# 独立原生对局

从仓库根执行。准备好 .NET 10、同级 EraScript、YGOProSharp 与本机原生 OCGCore，具体协议与指标见[决斗模块](../../modules/duel/README.md)。

```powershell
dotnet run --project apps/headless -- --mode both --rounds 1
dotnet run --project apps/headless -- --seats astral_mecha,vanguard_leon,starlight_aria,astral_mecha
dotnet run --project apps/headless -- --project content/projects/starcity --start ego_resonance --mode both --rounds 3
dotnet test tests/EgoPro.Duel.Tests/EgoPro.Duel.Tests.csproj -m:1
```

[加载器](DuelProject.cs)读取 `data/cards/**/*.erc`、`scripts/cards/**/*.lua`、`data/decks/**/*.erc` 和可选的 `data/free_decks/**/*.erc`。只需要卡片和预组，不读游戏存档、宿敌和剧情。每副预组一份文件。使用[共用读取器](../../modules/content/DeckReader.cs)检查卡组声明，再由原生对局模块验证卡号、分区与同名张数。

星辉城默认有六副可对局卡组。前面三副也是故事模式的开局候选，后面三副只追加到自由选牌池。

| 顺序 | 卡组 ID | 卡组名称 |
|---|---|---|
| 1 | `astral_mecha` | 星钢机神 · 双轨同调 |
| 2 | `lyra_magica` | 星咏契约 · 超量双重奏 |
| 3 | `chrono_dragon` | 宙隙时龙 · 双相融合 |
| 4 | `ego_resonance` | Ego · 自我共鸣构筑 |
| 5 | `starlight_aria` | 星光魔导均衡构筑 |
| 6 | `vanguard_leon` | 星辉先锋快攻构筑 |

- `--start` 以稳定 ID 指定首席首轮使用的牌组。省略时从第一副开始，未知 ID 会报错。
- `--seats` 固定各轮阵容。单打按 A1、B1，双打按 A1、A2、B1、B2 填写，逗号分隔，允许重复。不能与 `--start` 合用。显式指定模式时必须与人数一致。
- `--rounds` 接受 1 至 100，未固定阵容时每轮将起点顺移一副，到末尾后从头继续。两个目录分别按相对路径排序。
- `--mode single` 每轮单打一场，使用连续两副。双打 `tag` 用连续四副中的第一、第三副对第二、第四副。可用牌组少于四副时循环分配。`both` 每轮各打一场。
- `roster` 显示合规卡组 ID，`lineup` 给出本局席位顺序。只根据核心终场判定胜负。不要把可观察的空回合当作卡手的充分证据。
- `first` 为先攻队，`actors` 按回合列出从 0 开始的大厅席号，未采样到的回合标为 -1。等待期间每 3 秒给出待答席或协议等待。终场核对每席请求与回复相等、`pending=None` 和 `spectatorPrompts=0`。
