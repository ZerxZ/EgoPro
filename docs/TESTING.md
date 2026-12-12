# 测试与隔离工作区

## 一次执行

在仓库根目录的 PowerShell 中使用 Godot 4.7.2 .NET 的控制台程序。示例假定它已加入 PATH。

```powershell
./tools/test_all.ps1 -Godot godot -Rendered
```

[总入口](../tools/test_all.ps1) 依次运行项目构建、[文案校验及模板导出](../localization/README_LOCALIZATION.md)、全部后端测试、EgoGui 测试和 Godot 无头回归。传入 `-Rendered` 后再以图形渲染运行同一组 Godot 测试。测试失败时以非零退出码中止。后端的命令行与 Android 工作区定位测试需要空环境变量，脚本将这两项分组运行，其余用例使用临时项目。

脚本将 `egopro.project.json`、`data/`、`scripts/` 与 `localization/` 复制到临时目录。每组 UI 回归分别使用独立临时目录，并额外创建测试 Mod，内含临时立绘、店面、翻译与自定义试手 LP。测试结束后恢复原有环境变量，只清理由脚本生成且带标记的临时项目。不要把自己的存档目录复制进去。

## 单独检查界面

```powershell
dotnet build EgoPro.csproj
./tools/test_ui.ps1 -Godot godot
./tools/test_ui.ps1 -Godot godot -Rendered -Cases world_ui_smoke,duel_live_smoke
```

| 用例 | 自动检查内容 |
| --- | --- |
| [ui_smoke](../tools/ui_smoke.gd) | 标题进入大厅、Mod 换人、多人顺序、取消预览、建档输入框、手柄菜单、卡组搜索和决斗场景加载 |
| [screen_smoke](../tools/screen_smoke.gd) | 12 个大厅页的加载与可见性、隐藏焦点、设置与工作台开关。覆盖 1280 × 720、2560 × 1080、1080 × 2340、854 × 480 和模拟安全区，小屏请求 200% 字号 |
| [world_ui_smoke](../tools/world_ui_smoke.gd) | 切换语言、热重载、剧场同台、紧急通知、拖动、多人名单、地图与行动、分支存读档入口、舞台恢复、店铺进货、租约与迁居 |
| [story_start_smoke](../tools/story_start_smoke.gd) | 从建档确认页触摸签约，依次选择登记、选牌和试牌，检查故事卡组、指定对手和退出后恢复行动 |
| [rival_invitation_smoke](../tools/rival_invitation_smoke.gd) | 序章选择宿敌、调整卡组并返回同一个对手 |
| [lobby_profile_smoke](../tools/lobby_profile_smoke.gd) | 从角色存档到大厅头像、继续入口、故事关卡与返回 |
| [story_missions_smoke](../tools/story_missions_smoke.gd) | 故事模式任务列表、领取、焦点、重开与尺寸变化 |
| [opening_smoke](../tools/opening_smoke.gd) | 在临时项目启用渡口 Mod，进入开局预览，实际选择切磋，核对对手、友好赌约及取消后返回行动 |
| [commission_smoke](../tools/commission_smoke.gd) | 在行动总览接单、选人、对话，检查对白独占输入和防重复领奖 |
| [partner_activity_smoke](../tools/partner_activity_smoke.gd) | 从行动总览打开独立 Mod，检查练习解锁、凝珠、能力提升、过期请求、字号和焦点 |
| [world_duel_smoke](../tools/world_duel_smoke.gd) | 取消邀约、编辑故事卡组、恢复指定对手和赌约，完成实战并核对战绩、好感与单次结算 |
| [duel_interaction_smoke](../tools/duel_interaction_smoke.gd) | 三档连锁、撤回与跨局隔离、悬停到菜单、滚动后旧菜单失效、双击、2D 和 3D 滑选及拖动攻击 |
| [duel_board_2d_smoke](../tools/duel_board_2d_smoke.gd) | 梯形区域边缘命中、共享区守备横置、阶段条、对方手牌、卡堆和发牌落点 |
| [duel_hand_smoke](../tools/duel_hand_smoke.gd) | 26 张手牌横向浏览、首尾触达、出牌手势、抽牌复位、两种视角的 32 个区域中心和禁用邻格 |
| [duel_modal_smoke](../tools/duel_modal_smoke.gd) | 连锁排序、逐卡分配指示物与撤回、多选上限、凑数和权重、搜索确认、快捷键、手柄、触摸取消及四种尺寸 |
| [deck_interaction_smoke](../tools/deck_interaction_smoke.gd) | 右键增删后详情固定、快捷换副、鼠标和触屏拖动、取消、撤销、键盘焦点跟随、未保存保护和试手菜单 |
| [deck_scroll_smoke](../tools/deck_scroll_smoke.gd) | 横屏并排、跨栏滑动、反向滑动、拖卡、撤销、210% 下排序取消与筛选输入裁剪、菜单字号调节 |
| [deck_banlist_smoke](../tools/deck_banlist_smoke.gd) | 切表、分类、搜索、窄屏查看详情、退出后保留卡组草稿 |
| [duel_live_smoke](../tools/duel_live_smoke.gd) | 从真实编辑器试手，按测试 Mod 的 LP 开局，触控召唤，分别在 3D 与 2D 呼唤、倾听、鼓励场上伙伴，拒绝无效请求，检查原询问和未保存草稿 |
| [duel_match_smoke](../tools/duel_match_smoke.gd) | 项目示例卡组和真实对手 AI，从猜拳到结算，按当前询问触发一次代打并重复点击，检查是否跳过下一步或遗留旧窗口 |

## 后端覆盖范围

- [开局与宿敌](../backend/EgoPro.Backend.Tests/OpeningRivalsTests.cs) 覆盖三种轮选、沿用旧卡组、真实交手、读档与 Mod 回退。[个人路线](../backend/EgoPro.Backend.Tests/OpeningRivalsTests.Relationships.cs) 从真实初始好感验证约会门槛、单次加成、婉拒与确认。
- [角色进度](../backend/EgoPro.Backend.Tests/WorldProgressionTests.cs) 验证跨档隔离和旧记录归属。[断点更新](../backend/EgoPro.Backend.Tests/OpeningCheckpointRecoveryTests.cs) 核对同源开局恢复与错误来源拒绝。[邀约返回](../backend/EgoPro.Backend.Tests/DuelInvitationResumeTests.cs) 核对焦点、换档和对手离开。

- [开局](../backend/EgoPro.Backend.Tests/OnboardingFlowTests.cs)、[预组](../backend/EgoPro.Backend.Tests/StarterDeckQualityTests.cs) 和 [通用口上](../backend/EgoPro.Backend.Tests/GenericKojoTests.cs) 检查自由模式、签约续读、专属优先、Mod 路由与预组质量。
- [委托](../backend/EgoPro.Backend.Tests/WorldCommissionTests.cs)、[伙伴活动](../backend/EgoPro.Backend.Tests/PartnerActivityTests.cs) 检查分步目标、跨日保存、开销校验、热更与停用。
- [月账](../backend/EgoPro.Backend.Tests/MonthlyBillStoryTests.cs) 验证无账单、余额不足、纯延期、实际偿还、首次任务与收据重放。
- [本地玩家协议](../backend/EgoPro.Backend.Tests/LocalDuelWireTests.cs) 通过真实会话及构造的协议包检查连锁顺序、指示物分配与驳回重试。[剧场回程](../backend/EgoPro.Backend.Tests/WorldDuelReturnTests.cs) 和 [怪兽互动](../backend/EgoPro.Backend.Tests/DuelMonsterInteractionTests.cs) 检查对手、卡组库存、取消或断开、互动范围和单次结算。

- [询问恢复](../backend/EgoPro.Backend.Tests/DuelPromptRecoveryTests.cs) 覆盖排序名次转换、凑数、权重、驳回重试和跨局旧响应。[会话释放](../backend/EgoPro.Backend.Tests/DuelLifetimeTests.cs) 检查开局中止、停止排队以及重复销毁。
- [全局对局](../backend/EgoPro.Backend.Tests/EgoOcgFullDuelTests.cs)、[会话](../backend/EgoPro.Backend.Tests/DuelBackendServiceTests.cs)、[协议跟踪](../backend/EgoPro.Backend.Tests/DuelClientPacketTrackerTests.cs) 覆盖单打、双打、提示和公开信息。
- [卡组](../backend/EgoPro.Backend.Tests/DeckEditorBackendTests.cs)、[角色文件](../backend/EgoPro.Backend.Tests/StudioRoundTripTests.cs)、[剧场续读](../backend/EgoPro.Backend.Tests/VnCheckpointTests.cs) 检查存取、分支及编辑保真。
- [经营和住家](../backend/EgoPro.Backend.Tests/ShopHouseholdTests.cs)、[迷宫](../backend/EgoPro.Backend.Tests/DungeonJourneyTests.cs)、[星域](../backend/EgoPro.Backend.Tests/AlterSphereJourneyTests.cs) 检查交易、跨日、领奖、移动、支付和读档。
- [热重载](../backend/EgoPro.Backend.Tests/ExternalProjectHotReloadAndLocalizationTests.cs)、[内容配置](../backend/EgoPro.Backend.Tests/EraTextAndViewDataTests.cs)、[打包服务](../backend/EgoPro.Backend.Tests/PackagingTests.cs) 检查语法错误回退、同键覆盖、命名参数与项目文件筛选。

## 2026-12-12 Windows 回归记录

使用 Godot 4.7.2 .NET、.NET 10 和 Forward+，测试项目由脚本临时创建。项目内对战测试使用自带示例卡组。另在本机 BYOD 客户端的隔离副本里分别进入卡组编辑并完成本地人机局，这两次手动对照不计入自动化用例。

| 范围 | 结果 | 关键验证 |
| --- | --- | --- |
| 主项目构建 | 通过 | 0 警告，0 错误 |
| 后端 | 329 通过，0 跳过 | 隔离项目 327 项，工作区定位 2 项。覆盖角色存档、旧版断点、宿敌个人线、完整对局、双打换手与观战席位 |
| EgoGui | 78 通过，0 跳过 | 控件、布局、对话和输入回归 |
| Godot | 20 组无头和 20 组图形渲染均通过 | 真实试手 9301 LP、7 张手牌、触摸落到 self:M3，返回后恢复卡组草稿 |
| 翻译工具 | 5639 条主项目原文，含 4773 条 ui_text | 未报告缺键或现有占位符错误。模板数量不代表译文覆盖率 |

另用本地 BYOD 卡表和 40 / 15 / 15 构筑在 2000 × 900 窗口、150% 缩放下核对横屏布局，确认牌组三分区、禁限角标和检索卡池同屏可见。此项为 Windows 模拟触控，未测 Android 真机帧率。

完整实战使用托管 EgoOcg 核心。连锁排序与指示物自由分配使用构造的协议包和真实会话，未使用原生 C++ 核心重打特殊询问。

另在本机 eraOCGⅡ 0.90 的独立副本中体验了登记、选牌、接取教学委托、移动、初遇、交谈、任务分支、决斗准备与一场决斗的前三回合。实操覆盖召唤、战斗、支付代价与选择目标。没有继续到该局结算或领取教学奖励。EgoPro 的完整战后结算由自身的测试覆盖。

## 仍需人工和实机确认

窗口尺寸和可见性断言不能判断每个页面的美观程度或所有翻译长度。发布前应在目标设备上检查中文输入法候选、软键盘遮挡、系统返回、切后台、扬声器、手柄、资源缺失和实际安装升级。合成触控只覆盖游戏接收事件之后的路径。打包服务测试未涉及商店签名、上传或全平台安装。实际 Mod、卡库和所有可能的分支组合也需要各自的兼容性测试。
