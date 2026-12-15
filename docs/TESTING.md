# 新工程验证

在仓库根执行。准备 Python 3、.NET 10、Godot 4.7.2 .NET 及同级的 EraScript、YGOProSharp 与原生 OCGCore。Windows 导出还需要匹配版本的 .NET 导出模板。工程与工具位置见[目录说明](ARCHITECTURE.md)。旧工程的工具与通过记录只用于对照。

## 日常检查

```powershell
python -X utf8 tools/check_structure.py
dotnet build EgoPro.slnx -m:1
dotnet test EgoPro.slnx --no-build -m:1
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
dotnet run --project apps/headless -- --project content/projects/starcity --start ego_resonance --mode both --rounds 3
```

[结构检查](../tools/check_structure.py)核对模块引用、场景和内容边界。[工作台](../apps/workbench/README.md)检阅内容与图片，不启动 Godot。[无头对局](../apps/headless/README.md)每轮轮换首席，分别检查单打和四席双打。对照名单、终场、每席询问和响应数。成功结束不能证明所有 Lua 效果正确，也不能单凭空回合判断手里没有可用卡。

## 游戏与导出

```powershell
./tools/verify.ps1 -Godot "Godot_v4.7.2-stable_mono_win64_console.exe" -Rendered
```

请使用本机 .NET 编辑器的路径或在 PATH 中可用的命令名。[验证脚本](../tools/verify.ps1)先执行结构检查、构建、单测和资源导入。只传 `-Godot` 时序章以无头模式运行。每次使用独立的 `build/run-<ID>/`。默认不截屏、不录像，控制台显示各阶段结果，成功时清理日志与隔离工作目录。仅检查一个画面时可加 `-Shots 01b-full`，一次保留两种版式可加 `-Shots 01b-full,01b-full-rules`。

| 选项 | 实际检查 | 结果位置 |
|---|---|---|
| `-Rendered` | 在 1440 × 810、620 × 1070 和 1760 × 780 三个桌面窗口中操作序章 | 仅按指定名称写入 `shots-<尺寸>/` |
| `-ExportWindows` | 生成 Windows 程序，在独立副本中执行序章，检查落盘档案 | 原包保留在 `windows/`。测试副本位于 `build/check-<ID>/scratch/game/`，程序退出后回收 |
| `-PlayDuel` | [真人席检查](../apps/game/checks/player_check.gd)修改为 41 张，工坊开局并返回，选三张封面存盘，重载后进入 WindBot 真实询问。有合法通常召唤时通过手牌菜单执行一次并点击可用格，核对查卡放大与收起、切视角、战报、总览、离场 | 使用编辑器和独立档案，成功输出 `PLAYER OK`。可选 `24-save`、`25-rps`（开局手势）、`25-reveal`（双方亮拳）、`25-order`（轮到真人选先后攻）、`25-actions`（初次主要阶段询问，按名称指定）、`25-menu`（另验换选和右键）、`25-place`、`25-summon`（明牌入场）、`25-effect`、`25-candidates`（尝试检索，出现 `CANDIDATES OK` 才算查卡、折叠和提交已验证）、`25-position`（明确指定时尝试特殊召唤，只有输出 `POSITION OK` 才算验证了姿态预览与守备落场）、`25-player`、`25-inspector`、`25-detail`、`25-flat`、`25-log`，存入 `matches/` |
| `-PlayDuel -Shots 26-tag,26-partner,26-control` | [搭档检查](../apps/game/checks/tag_check.gd)在单打返回后进入四席备战。轮到 A2 时查看搭档，返回同一询问并提交选择，核对核心继续推进 | 单独用 `26-guard,26-guard-board` 检查智能保护的提议、放大查卡、切回场面定位、旋转屏幕与改选。只在实际改选且核心继续推进后输出 `REVIEW OK`。`26-independent` 检查独立行动只见卡背。多种模式同时指定时依次优先保护、独立、接管。实际抽牌有随机性，以 `REVIEW OK` 为准 |
| `-PlayDuel -Shots 25-chain,25-negated,25-disabled,25-solve` | [五环演练](../apps/game/checks/chain_check.gd)单独运行。仅在编辑器显式指定 `25-chain` 时，跳过普通工坊流程，在内存中装入[专用牌库与 Lua](../apps/game/checks/ChainExercise.cs)。使用真实核心依次选择必发效果，点侧栏和中央卡片检查同卡不同环的效果 | 可加 `25-chain-order` 查看选择顺序。第 5 环使第 2 环发动无效，第 4 环使第 3 环效果无效。只有第 1 环的 8000 点伤害落账才会输出 `PLAYER OK / native five-link exercise` |
| `-PlayDuel -Shots 25-control,25-taken,25-give-back` | [控制权演练](../apps/game/checks/control_check.gd)单独运行。编辑器用[内存卡组](../apps/game/checks/ControlExercise.cs)在双方场上各召唤一只同名怪兽，只有守备的一只移动。暂停时点开卡面并返回 | 检查原格、目标格、守备朝向、下一回合归还和终场 8000 点伤害。输出两次 `CONTROL` 和 `PLAYER OK / native control exercise`。与五环演练分开运行 |
| `-PlayDuel -Shots 26-handoff,26-control,26-return` | 单打返回后进入「接管搭档」，对方两席同用「星光魔导均衡构筑」。在 A1、A2、A1 的主要阶段核对手牌、操作权与票据。换手不保留拖动、暂选或旧菜单 | 可加 `26-resume` 留下交还后的询问。以 `HANDOFF OK` 为准。先后攻和共享 LP 由实际对局决定，提前分出胜负不能视为已交还 |
| `-PlayDuel -Shots 26-cost,26-number,26-cost-low` | 单独进入[编辑器四席演练](../apps/game/checks/guard_check.gd)，临时牌库复用已有卡图。A1 三次过回合，A2 首次改选，之后两次获准支付当前 LP 的一半。切换窗口比例、查看场面、查卡均不消耗询问 | `GUARD OK` 核对实扣 8000、4000 和宣言 10000、6000，11 或 12 回合后终场 4000 对 0。返回备战才输出 `PLAYER OK`。可附加 `25-fast` 用双倍演出速度 |
| `-WatchAi` | [观战检查](../apps/game/checks/arena_check.gd)先暂停、恢复、离场，再完成单打、双打与原阵容再战。单打全程检查默认遮蔽，双打打开明牌并让 A1 和 B2 使用同一预组。检查两队持牌席、手牌张数和终场收牌。验证未上场席、配方、读牌暂停和缩放焦点。在手动暂停且仍有缓冲帧时，给桥接节点注入挂起与恢复通知，确认不会消费帧或自动解除暂停。此项不覆盖真机休眠。核对切视角、隐藏卡遮蔽、公开卡检视、新会话、成员、卡组与终场 LP | 传导出参数时检查 Windows 副本，否则使用编辑器。可选 `20-tag-lineup`、`20-handoff`、`21-open-deck`、`21-Tag`、`22-result-Tag`，存入 `matches/` |
| `-Shots` | 指定[序章操作](../apps/game/checks/prologue.gd)中的图片名，不带扩展名。显式传 `-Shots '*'` 才输出全部 | 编辑器的 `shots-<尺寸>/` 或导出检查的 `screens/`，观战另存 |
| `-KeepLogs` | 保留本次的成功日志。失败时自动保留日志 | 每次各自的 `run-<ID>` 或 `check-<ID>` 根目录 |

[清理逻辑](../tools/verification_output.ps1)只处理本次创建的隔离目录，不扫描历史运行。若测试程序仍在运行或目录内存在链接，保留现场。主动中断进程可能留下未清理的目录。交付程序、已选截图和制图候选不会自动删除。

仅复验已有 Windows 导出时，运行 `./tools/check_player.ps1 -Player "<导出目录>" -WatchAi`。[导出检查](../tools/check_player.ps1)只对测试副本添加 `override.cfg`，并隔离用户目录。交付只用原包，勿带上测试副本、截图和档案。

## 断线与再战

在 PowerShell 运行 `.\tools\verify.ps1 -Godot <编辑器路径> -PlayDuel -WatchAi -Shots 26-interrupt,21-interrupt`。两个截图名分别替换对应的常规真人、观战流程，也可单独选用。[演练](../apps/game/checks/disconnect_check.gd)只在隔离存档和调试编辑器运行，不与 `-ExportWindows` 合用。使用本地原生房间，断开观察连接，避免离开参赛席被判投降。仅首局启用[断线探针](../modules/duel/Protocol/DisconnectExercise.cs)。

- `26-interrupt` 在接管 A2 等待操作且搭档配方大图打开时切断连接。核对旧票据失效，原组和接管方式保留，新局回复能推进并可离场。
- `21-interrupt` 在四 AI 第三回合抽卡阶段切断连接，待前端暂停并打开配方大图后交付断开通知。核对明牌收回、原阵容再战至正常终场、调整阵容恢复公开模式。
- 两项都检查无胜负、里侧卡遮蔽、焦点和三个窗口尺寸。另选同名加 `-620` 或 `-1760` 留存竖屏或超宽截图。此项不覆盖系统挂起或联网重连。

## 操作与断言

[开场对白检查](../apps/game/checks/dialogue_check.gd)在第一句确认后继续显示同一句，再翻到第二句，打开「台词回看」。列表里应只有上一句，当前句保持暂停。按返回后恢复到当前句，焦点回到回看按钮。`ReadingPacingTests` 另验 `LOG: false`、重新打开场景和玩家名替换。


- [原生换牌演练](../tests/EgoPro.Duel.Tests/NativeShuffleTests.cs)让各席使用互不重叠的内存牌号。实跑明牌单打、明牌双打和公开双打，核对洗回、检索、洗手、盖牌重排、牌顶排序与再抽后的归属、盖牌遮蔽及回复计数。[协议回归](../tests/EgoPro.Duel.Tests/ProtocolTests.cs)另外冻结两次同张数的手牌，确认只刷新明牌，公开序号和发言不增加。
- [播放与监测](../tests/EgoPro.Duel.Tests/ArenaFeedTests.cs)用可控时钟核对反复挂起、恢复、故障清队和明牌房间结束后重开公开房间。[真人席交接](../tests/EgoPro.Duel.Tests/PlayerHandoffTests.cs)在等待回答时关闭本地连接，核对撤销等待与玩家主动退出分别处理，并保留先前已收的终场。

- 搭档保护的[原生四席用例](../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)用内存卡组固定空场发动，先改选结束回合，再同意 600 LP 费用，验证仅从 16000 扣到 15400，后续两张同名场卡另行应答。另测分支叠加数字的 900 LP 实扣、[多次换手](../tests/EgoPro.Duel.Tests/NativeGuardTests.cs)中的过期答复及扣费前后是否确实有已确认的连锁来源。[提议回归](../tests/EgoPro.Duel.Tests/PartnerProposalTests.cs)覆盖控制方、重复位置、固定素材和双份解放值。实机随机开局只记录确实遇到的提示，不能以单卡截图证明多选流程。

- 同调实机检查用 `-PlayDuel -Shots 25-synchro,25-synchro-arrival,25-synchro-field`。显式指定 `25-synchro` 时，[检查脚本](../apps/game/checks/synchro_check.gd)在工坊对局之后改选星钢预组，按随机起手召唤或检索调整，最多开四次。核对锁定的调整、非调整候选和目标星级，选择后撤回，同一询问重新选择并确认，回到主要阶段检查实际落场的卡号与等级。用输出 `SYNCHRO OK / level` 判断本次命中的等级，三张图分别记录提交前、同调怪兽亮相和落场后悬停查卡。亮相的星光数量须与怪兽等级相符，悬停时核对详情卡名。多值组合与同卡五环另见[原生素材回归](../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)和[连锁回归](../tests/EgoPro.Duel.Tests/NativeChainTests.cs)。

- [场景操作](../apps/game/checks/prologue.gd)从标题进入大厅，核对新档默认全身图、三版轮换、热载、换人。龙宫包开启时检查纪念卡与怪兽卡切换、全身图与带效果版、窄屏翻页、焦点恢复、整组问候、个人会话和切回涂山。[原生卡名检查](../tests/EgoPro.Duel.Tests/RyuguTests.cs)检阅手牌、卡组与墓地的卡名、系列、融合卡名匹配和三人各限一张。确认自由牌组后试手返回，再开始故事。
- [工坊检查](../apps/game/checks/workshop_check.gd)验证预组首次打开的卡种顺序与无修改状态、移除后不能试手、离页保留草稿、撤销重做、跨区触摸拖动、纵滑不改牌、禁限表、筛选、收藏及详情和原画返回位置、非法 YDK 保留原稿、有效导入整步撤销与试手换框后返回。可选 `01e-workshop`、`01e-detail`、`01e-framed`、`01e-limited`、`01e-banlist`、`01e-rules`、`01e-filters` 或 `01e-ydk`。用内部样例调用粘贴按钮对应的导入函数，检查多表切换、缺卡查号、超限徽标、恢复包内限制和滚动位置。不会读写实际剪贴板。
- 加 `-Rendered -Shots 01e-scale,01e-rules` 时，在 1440 × 810 的工坊另用一万条临时记录复用同一张缩图，拉到底部、切换列表并按末项附近的编号查卡，检查卡位回收与摘要。`01e-scale` 只输出 `POOL OK`，不保存样例截图。这个检查不包含大卡库读盘或独立插图的显存开销。文件读取与分区规则见[工坊禁限测试](../tests/EgoPro.Journey.Tests/WorkshopLimitsTests.cs)。
- 用 `-Rendered -Shots 01e-cdb` 运行[本地卡库检查](../apps/game/checks/local_catalog_check.gd)。在本次隔离目录[生成小型卡库](../tools/check_card_database.py)，用自有插图测试 PNG、JPG 和缺图，检查滚轮输入、末卡可达性和卡文检索，副卡中加入本地卡，查看 YDK、禁限详情和撤销恢复。用 `01e-cdb-sources` 检查首次排序，`01e-cdb-order` [验证](../apps/game/checks/source_order_check.gd)三个客户端目录分别覆盖与复位、附加 `.cdb` 置顶、同号卡文优先、后备图和停用。检查再次进工坊与热载完成后是否直接显示本地卡片，断言前不能手动点「本地」。用 `01e-cdb-order,01e-cdb-loaded` 保留热载后右栏的画面。`01e-cdb-grid` 留网格画面，`01e-cdb-card` 留大图对照，`01e-cdb-pool` 检查右栏查卡、跨来源滚动位置恢复与横屏拖入副卡后撤销。数据库和缩图随本次临时目录清理。另见[只读校验](../tests/EgoPro.Duel.Tests/LocalCardDatabaseTests.cs)和[混合草稿测试](../tests/EgoPro.Journey.Tests/WorkshopLocalCardsTests.cs)。
- 加 `-Rendered -Shots 01e-cdb-art,01e-cdb-grid` 时，[连续滚动检查](../apps/game/checks/catalog_art_check.gd)以项目插画制作 60 张独立小图和两张缺图记录。横屏往返滚动后核对纹理内容、缩图尺寸、缓存上限与再次访问。各窗口检查网格切换、等待搜索时的焦点和原图读取失败后的缩图回退。输出 `ART OK` 的 `median_us` 和 `worst_us` 仅计十次跳转时在主线程内更新可见卡位的耗时，单位为微秒，不含后台解码、最终显示及测试回读。临时库与图片在本次验证结束时清理。
- 本机已有至少 13 张可用卡的合法样本时，可给当前测试进程设置 `EGOPRO_CDB_SAMPLE` 为明确选择的绝对文件路径，单独用 `-Rendered -Shots 01e-cdb-live` 检查真实文件首次载入和连续滚动。也可将变量设为 `mdpro`、`ygopro` 或 `ygopro2`，逐一验证[对应来源](../modules/decks/README.md#本地卡库)，也可设为 `all` 同时导入三个本机安装版，检查逐库统计、右栏卡池、首屏缩图、滚动至末卡与切换视图时的位置恢复。真实卡库只输出统计，不记录路径、卡名、正文和画面，不能和样例卡库检查混跑。
- [来源偏好](../tests/EgoPro.Journey.Tests/LocalSourcePreferencesTests.cs)和[文档读库](../tests/EgoPro.Duel.Tests/LocalCardDatabaseTests.cs)使用模拟系统授权地址测试平台隔离、错误地址、权限丢失和内存 SQLite。[卡图包](../tests/EgoPro.Duel.Tests/LocalCardArchiveTests.cs)检查按编号读取与边界。Android 设备仍需独立验证系统选择器、取消授权、重启、撤权后重选和真实图库的内存占用。
- 经涂山契约，用按键事件输入「千帆」，选女性和星咏契约。浏览主卡与额外卡、取消邀约后再次完成、确认跨日、回大厅读档，完成另一次邀约与卡店代班，收齐线索后回信。确认能继续游戏和重看回信。正常结束日志包含 `GAME FLOW OK`。
- Windows 检查要求只有一份新角色档案，第二天、840 DP、`lyra_magica` 和 `sail` 同时成立。观战另用空目录，要求三次正常终场并输出 `AI WATCH OK`，不应新建故事档案。
- 需要看节奏时，在 `-PlayDuel` 下显式指定 `-Shots 25-motion,25-candidates,25-position`。仅 `25-motion` 需要本机 FFmpeg 和 libx264，从首次猜拳开始保存最长 12.4 秒、960 × 540、30 帧每秒的无声实录到 `matches/25-motion.mp4`。中间流随隔离目录回收，普通验证与通配截图均不录制。加上 `25-fast` 可在 2× 下运行，检查「减少动效」优先级、桌面倍率按钮、F 键切换与重载，成功输出 `SPEED OK`。同场指定 `01-speed` 可记录大厅设置。
- 要看对手回合，显式指定 `-PlayDuel -Shots 25-enemy,25-target,25-destroy,25-damage,25-report,25-recall`。真人从工坊带牌上桌，正常结束回合，等待 WindBot 操作后返回主要阶段。看 `CUE /` 的实际顺序、`TIMING OK`、`REVIEW OK` 与 `OPPOSITION OK`。加 `25-mark` 检查场上已确认的实例。加 `25-step` 要求遇到一次真实发动，验证暂停、旋转、来源效果查阅、战报无后续剧透、单步与恢复，成功时输出 `STEP OK`。`25-step-620` 可选留竖屏截图。随机起手、先后攻和 AI 选择会影响能触发的事件，截图只记录实局出现的环节。
- 选 `25-dialog` 从下一次对方抽卡阶段开始录制口上。`24-rival`、`25-player`、`25-draw`、`25-enemy` 分别截取换人、默认查卡、对手回合、对手发动。观战用 `21-away` 截取单打 B1 抽卡发言，用 `21-line` 截取四席发动发言，检查头像取景和两行台词的空间。选 `25-reaction` 可在对手发动预组中指定的取对象破坏魔法时录制一次，复用同一 FFmpeg 编码与清理流程。该局没有触发则没有视频。`25-motion`、`25-dialog` 和 `25-reaction` 每次只选一个录像。[原生破坏场景](../tests/EgoPro.Duel.Tests/NativeResolutionTests.cs)和[原生多选场景](../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)在内存构建独立测试牌组，保证规则验证不靠随机抽到某张预组卡。
- 手工调试前将 `EGOPRO_GAME_SLOTS` 设为本次新建的独立目录。手工截图需同时设置目录 `EGOPRO_GAME_SHOTS` 和以逗号分隔的图片名 `EGOPRO_SHOT_NAMES`，`EGOPRO_TEST_ARENA=1` 只运行观战分支，设为 `player` 时只运行真人席检查。不要在个人进度上复验。
- 选择机甲卡组，在试手的额外卡组查看黎明裁决者。核对两段效果是否各有对应的条件、编号和换行，白底同调卡上的文字需有深色衬底。切换查看魔法和陷阱时，核对属性字、速攻标记和卡种底色。切换星阶有无、长短卡名和三种版式，确认 Ego 题名居中，RD 题名左对齐、星阶移到插画左下。用 `rd_framed`、`rd_full`、`rd_full_rules` 截取相同试手卡的放大图，`rd-album-full` 检查龙宫立绘。加 `rd-duel` 让真人席与观战检查保留 RD 全身图。检查画窗圆角、上下渐变和底印间距。
- 卡面走查可用[自我共鸣构筑](../content/projects/starcity/data/free_decks/01_ego_resonance.erc)。试手打开主卡组第一张与额外卡组第一张，按「全身图版 → 全身图带效果版 → 卡框版」切换同一张卡，再查看放大与原画，检查双刻度、灵摆与怪兽效果、左下右下两支连接箭头、底印和返回焦点。重新启动同一隔离档案目录，确认样式偏好保留。
- 自由单打进入 WindBot 对局，确认拖动、选区、连锁策略、战报、撤销与结算返回。灵狐放在灵摆区时只点亮灵摆效果，召唤检索时只点亮怪兽效果。连接召唤巡隼后检查箭头与 ATK、LINK 值。未发动的段落维持原编号，换回合移除勾选。这些步骤独立于默认序章与 AI 观战。
- 还要人工查看图文遮挡、点击范围和返回路径。桌面竖屏和注入的中文按键无法验证手机软键盘、输入法候选栏、旋屏、触控惯性或真机性能。手柄、200% 字号和各主题也需分开记录。其余待迁移项见[设计保留清单](DESIGN_CONTINUITY.md)。

## 本机卡库排版对照

可选的[试排工具](../tools/card_preview/mdpro.py)读取自己已有的 MDPro3 简中资源。先完成上面的构建和 Godot 导入，关闭正在更新卡库的程序。将环境变量 `MDPRO_ROOT` 设为本机安装目录，`GODOT_NET` 设为 Godot .NET 控制台程序的路径。

```powershell
python -X utf8 tools/card_preview/mdpro.py "$env:MDPRO_ROOT" 99267150 1861629 13331639 --godot "$env:GODOT_NET"
```

- 工具以只读方式打开 `Data/locales/zh-CN/cards.cdb`，并从同目录的 `strings.conf` 与安装目录下的 `Picture/Art` 读取显示资料。按原卡文中的编号和段落试排。可用 `--credit` 提供已核实的署名，未提供的收录号和署名留空。
- [Godot 对照场景](../tools/card_preview/compare.gd)在 `build/preview-<ID>/` 写出每张卡的三版对照图。每满三张再按样式分别并排。超过 80 字的原文另有 `_detail.png`，用来检查长卡文的省略位置。例子覆盖十二星、连接箭头与灵摆双效果。
- 仅在本机查看。试排不执行外部脚本，不向游戏注册卡片。不要把本机截图、卡库或卡图加入游戏内容和发行包。
