# 星辉城内容

从[工作台](../../../apps/workbench/README.md)按稳定 ID 检阅。修改源内容后重建 [Godot 应用](../../../apps/game/Resources.targets) 并导入资源，勿在 generated 目录修改。读入、校验和发牌见[内容模块](../../../modules/content/)，档案由[世界模块](../../../modules/world/)写入。

| 想修改 | 源文件位置 | 核对项 |
|---|---|---|
| 开局与会话 | [入口数据](data/pack.erc) · [对白](scripts/scenes/) · [界面标签](data/text/) | 保留事件与发言人 ID。按说话人集合匹配多人问候 |
| 界面台词 | [登记与休息](scripts/text/lobby.erk) · [章节与信件](scripts/text/chapter.erk) · [问候](scripts/scenes/talk_tushan_qingzhi.erk) | 全局 `@TEXT` 复用界面键，住民 `greeting` 只在个人会话生效 |
| 住民与宿敌 | [涂山住民](data/residents/) · [宿敌](data/rivals/) · [龙宫扩展](../../mods/ryugu_sisters/) | 每人独立文件。宿敌参与选牌，住民选择不改变开局 |
| 卡组与试手 | [三套初始](data/decks/) · [自由追加](data/free_decks/) · [发牌规则](scripts/deal.ers) | 故事只在初始三副中分配，自由模式合并两组 |
| 原创卡 | [卡片声明](data/cards/) · [效果脚本](scripts/cards/) · [插画](art/cards/) | 以卡号关联，按[卡面约定](../../../docs/CARD_FRAMES.md)配置收录号和署名。逐张检查时点、代价与目标，另跑原生对战 |
| 跨日与回信 | [活动](data/activities/) · [回信](data/replies/) · [等候](scripts/scenes/reply_wait.erk) · [搭船](scripts/scenes/reply_sail.erk) | 两个结局各有 `@TEXT reply`。测试取消、重复提交、收支和存档恢复 |

[场景和立绘](art/scenes/)沿用项目已有美术，龙宫包自带立绘与初遇图。[图标](art/icons/)的来源与授权见 [Lucide 声明](../../../notices/Lucide.txt)。公开分发前单独核对素材范围，见[第三方说明](../../../THIRD_PARTY_NOTICES.md)。
