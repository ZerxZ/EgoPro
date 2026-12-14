# 原创预组与原生 AI 观战

在备战页选 **OCGCore（原生 C++）**，选择单打或双打并开启 AI 观战。单打由两个 WindBot 出牌，双打由四个 WindBot 出牌。左下方为 A 队，右上方为 B 队。观战时可调整速度、暂停、检视盘面和查日志。托管、手动连锁、伙伴互动及投降等参战操作在观战时收起。结算时「再看一局」保留观战，「亲自上场」切换到自己操作。观战不发个人对局奖励，也不触发角色的决斗好感事件。

## 六套预组

所有内置预组的主卡组均为 40 张。三套开局主题各带 4 张额外卡，两种终端各 2 张。主、额外和副卡组按同名合计至多 3 张。名字与卡号在当前项目内容快照中解析。外部卡库的异画和规则别名沿用编辑器的卡号与别名校验。持有数量可以超过构筑上限。

| 构筑 | 推荐起手 | 后续选择 |
|---|---|---|
| [星钢机神](../data/cards/10_triad/decks/01_astral_mecha.erc) | 素体核心带突击形态，或苍穹疾风形态带重炮形态 | 3＋4 同调破坏对方怪兽，4＋4 同调抽牌并在对方回合降攻 |
| [星咏契约](../data/cards/10_triad/decks/02_lyra_magica.erc) | 通常召唤 313 或 315，调出同等级魔法师族 | 3 阶留素材干扰，4 阶取除素材补牌并提高打点 |
| [宙隙时龙](../data/cards/10_triad/decks/03_chrono_dragon.erc) | 325 找融合魔法，328 当融合素材补牌 | 两只宙隙可除外对面怪兽，混搭另一系列可复活低星怪兽 |
| [自我共鸣](../data/cards/20_starter/decks/01_ego_resonance.erc) | 方晶构筑师找苏生回路，疾风侦察机支援后攻 | 墓地有至少 3 只怪兽时，终焉箱庭龙能从手牌出场 |
| [星光魔导](../data/cards/20_starter/decks/02_starlight_aria.erc) | 琥珀找艾莉娅，保留己方表侧怪兽 | 艾莉娅从手牌特殊召唤，接咖啡特调 |
| [星辉先锋](../data/cards/20_starter/decks/03_vanguard_leon.erc) | 棱镜剑士开场，手牌留雷欧 | 先降攻，再用战斗增幅越过高打点怪兽 |

下表及上文的三位数字是原创卡号的末三位。素材设计参考[官方规则书的特殊召唤说明](https://www.yugioh-card.com/eu/wp-content/uploads/2022/07/Rulebook_v9_en.pdf#page=21)。详细卡文、星级、阶级和数值以 [EraScript 卡表](../data/cards/) 为准。

| 卡号 | 额外怪兽 | 星或阶 | ATK / DEF | 素材 |
|---|---|---|---|---|
| 305 | 黎明裁决者 | 8 星 | 2900 / 2300 | 机械族调整和非调整各 1 只 |
| 306 | 噬星暴走体 | 7 星 | 2550 / 1700 | 机械族调整和非调整各 1 只 |
| 317 | 终焉共鸣体 | 4 阶 | 2450 / 2100 | 4 星魔法师族 2 只 |
| 318 | 镜面反噬体 | 3 阶 | 2050 / 1400 | 3 星魔法师族 2 只 |
| 329 | 逆时主宰 | 9 星 | 3050 / 2500 | 宙隙怪兽 2 只 |
| 330 | 零时噬界体 | 7 星 | 2600 / 1900 | 宙隙和非宙隙怪兽各 1 只 |

**旧卡组**保留原始卡号。上述六张已改为额外怪兽。已经复制到角色或手工编辑的旧构筑如果仍把它们放在主卡组，请将其移入额外卡组并补足主卡组，或克隆新版内置构筑。更新不会替决斗者改写旧 YDK 和存档。

## 卡手与停顿

六套预组各有 20 或 21 张可通常召唤的 1～4 星怪兽。均匀洗牌后，若主卡组有 `n` 张这类卡，五张起手一张也没有的概率为 `C(40-n, 5) / C(40, 5)`，分别约为 2.36% 和 1.77%。这个数值没有计入检索、抽牌和特殊召唤，也不保证能凑齐素材。

[观战采样](../backend/EgoPro.Backend.Tests/OriginalSpectatorTests.cs)用同一个宿主连续开局，三个单打组合和三个双打组合各跑一到二十次。所有测试局显式选择 `native`，关闭外部卡库自动发现。运行前按[隔离测试指南](TESTING.md)指定独立工程。

```powershell
$previous = $env:EGOPRO_AI_SAMPLES
try {
    $env:EGOPRO_AI_SAMPLES = '3'
    dotnet test backend/EgoPro.Backend.Tests/EgoPro.Backend.Tests.csproj --filter 'FullyQualifiedName~OriginalSpectatorTests' --logger 'console;verbosity=detailed'
} finally {
    $env:EGOPRO_AI_SAMPLES = $previous
}
```

- `turns` 包括最后一回合。仅在下回合开始时结算上回合的统计。`openings` 是各席位完成的第一个回合数。
- `empty` 是公开记录里双方都未出现召唤、上场或盖放、表示形式变更、连锁发动、攻击的完整回合数。`quiet` 仅统计其中的席位首回合。单纯的抽牌或弃牌不算主动出牌。不能从观众记录断定隐藏手牌或决定空过的原因。
- `synchro`、`xyz`、`fusion` 按召唤演出里的怪兽类别计数，可能包含再次特殊召唤。`chains` 记录效果发动次数。
- 一局结束时检查席位请求与回复相等、前端事件全部确认、观众没有收到选择、个人奖励与好感不变。出现等待时看[房间和演出诊断](DUEL_DIAGNOSTICS.md)。

## 脚本边界

[59 个独立入口](../data/cards/scripts/)与卡表一一对应。入口第一行如 `-- @egopro base pair synchro utility target` 表示需要按顺序拼接同包 [lib](../data/cards/scripts/lib/) 的片段。[加载器](../backend/EgoPro.Backend/Content/Cards/CardLuaSource.cs)在注册时完成拼接，无需开放 Lua 文件访问。普通脚本没有该声明时保持原文。把带声明的单个入口复制给外部客户端会缺少片段。

[脚本测试](../backend/EgoPro.Backend.Tests/OriginalCardScriptTests.cs)把所有原创卡交给原生核心注册，检查 53 张主卡和 6 张额外怪兽及错误回调。初始化成功只能证明加载阶段通过。修改效果时还要实测相应的发动、对象、消耗和结算。

Windows 包可用 `./tools/test_windows_player.ps1 -Player <玩家包目录> -AiSpectator -Rendered -EmbeddedArt` 复查。脚本新建隔离目录，跳过复制散装卡图和 Lua，实际跑完单打、双打各一局，保留回合和结算截图，并把包内恢复文件与源目录逐个对比 SHA256。
