# 新工程验证

在仓库根执行。准备 Python 3、.NET 10、Godot 4.7.2 .NET 及同级的 EraScript、YGOProSharp 与原生 OCGCore。Windows 导出还需要匹配版本的 .NET 导出模板。工程与工具位置见[目录说明](ARCHITECTURE.md)。旧工程的工具与通过记录只用于对照。

## 日常检查

先验证本次新增或修复的行为。C# 优先指定测试方法或类，界面和对战选对应实机流程。通过后只补测直接受影响的功能，失败先复跑失败项。只修改文档时检查相关链接。下面的命令按需选用。

```powershell
python -X utf8 tools/check_structure.py
dotnet test tests/EgoPro.Journey.Tests -m:1 --filter "FullyQualifiedName~AChangedAliasOnlyBlocksItsOwnSlotRegardlessOfImportTiming"
dotnet build apps/game/EgoPro.Game.csproj -m:1
dotnet run --project apps/workbench -- --resident ryugu_aori --preview
dotnet run --project apps/workbench -- --locale ja-JP --scene intro --preview
dotnet run --project apps/headless -- --project content/projects/starcity --start ego_resonance --mode both --rounds 1
```

[结构检查](../tools/check_structure.py)核对模块引用、场景和内容边界。[工作台](../apps/workbench/README.md)检阅内容与图片，不启动 Godot。[无头对局](../apps/headless/README.md)每轮轮换首席，分别检查单打和四席双打。对照名单、终场、每席询问和响应数。成功结束不能证明所有 Lua 效果正确，也不能单凭空回合判断手里没有可用卡。

## 特殊情况下的全测

按 [AGENTS.md](../AGENTS.md#验证) 判断是否需要全测并说明原因。先跑新增用例。仅需全量 .NET 回归时执行 `dotnet build EgoPro.slnx -m:1`，成功后执行 `dotnet test EgoPro.slnx --no-build -m:1`。如果还要验证游戏，改用下方脚本加 `-FullTests`，这两条命令无需再跑。

## 发布预览版

发布构建使用 Godot 4.7.2 .NET、.NET SDK 10.0.203、JDK 17、Android SDK 36 与 Build Tools 36.1.0。先配置 Godot 的 JDK 与 SDK 路径和配套 .NET 导出模板。

本地复现时，将 [EraScript](https://github.com/ZerxZ/EraScript/tree/e655f052ea3cef36d5ad6034696ed804c3915261) 的源码放在 `../EraScript/`，将 [YGOProSharp](https://github.com/ZerxZ/YGOProSharp/tree/316dc2957780ae86b4503ef53ff2131e8d1bb6a2) 的源码放在 `../YGOProSharp/legacy/`。原生库取自 `../YGOProSharp/legacy/YGOProSharp.Native/lib/`。从 EgoPro 根目录执行以下命令，确保上游项目也能找到 EraScript。

```powershell
$env:EraScriptRepoRoot = (Resolve-Path -LiteralPath ../EraScript).Path
./tools/verify.ps1 -Godot godot -FullTests -ExportWindows -WatchAi -ExportAndroid
```

Windows 发行任务使用 `-FullTests -ExportWindows`。在导出前运行解决方案测试、隔离新档默认剧情及编辑器双打费用演练。费用演练同时要求 `GUARD OK`、终场 LP 4000 比 0、返回后的 `PLAYER OK`、无脚本错误和退出码 0。该演练用牌只在编辑器可用。导出后在客户端副本独立走默认剧情，读取隔离角色档核对第三天、回信、卡组与 10,240 DP。

Windows 导出检查在 `-FullTests` 或 `-PlayDuel` 时还会用全新进程打完一场默认阵容的双打，返回备战和大厅后关闭。检查 `settlement.log` 中的 `PLAYER OK / tag settlement`、错误行和进程退出码。加 `-PlayDuel` 时同时复验猜拳弹窗、A1 → A2 → A1 换手与提前离场。已有导出可运行 `./tools/check_player.ps1 -Player <目录> -CheckTagEnd -KeepLogs` 复查剧情和完整终场。

两个平台可单独导出。仅压缩本次输出的 `windows/` 目录，保留许可和 notices。Android 首次导出安装 Gradle 模板，`android/` 下文件尚未签名。[发行检查](../tools/check_release.py)核对实际 PCK、APK、原生核心、脚本和声明，不能代替真机验证。Windows 导出验收用隔离副本和固定演出步长，AI 观战允许设置页写入 display.prefs，禁止产生角色档案。

Android 导出时 `verify.ps1` 临时设置 `ORG_GRADLE_PROJECT_doNotStrip=true`，避免构建机上的 NDK 再次处理已编译的原生库。APK 中的 `libocgcore.so` 必须与对应的 YGOProSharp 库逐字节一致。若失败，先对照检查器输出的两个 SHA-256。

从 [Build & Release EgoPro](../.github/workflows/release.yml) 的 Run workflow 选择 main，可单选 Windows x64、Android arm64 或同时导出，在本次运行的 `EgoPro-verified` 下载成品。手动运行默认只生成附件，勾选 `publish_prerelease` 才会同时发布预览版。普通提交不触发打包。全新构建机使用 [ci_export.ps1](../tools/ci_export.ps1) 准备工具并调用同一套验证。Windows 在无窗口模式下按实际时间等待原生房间完成。

导出或试玩验证失败时，先展开 `Export and exercise the game` 中的日志组。若有匹配的检查日志，可在 3 天内下载 `EgoPro-check-logs`。默认剧情查 `play.log`，双打终场查 `settlement.log`，观战查 `arena.log`。

发布前同步项目版本、Android versionName、递增的 versionCode 和 Windows 版本字段。推送新标签 `v年.月.日-preview.序号` 会从源码构建两端并发布预览，`v年.月.日` 用于正式版。两个平台共用 `SHA256SUMS.txt`。签名任务单独运行，无需检出工程，使用仓库的四项 ANDROID 机密，证书和 16 KiB 对齐必须通过。没有调试签名回退。

如需复用本地已验收的两端成品，先建同名的 GitHub 预发布草稿，仅上传 `EgoPro-Windows-x64.zip` 和 `EgoPro-Android-arm64.unsigned.apk`。在对应源码上创建带注释的预览标签，注释各写一行 `release-id: 草稿数字ID`、`apk-sha256: 未签名APK的小写SHA256`、`zip-sha256: Windows压缩包的小写SHA256`。推送后工作流复核两份摘要，跳过导出，将签名包和校验清单写回该草稿。发布人下载复核，移走未签名输入，确认源码链接和三个最终附件后发布。

## Android 工坊验证

[模拟器预设](../apps/game/export_presets.cfg)用于 x86_64 调试，包名为 `org.egopro.workshop.check`，存档与正式包隔离。Godot 4.7.2 .NET 自带的非 Gradle APK 模板面向 .NET 9，本工程使用 .NET 10 和 Gradle。先完成桌面构建与导入，在 Godot 中配置 Android SDK、JDK 17 或兼容版本，安装 Android 构建模板。已有模板时复用。仅在需要设备验证时导出调试包，不提交 Android 生成目录、密钥和 APK。

验收时用自有样本目录，选择 YGOProMobile 授权目录，核对首次导入、完全退出重启、取消选择、撤权后重选和快速滑动时的内存。只有导出和核对 APK 条目不能证明设备端可以运行。

## 游戏与导出

```powershell
./tools/verify.ps1 -Godot "Godot_v4.7.2-stable_mono_win64_console.exe" -Rendered
```

请使用本机 .NET 编辑器的路径或在 PATH 中可用的命令名。[验证脚本](../tools/verify.ps1)默认只做结构检查、客户端构建、资源导入和选定的游戏流程。已有依赖且项目引用未变时，可选 `-NoRestore` 跳过还原。只传 `-Godot` 时运行无头序章。单独指定对战、观战或导出时跳过额外的无头序章。`-Shots` 选择检查分支和留图，不代表只执行该画面的单个动作。每次使用独立的 `build/run-<ID>/`。默认不截屏、不录像，控制台显示各阶段结果，成功时清理日志与隔离工作目录。仅检查一个画面时可加 `-Shots 01b-full`，一次保留两种版式可加 `-Shots 01b-full,01b-full-rules`。

| 选项 | 实际检查 | 结果位置 |
|---|---|---|
| `-Rendered` | 在 1440 × 810 窗口中操作序章 | 仅按指定名称写入 `shots-<尺寸>/` |
| `-Rendered -AllLayouts` | 另验 620 × 1070 竖屏和 1760 × 780 超宽屏 | 同上 |
| `-FullTests` | 改为构建整个解决方案并运行全部 .NET 测试。游戏流程仍由其他选项决定 | 控制台 |
| `-ExportWindows` | 生成 Windows 程序，在独立副本中执行序章，检查落盘档案 | 原包保留在 `windows/`。测试副本位于 `build/check-<ID>/scratch/game/`，程序退出后回收 |
| `-PlayDuel` | [真人席检查](../apps/game/checks/player_check.gd)修改为 41 张，工坊开局并返回，选三张封面存盘，重载后进入 WindBot 真实询问。有合法通常召唤时通过手牌菜单执行一次并点击可用格，核对查卡放大与收起、切视角、战报、总览、离场 | 使用编辑器和独立档案，成功输出 `PLAYER OK`。可选 `24-save`、`25-rps`（开局手势）、`25-reveal`（双方亮拳）、`25-order`（轮到真人选先后攻）、`25-actions`（初次主要阶段询问，按名称指定）、`25-menu`（另验换选和右键）、`25-place`、`25-summon`（明牌入场）、`25-effect`、`25-candidates`（尝试检索，出现 `CANDIDATES OK` 才算查卡、折叠和提交已验证）、`25-position`（明确指定时尝试特殊召唤，只有输出 `POSITION OK` 才算验证了姿态预览与守备落场）、`25-player`、`25-inspector`、`25-detail`、`25-flat`、`25-log`，存入 `matches/` |
| `-PlayDuel -Shots 26-tag,26-partner,26-control` | [搭档检查](../apps/game/checks/tag_check.gd)在单打返回后进入四席备战。轮到 A2 时查看搭档，返回同一询问并提交选择，核对核心继续推进 | 单独用 `26-guard,26-guard-board` 检查智能保护的提议、放大查卡、切回场面定位、旋转屏幕与改选。只在实际改选且核心继续推进后输出 `REVIEW OK`。`26-independent` 检查独立行动只见卡背。多种模式同时指定时依次优先保护、独立、接管。实际抽牌有随机性，以 `REVIEW OK` 为准 |
| `-PlayDuel -Shots 25-chain,25-negated,25-disabled,25-solve` | [五环演练](../apps/game/checks/chain_check.gd)单独运行。仅在编辑器显式指定 `25-chain` 时，跳过普通工坊流程，在内存中装入[专用牌库与 Lua](../apps/game/checks/ChainExercise.cs)。使用真实核心依次选择必发效果，点侧栏和中央卡片检查同卡不同环的效果 | 可加 `25-chain-order` 查看选择顺序。第 5 环使第 2 环发动无效，第 4 环使第 3 环效果无效。只有第 1 环的 8000 点伤害落账才会输出 `PLAYER OK / native five-link exercise` |
| `-PlayDuel -Shots 25-control,25-taken,25-give-back` | [控制权演练](../apps/game/checks/control_check.gd)单独运行。编辑器用[内存卡组](../apps/game/checks/ControlExercise.cs)在双方场上各召唤一只同名怪兽，只有守备的一只移动。暂停时点开卡面并返回 | 检查原格、目标格、守备朝向、下一回合归还和终场 8000 点伤害。输出两次 `CONTROL` 和 `PLAYER OK / native control exercise`。与五环演练分开运行 |
| `-PlayDuel -Shots 26-handoff,26-control,26-return` | 单打返回后进入「接管搭档」，对方两席同用「星光魔导均衡构筑」。在 A1、A2、A1 的主要阶段核对手牌、操作权与票据。换手不保留拖动、暂选或旧菜单 | 可加 `26-resume` 留下交还后的询问。以 `HANDOFF OK` 为准。先后攻和共享 LP 由实际对局决定，提前分出胜负不能视为已交还 |
| `-PlayDuel -Shots 26-finale,26-home` | 独立检查默认双打阵容，接管搭档并让过回合，直到原生终场出现。点返回备战，再回大厅并退出 | 不与换手检查合跑。核对结算画面、大厅和退出码 0。单看成功日志会漏掉进程关闭时的崩溃 |
| `-PlayDuel -Shots 26-cost,26-number,26-cost-low` | 单独进入[编辑器四席演练](../apps/game/checks/guard_check.gd)，临时牌库复用已有卡图。A1 三次过回合，A2 首次改选，之后两次获准支付当前 LP 的一半。切换窗口比例、查看场面、查卡均不消耗询问 | `GUARD OK` 核对实扣 8000、4000 和宣言 10000、6000，11 或 12 回合后终场 4000 对 0。返回备战才输出 `PLAYER OK`。可附加 `25-fast` 用双倍演出速度 |
| `-WatchAi` | [观战检查](../apps/game/checks/arena_check.gd)先暂停、恢复、离场，再完成单打、双打与原阵容再战。单打全程检查默认遮蔽，双打打开明牌并让 A1 和 B2 使用同一预组。检查两队持牌席、手牌张数和终场收牌。验证未上场席、配方、读牌暂停和缩放焦点。在手动暂停且仍有缓冲帧时，给桥接节点注入挂起与恢复通知，确认不会消费帧或自动解除暂停。此项不覆盖真机休眠。核对切视角、隐藏卡遮蔽、公开卡检视、新会话、成员、卡组与终场 LP | 传导出参数时检查 Windows 副本，否则使用编辑器。可选 `20-tag-lineup`、`20-handoff`、`21-open-deck`、`21-Tag`、`22-result-Tag`，存入 `matches/` |
| `-Shots` | 指定[序章操作](../apps/game/checks/prologue.gd)中的图片名，不带扩展名。显式传 `-Shots '*'` 才输出全部 | 编辑器的 `shots-<尺寸>/` 或导出检查的 `screens/`，观战另存 |
| `-KeepLogs` | 保留本次的成功日志。失败时自动保留日志 | 每次各自的 `run-<ID>` 或 `check-<ID>` 根目录 |

[清理逻辑](../tools/verification_output.ps1)只处理本次创建的隔离目录，不扫描历史运行。若测试程序仍在运行或目录内存在链接，保留现场。主动中断进程可能留下未清理的目录。交付程序、已选截图和制图候选不会自动删除。

仅复验已有 Windows 导出时，运行 `./tools/check_player.ps1 -Player "<导出目录>" -PlayDuel -WatchAi`。[导出检查](../tools/check_player.ps1)只对测试副本添加 `override.cfg`，并隔离用户目录。交付只用原包，勿带上测试副本、截图和档案。

在有图形环境的 Windows 上加 `-PlayDuel`，由正式客户端走工坊试战、保存、猜拳、召唤和双打 A1 → A2 → A1，退出后检查日志。备战背景须覆盖舞台，猜拳与确认窗口须铺满牌桌。加 `-Shots '01-title'` 可同时保留牌桌关键画面。选择表情或工坊等短路线时，另开隔离档验收三天剧情，避免拿短路线的存档检查结局。

单独用 `-Rendered -Shots '01e-ydk','01e-ydk-line'` 检查工坊导入。格式错误要标出行号、选中问题行并保留旧稿。改正后，带封面空位和配件的文本能正常导入，撤销一次恢复原稿。

### 会话与可选录音

- [开场信件](../content/projects/starcity/scripts/scenes/intro.erk)第一句确认前不请求 `intro.wind`。使用临时测试录音时放在星辉城的 `audio/voices/zh/intro/intro.wind.ogg`。确认后同一页追加文字并播放录音，下一句不重播。测试 `[@STOP_VOICE]` 和 `[@CLEAR]` 时检查播放器停止、正文清空、回看保留整句。
- [文本语言测试](../tests/EgoPro.Content.Tests/StoryLanguageTests.cs)检查按键回退、同包归属和占位符诊断。[工作台](../tests/EgoPro.Workbench.Tests/LanguageReviewTests.cs)检查分包导出与预览，[阅读器](../tests/EgoPro.Journey.Tests/ReadingLanguageTests.cs)检查节拍与配音。默认无界面验证还会运行[语言启动检查](../apps/game/checks/locale_check.gd)，读取构建后的日语标题和具名台词，再切到法语确认原文回退。
- 用 `dotnet run --project apps/workbench -- --card 90001001 --locale ja-JP --preview` 检查扩展卡的三条效果。`--card 90000301` 可核对条件和处理的拼合。[大厅测试](../tests/EgoPro.Journey.Tests/LobbyTests.cs)覆盖译名冲突和缺译，Godot 的 `locale` 检查还验证住民与关联怪兽的译名和第三条效果。
- [立绘语言测试](../tests/EgoPro.Content.Tests/StoryAppearanceTests.cs)检查按表情和语言逐层回退，[工作台测试](../tests/EgoPro.Workbench.Tests/ReviewTests.cs)检查同包归属与坏 PNG。可在临时包放入 `art/locales/ja/scenes/harbor.png`，切换到日语环境并重建资源，核对开场背景和四句顺序。
- 用 `-Rendered -AllLayouts -Shots 03-intro` 在三种尺寸检查背景和主讲人分层。确认后点头，开启减少动态效果后应静止。切拍和离开页面时检查无残留动作。用[页面检查](../apps/game/checks/dialogue_check.gd)验证续读重建清屏后文字且不重播语音，使用[进度测试](../tests/EgoPro.Journey.Tests/ReadingProgressTests.cs)验证第一句第二拍可恢复且仍未读。
- 用 `-Rendered -AllLayouts -Shots 03-intro,03-pair,03-focus,03-wipe,03-letter` 对照开场、双人站位和停顿后的镜头。林飒在右，白栞在左，打开回看时拍号保持不变，关闭后左侧放大到 1.12 倍。三种窗口均应看得见两人的脸。检查中断、减少动态效果和全员退场。用[内容测试](../tests/EgoPro.Content.Tests/DialoguePacingTests.cs)验证同时换位成功、重复占位和未登场移动被拒绝。
- `03-wipe` 检查从右向左擦入，`03-letter` 检查背景已切到卡店、镜头转向右侧且港口图已释放。[页面检查](../apps/game/checks/dialogue_check.gd)用两张现有纹理核对混合中点和结束状态。用[立绘测试](../tests/EgoPro.Content.Tests/StoryAppearanceTests.cs)检查同外观回退与非法键，用[工作台测试](../tests/EgoPro.Workbench.Tests/ReviewTests.cs)检查缺少普通表情、损坏 PNG 和跨包图片。
- 单独运行 `.\tools\verify.ps1 -Rendered -Shots '03-expression','03-smile'`，选定初始牌组后核对[信封场景](../content/projects/starcity/scripts/scenes/arrival.erk)。白栞连续两句分别显示 `serious.webp` 和 `smile.webp`，卡店背景保持不变，过渡结束后旧表情不再显示。
- 八人立绘检查使用 `-Rendered -Shots '03-cast'`，需要龙宫三姐妹 Mod。[检查脚本](../apps/game/checks/expression_check.gd)逐句比对大厅六段单人交谈、选牌后剧情、林飒拜访和请白栞喝热可可的实际纹理。核对当前整张立绘的路径、尺寸和换图过渡，确认无需额外的面部材质。加选 `03-pair` 还会实测双人调度、听者表情、暂停回看及恢复。加选 `03-ryugu,03-hayate,03-proud,03-surprised,03-shy,03-sad,03-annoyed` 可查看个别反应。
- 涂山合影用 `01f-tushan`，旗袍近景用 `03-jade,03-crimson,03-peach` 比对清芷的算盘、绯樱的护腕、若桃的会员卡和三种领襟。龙宫用 `03-panic,03-tea` 查看卡手和续茶，用 `03-stream,03-stream-blush,03-caught,03-library` 核对青夜开播、脸红、捂嘴和恢复日常。回放在 `ryugu_studio`，结束时背景和造型须一同切回卡店。集卡客用 `28-haggle,28-display,28-thanks` 核对超预算、同意报价与收款后的表情。家庭线用 `40-missed,40-repaired` 和单独的 `41-daughter,41-art,41-repair` 检查缺席时不显示女儿、赴约和回看按台词换图。

- 运行 `dotnet run --project apps/workbench -- --resident ryugu_aone --preview`，检查 `welcome_ryugu` 的四句台词和三人署名。运行 [DialoguePacingTests](../tests/EgoPro.Content.Tests/DialoguePacingTests.cs) 检查语言回退、无资源和越界键。
- 使用临时测试包时可在 `audio/voices/zh/welcome_ryugu/welcome.chorus.ogg` 放一段获授权的音频，重新构建、导入后在隔离档案打开龙宫初遇。确认前三句静音、合说只播放一遍，打开回看暂停，关闭后继续，离开页面停止。删除测试录音并重新构建，检查无音频也能正常翻页。

### 界面主题与阅读

游戏按横屏交付。用隔离档从标题或大厅打开「设置 → 显示设置」，切到 800×600、1366×768、1920×1080 或手机横屏预览。窗口受桌面可用区域约束，记录实际尺寸，全屏单独查看。下文旧检查中的竖屏参数仅用于历史布局诊断。桌面手机比例无法验证真机触控、系统旋转或刘海安全区。

从 201 进入卧室区，确认六个门号和右侧缩图可辨。收起侧栏后按门换房，点电脑和日记，再展开侧栏外出。取消睡觉须仍在原房，确认睡觉次晨应回选择的卧室。普通对白末句轻点退出，送饮料和签约须显式确认。回信选两份不同进度各走一条结局，每次确认前都可改选。

`-Rendered -Shots 34-theme` 使用[主题检查](../apps/game/checks/theme_check.gd)进入设置，取消深海预览并核对焦点，应用暮星，打开原生选色器，写入自选色，重载大厅并恢复默认。可追加 `34-dusk,34-custom,34-reload,34-story,34-table` 检查配色、开局与观战选人页。加 `-AllLayouts` 补看历史窄屏和超宽布局。此分支在重置后退出。剧情切换、回看与读档另用 `-Rendered -Shots 01f-tushan,03-pair,12-resume`。

## 断线与再战

在 PowerShell 运行 `.\tools\verify.ps1 -Godot <编辑器路径> -PlayDuel -WatchAi -Shots 26-interrupt,21-interrupt`。两个截图名分别替换对应的常规真人、观战流程，也可单独选用。[演练](../apps/game/checks/disconnect_check.gd)只在隔离存档和调试编辑器运行，不与 `-ExportWindows` 合用。使用本地原生房间，断开观察连接，避免离开参赛席被判投降。仅首局启用[断线探针](../modules/duel/Protocol/DisconnectExercise.cs)。

- `26-interrupt` 在接管 A2 等待操作且搭档配方大图打开时切断连接。核对旧票据失效，原组和接管方式保留，新局回复能推进并可离场。
- `21-interrupt` 在四 AI 第三回合抽卡阶段切断连接，待前端暂停并打开配方大图后交付断开通知。核对明牌收回、原阵容再战至正常终场、调整阵容恢复公开模式。
- 两项都检查无胜负、里侧卡遮蔽、焦点和三个窗口尺寸。另选同名加 `-620` 或 `-1760` 留存竖屏或超宽截图。此项不覆盖系统挂起或联网重连。

## 操作与断言

[开场对白检查](../apps/game/checks/dialogue_check.gd)在第一句确认后继续显示同一句，再翻到第二句，打开「台词回看」。列表里应只有上一句，当前句保持暂停。按返回后恢复到当前句，焦点回到回看按钮。`ReadingPacingTests` 另验 `LOG: false`、重新打开场景和玩家名替换。

在回看中点「从这里读」，第一句应停在第一次显式确认，自动阅读关闭。再点「跳过已读」应停在原先未读的第二句。[进度测试](../tests/EgoPro.Journey.Tests/ReadingProgressTests.cs)另验重启续读到第一句、过期操作和末句只结算一次。[片段与节奏测试](../tests/EgoPro.Content.Tests/DialoguePacingTests.cs)覆盖片段目录隔离和同拍停音清屏。

同一检查还会切换「自动」，退回登记后重开开场，点击「跳过已读」并确认到达第二句。自动计时应在回看中暂停，关闭自动后停止。用 [ReadingProgressTests](../tests/EgoPro.Journey.Tests/ReadingProgressTests.cs) 检查重启续读、手动结算、改稿、损坏书签和玩家隔离。


- [原生换牌演练](../tests/EgoPro.Duel.Tests/NativeShuffleTests.cs)让各席使用互不重叠的内存牌号。实跑明牌单打、明牌双打和公开双打，核对洗回、检索、洗手、盖牌重排、牌顶排序与再抽后的归属、盖牌遮蔽及回复计数。[协议回归](../tests/EgoPro.Duel.Tests/ProtocolTests.cs)另外冻结两次同张数的手牌，确认只刷新明牌，公开序号和发言不增加。
- [播放与监测](../tests/EgoPro.Duel.Tests/ArenaFeedTests.cs)用可控时钟核对反复挂起、恢复、故障清队和明牌房间结束后重开公开房间。[真人席交接](../tests/EgoPro.Duel.Tests/PlayerHandoffTests.cs)在等待回答时关闭本地连接，核对撤销等待与玩家主动退出分别处理，并保留先前已收的终场。

- 搭档保护的[原生四席用例](../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)用内存卡组固定空场发动，先改选结束回合，再同意 600 LP 费用，验证仅从 16000 扣到 15400，后续两张同名场卡另行应答。另测分支叠加数字的 900 LP 实扣、[多次换手](../tests/EgoPro.Duel.Tests/NativeGuardTests.cs)中的过期答复及扣费前后是否确实有已确认的连锁来源。[提议回归](../tests/EgoPro.Duel.Tests/PartnerProposalTests.cs)覆盖控制方、重复位置、固定素材和双份解放值。实机随机开局只记录确实遇到的提示，不能以单卡截图证明多选流程。

- 同调实机检查用 `-PlayDuel -Shots 25-synchro,25-extra,25-synchro-arrival,25-synchro-field`。显式指定 `25-synchro` 时，[检查脚本](../apps/game/checks/synchro_check.gd)在工坊对局之后改选星钢预组，按随机起手召唤或检索调整，最多开四次。核对锁定的调整、非调整候选和目标星级，选择后撤回，同一询问重新选择并确认，回到主要阶段检查实际落场的卡号与等级。用输出 `SYNCHRO OK / level` 判断本次命中的等级，四张图分别记录额外卡组预览、提交前、同调怪兽亮相和落场后悬停查卡。亮相的星光数量须与怪兽等级相符，悬停时核对详情卡名。多值组合与同卡五环另见[原生素材回归](../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)和[连锁回归](../tests/EgoPro.Duel.Tests/NativeChainTests.cs)。

- [场景操作](../apps/game/checks/prologue.gd)从标题进入大厅，核对新档默认全身图、三版轮换、热载、换人。龙宫包开启时检查纪念卡与怪兽卡切换、全身图与带效果版、窄屏翻页、焦点恢复、整组问候、个人会话和切回涂山。[原生卡名检查](../tests/EgoPro.Duel.Tests/RyuguTests.cs)检阅手牌、卡组与墓地的卡名、系列、融合卡名匹配和三人各限一张。确认自由牌组后试手返回，再开始故事。
- [工坊检查](../apps/game/checks/workshop_check.gd)验证预组首次打开的卡种顺序与无修改状态、移除后不能试手、离页保留草稿、撤销重做、跨区触摸拖动、纵滑不改牌、禁限表、筛选、收藏及详情和原画返回位置、非法 YDK 保留原稿、有效导入整步撤销与试手换框后返回。可选 `01e-workshop`、`01e-detail`、`01e-framed`、`01e-limited`、`01e-banlist`、`01e-rules`、`01e-filters` 或 `01e-ydk`。用内部样例调用粘贴按钮对应的导入函数，检查多表切换、缺卡查号、超限徽标、恢复包内限制和滚动位置。不会读写实际剪贴板。
- 加 `-Rendered -Shots 01e-pad` 时，[手柄检查](../apps/game/checks/workshop_pad_check.gd)注入 Godot 手柄事件，跨分栏操作，删加同一副本，滚动后查卡和返回，检查卡号、焦点、滚动位置及输入框隔离。每个所选窗口均需输出 `PAD OK`。实体手柄连接、按键映射和摇杆手感另验。
- `-Rendered -Shots 01e-library` 从大厅直接运行[牌盒检查](../apps/game/checks/deck_library_check.gd)，验证查找、切换分组、空白新组、打开与返回定位、确认出战。加 `,01e-recipes,01e-clients` 检查工坊配方、Mod 清单名称、三个客户端的普通目录和五份公共预组。隔离样例含同名同构筑，验证筛选后打开与返回定位，保存三张界面。这个入口到此结束，和故事、对战检查分开运行。
- 三个默认客户端都已安装且允许读取其普通卡组时，可设置 `$env:EGOPRO_CDB_SAMPLE='all'`，单独运行 `-Rendered -Shots 01e-library-live`。在隔离档确认来源并重载，核对完整 ID 序列、三端筛选、打开与焦点恢复。输出普通、WindBot、主卡至少 40 张且没有解析或缺卡错误的数量。只检查构筑入口，不运行脚本，不保存截图。
- 加 `-Rendered -Shots 01e-scale,01e-rules` 时，在 1440 × 810 的工坊另用一万条临时记录复用同一张缩图，拉到底部、切换列表并按末项附近的编号查卡，检查卡位回收与摘要。`01e-scale` 只输出 `POOL OK`，不保存样例截图。这个检查不包含大卡库读盘或独立插图的显存开销。文件读取与分区规则见[工坊禁限测试](../tests/EgoPro.Journey.Tests/WorkshopLimitsTests.cs)。
- 用 `-Rendered -Shots 01e-cdb` 运行[本地卡库检查](../apps/game/checks/local_catalog_check.gd)。在本次隔离目录[生成小型卡库](../tools/check_card_database.py)，用自有插图测试 PNG、JPG 和缺图，检查滚轮输入、末卡可达性和卡文检索，副卡中加入本地卡，查看 YDK、禁限详情、试手和开局确认，撤销后恢复。加 `01e-merged` 查看统一卡池。用 `01e-cdb-sources` 检查首次排序，`01e-cdb-order` [验证](../apps/game/checks/source_order_check.gd)三个客户端目录分别覆盖与复位、附加 `.cdb` 置顶、同号卡文优先、后备图和停用。加 `01e-clients` 可用隔离配方查看客户端卡组及三卡预览。检查再次进工坊与热载完成后是否直接显示本地卡片，断言前不能手动点「本地」。用 `01e-cdb-order,01e-cdb-loaded` 保留热载后右栏的画面。`01e-cdb-grid` 留网格画面，`01e-cdb-card` 留大图对照，`01e-cdb-pool` 检查右栏查卡、跨来源滚动位置恢复与横屏拖入副卡后撤销。数据库和缩图随本次临时目录清理。另见[只读校验](../tests/EgoPro.Duel.Tests/LocalCardDatabaseTests.cs)和[混合草稿测试](../tests/EgoPro.Journey.Tests/WorkshopLocalCardsTests.cs)。
- 加 `-Rendered -Shots 01e-cdb-art,01e-cdb-grid` 时，[连续滚动检查](../apps/game/checks/catalog_art_check.gd)以项目插画制作 60 张独立小图和两张缺图记录。横屏往返滚动后核对纹理内容、缩图尺寸、缓存上限与再次访问。各窗口检查网格切换、等待搜索时的焦点和原图读取失败后的缩图回退。另验超过单批容量的 130 个请求、低内存通知和缩图缓存预算。`estimated_bytes` 按缩图尺寸估算，不含可见卡片、上传和解码中的图像。输出 `ART OK` 的 `median_us` 和 `worst_us` 仅计十次跳转时在主线程内更新可见卡位的耗时，单位为微秒，不含后台解码、最终显示及测试回读。临时库与图片在本次验证结束时清理。
- 本机已有至少 13 张可用卡的合法样本时，可给当前测试进程设置 `EGOPRO_CDB_SAMPLE` 为明确选择的绝对文件路径，单独用 `-Rendered -Shots 01e-cdb-live` 检查真实文件首次载入和连续滚动。也可将变量设为 `mdpro`、`ygopro` 或 `ygopro2`，逐一验证[对应来源](../modules/decks/README.md#本地卡库)，也可设为 `all` 同时导入三个本机安装版，检查逐库统计、右栏卡池、首屏缩图、滚动至末卡与切换视图时的位置恢复。真实卡库只输出统计，不记录路径、卡名、正文和画面，不能和样例卡库检查混跑。
- [来源偏好](../tests/EgoPro.Journey.Tests/LocalSourcePreferencesTests.cs)和[文档读库](../tests/EgoPro.Duel.Tests/LocalCardDatabaseTests.cs)使用模拟系统授权地址测试平台隔离、错误地址、权限丢失和内存 SQLite。[卡图包](../tests/EgoPro.Duel.Tests/LocalCardArchiveTests.cs)检查按编号读取与边界。Android 设备仍需独立验证系统选择器、取消授权、重启、撤权后重选和真实图库的内存占用。
- `-Rendered -AllLayouts -Shots 06-table` 查看横屏、竖屏和超宽屏的街区练习桌。用 `-PlayDuel -Shots 27-challenge,27-result,27-return` 单独运行[借组实机检查](../apps/game/checks/challenge_check.gd)。试抽和重抽后查看主卡，返回练习桌，第一次借组中途离开，第二次使用当前询问应答至正常终场。核对战果、余额、密封包、原任务和重载后不会重复发奖。输出 `PLAYER OK / challenge` 记录实际胜负、回合和奖励。另用[结算测试](../tests/EgoPro.Journey.Tests/ChallengeSettlementTests.cs)和[借组流程测试](../tests/EgoPro.Journey.Tests/BorrowedMatchTests.cs)复验零 DP、跨日、首次与重复获胜、写锁和迟到回执。
- `-PlayDuel -Shots 29-personal,29-missing,29-stock,29-return,29-replay` 运行自组实战。副卡先计划一张未持有的卡，确认不能保存与出战。经卡店买拆一包，返回原草稿撤回计划，加入能用的新卡并保存。若全包均已满编则改洗牌。检查实战返回、存档重载、逐步回放、跳至末帧与回到同一任务，输出 `PLAYER OK / personal`。加 `27-challenge` 可连续跑借组与自组。另用[持有量及独立首胜](../tests/EgoPro.Journey.Tests/StoryDeckTests.cs)和[回放遮蔽](../tests/EgoPro.Duel.Tests/PublicRecordingTests.cs)核对未抽到目标、跨角色、零 DP、重复结算和串场。
- `-Rendered -Shots 28-shop,28-odds,28-open,28-all,28-inventory` 运行[卡店检查](../apps/game/checks/booster_check.gd)。需要同时核对竖屏和超宽屏时加 `-AllLayouts`。从练习桌进店，浏览概率与卡文、取消报价、购买存放、拆密封包、翻卡、汇总、重播，再看收据与库存并返回原任务。进入自组工坊打开持有清单，再切回借组。可追加 `29-editor,29-owned` 保留窄屏与超宽图。看到 `PACK OK / 5 cards / 9920 DP` 后继续跑完故事。只留横屏关键画面和竖屏柜台、全览。另用[库存测试](../tests/EgoPro.Journey.Tests/PackInventoryTests.cs)和[柜台测试](../tests/EgoPro.Journey.Tests/BoosterCounterTests.cs)核对首胜赠包、直接购买拆包、同包重复、余额不足、写入失败、跨档和重载。
- `-Rendered -Shots 28-batch,28-retail,28-hand` 走[卡店短流程](../apps/game/checks/retail_check.gd)，可加 `-AllLayouts`。开局取消 5 包，星钢进价 300、预算 380，试挂 450 后降价成交，毛利 80。代班后存入 10 包、从库存拆 50 张、任点第 5 张、换包、查末张后返回滚动位置、汇总并重播。检查 `RETAIL OK` 和 `PACK BATCH OK`。单跑 `28-batch` 时，10,000 DP 加代班 200 DP，买十包后余 9,400 DP。可选 `28-line,28-seal,28-bulk,28-deal,28-sold` 留图。与 `28-shop` 合用时，成交后先花 80 DP 验证单包，再走十包流程，按进店余额核对。
- 单独用 `-Rendered -Shots 28-boxes,28-theme,28-source,28-unbox` 走[个人补卡](../apps/game/checks/collection_check.gd)，可加 `-AllLayouts`。买存星钢黎明后切回主包，确认不能跨款拆库存。拆主题包后从故事缺卡进入随机与固定来源，预组先买存并取消拆组，确认仍缺卡。拆组后恢复副卡位、列表滚动、排序、筛选和搜索并保存。散卡合计 48 张，重看主题包仍为 4 张。加选 `28-catalog,28-decks` 查看横幅，300 条临时目录只验证滚动到末尾与节点回收。加选 `28-funds,28-cart,28-order` 检查调试资金、跨分类勾选、改量、取消和整单密封入库。购物车与付款重试另测 [CheckoutTests](../tests/EgoPro.Journey.Tests/CheckoutTests.cs)。成功输出 `COLLECTION OK`。测试商品换序、停售与读档见 [MultiBoosterTests](../tests/EgoPro.Journey.Tests/MultiBoosterTests.cs) 和 [PersonalBoxTests](../tests/EgoPro.Journey.Tests/PersonalBoxTests.cs)。
- 单独用 `-Rendered -Shots '28-singles','28-display','28-sale'` 走[散卡店检查](../apps/game/checks/singles_check.gd)。首日从 10,000 DP 起步，买两张 90000305，卖给供应商一张再按 4 DP 回购，余额应为 9,640 DP。上架一张，溢价 207 超出预算，调回 180 后取消收款，陈列和余额应不变。确认成交后应余一张、9,820 DP，展柜清空，营业额 180 DP。可追加 `28-buy` 和 `28-haggle` 查看买入目录和顾客的超预算反应。另测 `SingleTradeTests`、`ShowcaseTests`、`DisplayCounterTests` 核对部分回购、同号日限、草稿保护与读档。
- 批量上架单独运行 `-Rendered -Shots '28-list','28-rack'`。买入并拆开星钢预组，补选每款一张，按编号筛选后多加一张，清除筛选仍保留全部勾选。提交后滚到最后一格撤下，余额应不变。调试版另用 `-Rendered -Shots '28-full'` 从隔离档领取测试资金，买入并陈列 999 张同号卡。点第 999 格收款，其余 998 张当日均应从「可成交」中消失。存档失败与重载用 `DisplayCounterTests` 和 `ShowcaseTests` 核对。
- P3 的短路线分别用 `-Rendered -Shots`。同一行中的截图可同跑，各行从独立角色开始。
  - `30-housemate-talk,30-housemate-memory` 检查入住、私人卧室拦截、厨房相遇、中途关闭、重读和告别。
  - `30-friends,30-hayate` 检查同一天两次预约、读档和两次入座。另用 `-PlayDuel -Shots '27-challenge','27-result','27-return','27-hayate'` 实际赴约林飒，取消后重开、核对首胜及重载后的计分纸。
  - `30-friday,30-after-table` 旁听周五试牌，次晨再约。用 `DistrictJourneyTests` 验证没看见、跳过、改时和取消。
  - [街区日历](../apps/game/checks/outing_check.gd)用 `30-outings,30-harbor,30-pier-talk,30-promenade,30-idle,30-cafe`。首月列表应有 13 场，含第 5、12、19、26 天的周五试牌。确认预览不写档，查看时刻表、旁听双人对话、读档过夜、次日邀约提到昨天的事。再看招募与偶遇，区分上午闲聊和下午复盘。用 `OutingTests` 核对改期与跨年替换，`LeisureTests` 核对闲逛、值班和返家。
  - `30-expansion` 扩建、装修、跨层换房、收租与读档。结合 `ApartmentExpansionTests` 核对费用和失败回滚。
  - `30-annex,30-buildings,30-relocate,30-venues,30-venue-income` 检查[楼栋与店面](P3.md#楼栋街坊与一楼商铺)。核对取消、主楼 204 迁至附楼 204、开店和换日后重载。房租 30 DP，商铺净收 24 DP。用 `BuildingTests` 复验租约、收据和信箱位置。
  - `30-neighbors,30-neighbor-return` 核对街坊申请、长期免租、外出时不能协商、14:00 返家后重新签约与次晨读档。`NeighborTests` 另验 175 户房号、钱包和跨月经营。
  - `30-rent-desk` 单独核对退租街坊上午在主楼补交 25 DP，附楼无收款入口。昨夜实收保持 360 DP。另跑 `30-rent-partial,30-rent-empty` 核对 99 DP 欠款分两次收取，首次补交 74 DP 后不能重复收款。
  - [满租回归](../apps/game/checks/full_house_check.gd)单独用 `-Rendered -Shots '30-full-house','30-full-reload'`。逐户签约后从附楼 20 返回主楼，查看对账并走完三个时段，重载后核对 175 份账目、房租和商铺净收。日志各采样 120 帧空房和满租主楼页面的实际帧间隔，另记录切楼与确认过夜从点击到首帧绘制完成的墙钟耗时。后两项为单次观察，包含写档与绘制开销。
  - `30-expiry` 核对两栋各两户同日到期。睡前显示四户，分栋各显示两户。连续六晚确认后再打开，键盘焦点仍应落在「取消」。
  - `30-arrival,30-counter` 两位买家分别询价、放弃、过夜、备货、上架。选择普通柜台，取消，再切回清芷，确认只有她的求购已交货。用 `ShopInquiryTests` 核对同号日限、买家预算和收款复查。
  - `30-reserved,30-restored` 将唯一副本放进故事工坊副卡组，未保存返回。街区与散卡店到货数应同时变为 0。移出草稿后，两处恢复为 1，余额不变。
- 多日行为可按需单跑 Journey 的 `NeighborhoodMonthTests` 和 World 的 `CityScaleTests`、`IdleClockTests`。分别核对实际星辉城跨月收支、多档切换、合成街区千户跨年和空闲决策时钟。[Arch 对照](../labs/arch/README.md)只用于独立模拟测量。
- [街区检查](../apps/game/checks/district_check.gd)单独运行 `-Rendered -Shots '30-district','30-talk'`。核对预览无写入、同日改约、同地相遇、送货推进时段、下午到店接客、读档、傍晚远程询价、白栞入座和次晨回家。可追加 `30-preview`、`30-street`。用 `DistrictJourneyTests` 复验周末、行程错误和对话中途续读。
- 跨日单独运行 `-Rendered -Shots '30-makeup','30-tomorrow','30-reunion'`。约好 14:00 后等到 18:00，确认错过才补约明日。退出、读档、睡觉，到店后明确入座。用 `PracticeInviteTests` 核对提前改期与事后补约的差别、取消补约、排班冲突和跨周末的地点变化。
- [营业检查](../apps/game/checks/shop_hours_check.gd)单独用 `-Rendered -Shots '30-business','30-yesterday'`。拆星钢预组并上架，手动成交一笔后开启自动营业。对照两位顾客「在看」的卡名和报价，推进到下午并复核入账、关停、重载和库存。再开店到次晨，复核昨日明细及今日开关。可加 `30-till`、`30-open`、`30-closing`。用 `ShopHoursTests` 核对中途改价、写档失败重试、同号日限、构筑偏好、收藏上限、租金入账和下次公开到店。
- [自动经营](../apps/game/checks/automation_check.gd)单独用 `-Rendered -Shots '30-auto','30-refill','30-funds'`。取消后重开，设每日自动出售、卡包和预组补货，日上限 400 DP。上午卖包 100、补包 80，下午卖盒 380、补盒 300。次日检查昨日两笔、柜台净收 100 DP、今日采购归零和持续营业。切换「收支明细」核对手动进货和个人买包，余额从 10,000 变到 9,720 DP。用 `ShopAutomationTests` 与 `ShopRestockTests` 检查库存、草稿、手动补齐与撤柜、可用余额和写档失败重试。
- [店员排班](../apps/game/checks/staff_check.gd)单独用 `-Rendered -Shots '30-staff','30-duty','30-handover','30-repeat'`。核对取消聘用、手动模式代售、店内和街区顾客、当班活动禁用、两笔销售与一笔工资、次日复用。人在家中时从地图打开营业簿，保存后仍能解聘，撤销未结班次且不改昨日工资。领域用 `StaffScheduleTests`、`ShopRosterTests` 和 `ShiftSalesTests`。
  - 另用 `-Rendered -Shots '30-unfunded','30-staff-warning'` 将现金全部用于还款。给白栞排早班，检查保存前的工资预警和交班后的未出勤记录，工资与营业额均为零。
- [签约与仓储](../apps/game/checks/estate_check.gd)单独用 `-Rendered -Shots '30-sign','30-estate','30-basement','30-warehouse'`。追加 `30-direct,30-purchase` 查看店主货架和进货页。自定义两处名称后用十万档，取消一次还款，改店名并结清物业欠费。走廊下 B1 买两包，调一包上架，读档后从店内复查 96,840 DP 和两处存量。定向跑 `EstateTests`、`WarehouseTests`。
- 免租与协商用 `-Rendered -Shots '30-free-rent','30-negotiate'`，检查长期免租、报价、撤回、改价与确认后重载。住户外出和已值班时不得开始收费。
- [居民对账](P3.md#居民钱包与租金对账)单独用 `-Rendered -Shots '30-accounts','30-settle','30-rent-visit'`。核对白栞与林飒同时入住、改选取消、当面补交、退租后现场相遇与免除。应收 2,000，实收 1,200，分两天各补交 60，余下 680 免除。配合 `ResidentWalletTests` 核对写入失败、读档、虚报金额、按人留账和消费预留。
- [涂山公寓](../apps/game/checks/housing_check.gd)用 `-Rendered -Shots '30-housing','30-rent','30-checkout'`。从 201 预览，抵达后取消林飒的邀请，确认白栞入住，取消退租、读档、现场见面和外出。取消换房后把白栞调到 208，再邀请林飒住进 202。第 6 天累计 150 DP，从今日行程的收据预览，确认人物仍在家。到场只给白栞续租，第 8 天林飒退房，昨夜 30、累计 210、今夜 15 DP。可加 `30-tenant,30-away,30-statement,30-last` 检查在家、外出、行程和睡前提醒。只改基本相遇时省去 `30-rent,30-checkout`。用 `ApartmentContentTests`、`ApartmentRentTests` 和 `HousingTests` 覆盖房源、入住、201 保护、租金、换日写入失败重试与角色隔离。
- [店主货架检查](../apps/game/checks/goods_check.gd)单独用 `-Rendered -Shots '30-goods','30-made','30-all-goods'`。隔离角色购买五包，取消后重试上架，改价、卖一包、退四包。个人盒装转售后撤回拆组，在故事工坊保存含副卡的 45 张配方，查看卡表、装盒、取消并重试收款，再进货售出一盒预组。核对营业簿三笔实收和余额，自动选购、写入失败及读档见 [ShopGoodsTests](../tests/EgoPro.Journey.Tests/ShopGoodsTests.cs)。
- [零售存档](../tests/EgoPro.Journey.Tests/DeckRetailTests.cs)核对每日限额、多货号、停售、调价、跨档、伪造和写盘失败。用 [RetailCounterTests](../tests/EgoPro.Journey.Tests/RetailCounterTests.cs) 验证确认页锁定及重复提交。改变 [ERC 零售配置](../content/projects/starcity/data/retail/)后，定向执行 `EgoPro.Content.Tests` 的 `FullyQualifiedName~RetailProduct`。
- 经涂山契约，用按键事件输入「千帆」，选女性和星咏契约。浏览主卡与额外卡、取消邀约后再次完成、确认跨日、回大厅读档，完成另一次邀约与卡店代班，收齐线索后回信。确认能继续游戏和重看回信。正常结束日志包含 `GAME FLOW OK`。
- 单独运行 `-Rendered -Shots 17-ending` 从新档进入街区。首日送货，次日配牌、请白栞喝可可并寄信，第三天在 201 拆信。返回大厅后经手记和继续游戏复验重读。两种结尾的写入与读档另见 [LetterTests](../tests/EgoPro.Journey.Tests/LetterTests.cs)。
- Windows 检查要求只有一份新角色档案，第二天寄信，第三天拆信后核对 840 DP、`lyra_magica`、`sail` 和 `PendingReplyDay == 0`。观战另用空目录，要求三次正常终场并输出 `AI WATCH OK`，不应新建故事档案。
- 需要看节奏时，在 `-PlayDuel` 下显式指定 `-Shots 25-motion,25-candidates,25-position`。录制片段需要本机 FFmpeg 和 libx264。`25-motion` 从首次猜拳开始保存最长 12.4 秒、960 × 540、30 帧每秒的无声实录到 `matches/25-motion.mp4`。中间流随隔离目录回收，普通验证与通配截图均不录制。加上 `25-fast` 可在 2× 下运行，检查「减少动效」优先级、桌面倍率按钮、F 键切换与重载，成功输出 `SPEED OK`。同场指定 `01-speed` 可记录大厅设置。
- 要看对手回合，显式指定 `-PlayDuel -Shots 25-enemy,25-target,25-destroy,25-damage,25-report,25-recall`。真人从工坊带牌上桌，正常结束回合，等待 WindBot 操作后返回主要阶段。看 `CUE /` 的实际顺序、`TIMING OK`、`REVIEW OK` 与 `OPPOSITION OK`。加 `25-mark` 检查场上已确认的实例。加 `25-step` 要求遇到一次真实发动，验证暂停、旋转、来源效果查阅、战报无后续剧透、单步与恢复，成功时输出 `STEP OK`。`25-step-620` 可选留竖屏截图。随机起手、先后攻和 AI 选择会影响能触发的事件，截图只记录实局出现的环节。
- 选 `25-dialog` 从下一次对方抽卡阶段开始录制口上。`24-rival`、`25-player`、`25-draw`、`25-enemy` 分别截取换人、默认查卡、对手回合、对手发动。观战用 `21-away` 截取单打 B1 抽卡发言，用 `21-line` 截取四席发动发言，检查头像取景和两行台词的空间。选 `25-reaction` 可在对手发动预组中指定的取对象破坏魔法时录制一次，复用同一 FFmpeg 编码与清理流程。该局没有触发则没有视频。`25-motion`、`25-dialog` 和 `25-reaction` 每次只选一个录像。[原生破坏场景](../tests/EgoPro.Duel.Tests/NativeResolutionTests.cs)和[原生多选场景](../tests/EgoPro.Duel.Tests/NativeSelectionTests.cs)在内存构建独立测试牌组，保证规则验证不靠随机抽到某张预组卡。
- 手工调试前将 `EGOPRO_GAME_SLOTS` 设为本次新建的独立目录。手工截图需同时设置目录 `EGOPRO_GAME_SHOTS` 和以逗号分隔的图片名 `EGOPRO_SHOT_NAMES`，`EGOPRO_TEST_ARENA=1` 只运行观战分支，设为 `player` 时只运行真人席检查。不要在个人进度上复验。
- 选择机甲卡组，在试手的额外卡组查看黎明裁决者。核对两段效果是否各有对应的条件、编号和换行，白底同调卡上的文字需有深色衬底。切换查看魔法和陷阱时，核对属性字、速攻标记和卡种底色。切换星阶有无、长短卡名和三种版式，确认 Ego 题名居中，RD 题名左对齐、星阶移到插画左下。用 `rd_framed`、`rd_full`、`rd_full_rules` 截取相同试手卡的放大图，`rd-album-full` 检查龙宫立绘。加 `rd-duel` 让真人席与观战检查保留 RD 全身图。检查画窗圆角、上下渐变和底印间距。
- 卡面走查可用[自我共鸣构筑](../content/projects/starcity/data/free_decks/01_ego_resonance.erc)。试手打开主卡组第一张与额外卡组第一张，按「全身图版 → 全身图带效果版 → 卡框版」切换同一张卡，再查看放大与原画，检查双刻度、灵摆与怪兽效果、左下右下两支连接箭头、底印和返回焦点。重新启动同一隔离档案目录，确认样式偏好保留。
- 自由单打进入 WindBot 对局，确认拖动、选区、连锁策略、战报、撤销与结算返回。灵狐放在灵摆区时只点亮灵摆效果，召唤检索时只点亮怪兽效果。连接召唤巡隼后检查箭头与 ATK、LINK 值。未发动的段落维持原编号，换回合移除勾选。这些步骤独立于默认序章与 AI 观战。
- 还要人工查看图文遮挡、点击范围和返回路径。桌面竖屏和注入的中文按键无法验证手机软键盘、输入法候选栏、旋屏、触控惯性或真机性能。手柄、200% 字号和各主题也需分开记录。其余待迁移项见[设计保留清单](DESIGN_CONTINUITY.md)。

## 星讯与家庭第一周

使用 [家庭检查](../apps/game/checks/family_check.gd) 的隔离新档，每条路线单独运行。第一条从卧室按 Y 打开星讯，按 E 切换到林飒，进入试牌邀约后返回。在 201 客厅确认 Esc 保留填写内容，随后登记，早餐后到周三取消一次回复，再实际答应。预览卡店时不允许入座，赴约后点读、读档、翻面、重看均不能重复写入。

```powershell
./tools/verify.ps1 -Godot godot -Rendered -Shots '40-family','40-contacts','40-breakfast','40-invite','40-seat','40-together','40-album'
dotnet test tests/EgoPro.Journey.Tests -m:1 --filter "FullyQualifiedName~FamilyTests|FullyQualifiedName~PracticeInviteTests"
```

| 单独传给 `-Rendered -Shots` 的参数 | 验收点 |
|---|---|
| `'40-watch','40-album'` | 听她的想法，陪她旁观，画背面保留陪看留言。 |
| `'40-decline'` | 提前婉拒，到周六只听她转述。 |
| `'40-ignored'` | 一直没有回复，周六未记录承诺、拒绝或失约。 |
| `'40-missed','40-warning','40-repaired'` | 睡前提示，失约后道歉、另约、到店，加载原画和追加的留言。 |
| `'40-counter','40-conflict'` | 在家庭登记和确认两步切换联系人，保留输入并撤回待确认操作。两条求购与到点约定同时出现。先取消配牌委托，检查时间、DP 与赴约资格，再确认委托，检查收益和失约。 |
| `'40-reschedule','40-map','40-seat'` | 改至周五下午，等到下一时段前可以查看约定，仍能准时到场。 |
| `'40-saturday'` | 改至周六下午，次日读档后核对相册。 |
| `'40-history','30-outings'` | [旧港旁听](../apps/game/checks/outing_check.gd)后次日看白栞的星讯，核对亲历状态。家庭线保持关闭。 |

### 她挑的第一张牌

[看牌检查](../apps/game/checks/family_card_check.gd)沿用家庭首周的登记与早餐。下列路线各用一份隔离档。前三条分别选择画卡套、摆牌和念卡名，其中摆牌和念卡名刻意选与她兴趣不同的回应。

```powershell
./tools/verify.ps1 -Godot godot -Rendered -Shots '42-away','42-kitchen','42-hand','42-check','42-card','42-note','42-album','42-reload'
./tools/verify.ps1 -Godot godot -Rendered -Shots '42-school','42-lounge','42-play','42-note'
./tools/verify.ps1 -Godot godot -Rendered -Shots '42-room','42-voice','42-note'
./tools/verify.ps1 -Godot godot -Rendered -Shots '42-repair','42-album','42-reload'
dotnet test tests/EgoPro.Journey.Tests -m:1 --filter "FullyQualifiedName~FamilyCardTests"
```

第 8 天在卧室先验证不能隔空看牌。画卡套走寻人去厨房，摆牌先核对上学时段再等到 18:00 在客厅相遇，念卡名则等到第 13 天周六 14:00 去卡牌房。Esc、切页、切换联系人、取消与关窗都不写档。确认一次后核对牌名、三句对白的表情、时间和余额，再做本周创作。第 15 天返回主界面读档，从首周明信片背面翻出原牌。核对原留言、当日选牌理由与回应，点读结束不能再次写档。

第四条路线先失约，第 8 天道歉并陪她看牌，第 13 天赴补约。读档后检查原失约留言、补约追加的一行和夹入的牌是否同时保留。

### 亲子双打

[实机检查](../apps/game/checks/family_deck_check.gd)沿用看牌路线。每行单独跑一次，先在第 8 天挑牌，第 15 天回到卧室读档。到厨房后先检查初稿、预览与撤销，再确认建议，重读不重复写档。检查阵容时须看到她实际保留的版本，默认焦点在「再想想」。

```powershell
./tools/verify.ps1 -Godot godot -Rendered -Shots '43-deck','43-recipe','43-choice','43-answer','43-lineup','43-table','43-return'
./tools/verify.ps1 -Godot godot -Rendered -Shots '43-swap','43-scene','43-answer','43-partner','43-finish','43-reload'
./tools/verify.ps1 -Godot godot -Rendered -Shots '43-hand','43-sample','43-elsewhere','43-school'
./tools/verify.ps1 -Godot godot -Rendered -Shots '43-listen','43-final','43-finish','43-rematch','43-return'
```

默认提出换牌建议，她保留初稿。`43-swap` 从示范出牌的早餐开始，她采纳建议。`43-hand` 看五张样牌，回家后另验异室指路和上学时段。`43-listen` 听她自己决定。三种分支开关分开使用。

默认在首个玩家询问时确认离开。`43-finish` 走到原生终场，须看到 A2 持牌期间只显示牌背、结算留言和 `FAMILY TAG OK`。`43-rematch` 从终场再开一局，核对新会话和旧留言清除后离开。所有路线都要回到创作簿，重新读档核对原牌、定稿日、时钟、余额和首周相册。

[组牌测试](../tests/EgoPro.Journey.Tests/FamilyDeckTests.cs)核对解锁日期、禁限、替换张数与坏档。[借组测试](../tests/EgoPro.Journey.Tests/FamilyMatchTests.cs)核对提前或异地开局被拒、预览数组与缓存隔离、练习前后档案文件逐字节一致。

### 纸船社的第一期

每条命令独立开档，从首周厨房走到出刊次日读档。出刊前无需挑纪念牌或组牌。

```powershell
./tools/verify.ps1 -Godot godot -Rendered -Shots '44-club','44-check','44-calendar','44-preview','44-now','44-cafe','44-seat','44-seen','44-issue','44-reload'
./tools/verify.ps1 -Godot godot -Rendered -Shots '44-play','44-club','44-issue','44-reread'
./tools/verify.ps1 -Godot godot -Rendered -Shots '44-heard','44-club','44-cafe','44-screening','44-issue','44-reload'
./tools/verify.ps1 -Godot godot -Rendered -Shots '44-delayed','44-calendar','44-issue'
./tools/verify.ps1 -Godot godot -Rendered -Shots '44-conflict','44-restored','44-cafe','44-reload'
./tools/verify.ps1 -Godot godot -Rendered -Shots '44-room','44-wall','44-home','44-spread'
```

[纸船社检查](../apps/game/checks/family_club_check.gd)默认走画画、鼓励投稿与现场旁听。`44-play` 切到试牌、听她讲完与旁听，`44-heard` 切到讲述、不回应、到场后取消旁听并直接睡觉。核对第四周才开放、确认默认取消、日历预览不移动、到场不自动亲历、读档后刊末回应与记忆一致。翻页重读不写档，日志含 `GAME FLOW OK / paper club`。

`44-delayed` 在第 21 天晚间先约好第 27 天去卡店补约，再看到纸船社顺延一周。第 34 天按新日期旁听。次日核对首周原画仍记失约、补约已兑现、合刊记亲历。

`44-conflict` 第 26 天把白栞的试牌改到次日下午，星讯暂列第 34 天出刊。一起完成本周作品，再取消试牌，`44-restored` 应恢复为第 27 天。检查合刊选题、共同作品和出刊后的回忆都独立保留。

第 27 天咖啡馆同时有月末赛和纸船社。`44-cafe` 核对两个活动各自的按钮，点女儿立绘也能旁听。`44-screening` 先完整旁听月末赛，确认时间仍为 14:00，月末赛已记亲历，纸船社仍待选择。搭配 `44-heard` 验证两件事分别记录。

附加 `44-room` 后，[相框检查](../apps/game/checks/family_room_check.gd)先确认未挑牌时不能挂这张牌，取消布置，再去厨房挑牌。回卧室摆齐四件，撤销、拖动、保存、重载，再逐个点相框。`44-spread` 在下周一新增牌组页后直达内页，关闭后焦点回到相框，回看不增加修订号。日志应有 `ROOM MEMORY OK`。解锁时机、跨档伪造与库存保护见 [FamilyDecorTests](../tests/EgoPro.Journey.Tests/FamilyDecorTests.cs)。

### 第二周和成长手记

使用[创作簿检查](../apps/game/checks/family_life_check.gd)，每行从独立档开始。默认检查从 201 登记、早餐到第二周，验证同室才能一起做作品、按 Esc 或切换联系人及页签会撤回确认、提交只写一次、重看不写档、退出再读档、工作日和周末的不同去向，以及第三周的新选项。另用[家庭日程测试](../tests/EgoPro.Journey.Tests/FamilyLifeTests.cs)核对满房同住、周中换季和存档校验。

```powershell
dotnet test tests/EgoPro.Journey.Tests -m:1 --filter "FullyQualifiedName~FamilyLifeTests|FullyQualifiedName~FamilyTests|FullyQualifiedName~PracticeInviteTests|FullyQualifiedName~HouseholdTests"
./tools/verify.ps1 -Godot godot -Rendered -Shots '41-quarter','41-daughter','41-art','41-done'
```

| 单独传给 `-Rendered -Shots` 的参数 | 额外验收点 |
|---|---|
| `'41-away','41-kitchen','41-week','41-art','41-done','41-first','41-season','41-school','41-lounge','41-cards','41-renew'` | 从卧室直达厨房不改变时间，画纸船并翻看原相册。下午上课，傍晚回客厅，周末在卡牌房。 |
| `'41-play','41-housemate','41-daughter'` | 首周从养女立绘进入早餐并选演示，次周陪她摆牌。与白栞同在厨房时，关闭星讯后焦点回到原按钮，仍能独立打开和关闭室友对话。 |
| `'41-voice','41-other'` | 首周倾听，次周从解说改选另一项。重看、计数与读档都跟随实际选择。 |
| `'41-repair','41-first'` | 答应后缺席，直到第二周才道歉。周六 14:00 在卡店兑现，原画留存并补上一行字。 |
| `'41-quarter'` | 从首日点到第 91 天，上一季有一次陪伴，新一季从零开始。再读档，核对完整的作息与手记。 |

## 公开演出与单步

- `-PlayDuel -Shots 33-3d,25-flat` 在[真人试战](../apps/game/checks/player_check.gd)检查 Phantom Camera 对局机位和 32 个实际投影中心，再按视角键循环一次，确认原询问没有提交。`25-step` 另比对侧栏和已播放日志，`25-player-800`、`25-player-1760` 分别检查 4:3 与超宽横屏。旧竖屏探针 `25-player-620` 仅按显式请求运行。
- `-PlayDuel -Shots 37-motion` 连续录制至结算开头，最长 17 秒。检查交锋时[背景音乐](../apps/game/features/duel/music/)在播、结算后淡出停止。要求前两次命中各扣血一次，接着蓄力、终击、LP 归零。`matches/37-motion.mp4` 使用[实际声点、音量和音高](../apps/game/checks/clip_audio.gd)与配乐起点[离线混音](../tools/mix_battle.py)，不采集系统声音。`-Rendered -Shots 34-theme,34-sound` 检查音效与音乐开关并验证重载。`28-shop` 同时确认付费一次、拆封和翻牌，回看不能再触发购买。
- `-WatchAi -Shots 32-watch,32-attack` 走[真实单打](../apps/game/checks/watch_cue_check.gd)，从公开发动卡进入详情，检查关闭后停留在同一进度。确认音乐循环开启，观战暂停和单步时冻结，变速恢复后音高不变。另在破坏、离场或伤害时单步，必须先停到该事件结束后的盘面。变速至终场核对共享 LP。`32-attack` 只在宣言时留图，可加 `32-strike` 查看实际交锋。可加 `32-enter` 在第一张公开登场卡放大时暂停，检查切换三次视角后仍停在同一进度，再单步落场。`33-watch` 在 `32-watch` 流程中遇到第三回合起至少两张公开场牌时留图。
- `-WatchAi -Shots 32-safe` 用 2000×900 窗口模拟左侧 81 像素挖孔，暂停在真实发动帧留图，再将挖孔切到右侧。检查桌垫和效果横幅铺满屏幕，查卡、战报、返回与播放控件留在安全区。可加 `32-enter,33-watch` 检查登场和常规牌桌。`-PlayDuel -Shots 32-safe,37-aim,37-strike,37-direct` 用同样的左侧避让核对点选与拖拽。测试只模拟页面范围，不代表 Android 真机已验。
- `-PlayDuel -Shots 37-aim,37-strike,37-damage,37-declare,37-direct` 运行[战斗演练](../apps/game/checks/battle_check.gd)。编辑器用[隔离卡组](../apps/game/checks/BattleExercise.cs)摆阵。先瞄准再取消，拖到两只同名怪兽中的第二只，点选下一次攻击，最后切到 3D 直攻。检查暂停、跳过后镜头与攻守双方归位、伤害 2200 / 2200 / 3600、终场 LP 8000 / 0。可选 `37-alert` 查看警报，`37-charge` 查看最后一击的蓄力，`37-break` 查看破坏前的裂纹，`37-finish` 查看确认归零的伤害。
- `-PlayDuel -Shots 25-origin,25-step,25-target,25-destroy,25-damage` 查看公开发动场格、来源、对象及结果。只在实际出现时截图。`25-chain` 另跑，核对无效与处理顺序。

## 混编观战

- `tools/verify.ps1 -Godot $Godot -Rendered -Shots 01e-library,01e-clients,35-lineup,36-picker,36-watch` 使用隔离样例库，对比自由决斗和观战的牌组 ID，检查四席来源、取消授权和切换单双打后的阵容。分区有误的样例牌组应保留在列表里，显示原因并禁用确认，退出后原席位不变。样例不执行客户端 Lua。检查备战外观时按需追加 `35-start,35-hover`，两张分别记录「开始决斗」初始焦点和悬停，图标及文字与底色必须有明显反差。`35-tag` 和 `36-single` 分别记录搭档双打与观战单打。
- 桌面端设置 `$env:EGOPRO_CDB_SAMPLE='all'` 与 `$env:EGOPRO_TEST_MIXED_WATCH='mdpro'`（也可用 `ygopro`、`ygopro2`），单独运行 `tools/verify.ps1 -Godot $Godot -WatchAi -Shots 36-mixed`。只指定自己信任的安装。[观战检查](../apps/game/checks/mixed_watch_check.gd)跑完两席公开和四席明牌，核对同组独立席位、手牌权限、终场清理和再战重新确认。只输出汇总，不保存客户端卡图。原生层用相同来源变量，筛选 `FullyQualifiedName~MixedWatchKeepsSeatsSeparate`。
- 离场演出用 `-PlayDuel -Shots 25-step,25-destroy,25-target,25-route` 核对发动方、目标、去向与伤害顺序。

## YGOPro2 观战

只在可信的桌面安装上运行。可为本次命令指定 `EGOPRO_YGOPRO2_WATCH` 为 YGOPro2 根目录，游戏检查默认取本机安装。使用 [观战检查](../apps/game/checks/ygopro2_watch_check.gd) 的隔离档案。

- `tools/verify.ps1 -Godot $Godot -WatchAi -Shots 31-ygopro2-pick` 只看选阵、牌盒、筛选、取消授权和恢复原阵容，不运行 Lua，不截卡图。
- `-WatchAi -Shots 31-ygopro2,31-ygopro2-tag` 分别完成两席公开和四席明牌对局。可单独指定一项。核对明暗卡、席位、外部牌组、公开 LP 和终场清理，截图时隐藏含客户端卡图的牌桌。
- [原生用例](../tests/EgoPro.Duel.Tests/LocalWatchTests.cs) 要求设置上述变量且已安装 BlueEyes、OldSchool、DarkMagician 和 CyberDragon 四副公共预组。筛选 `FullyQualifiedName~YgoPro2PresetsPlaySingleAndTagWithoutPackCards`。这里只验证指定组合，不能据此推断每个执行器都能完成任意卡组的对局。

## 本地试战

- 用 `-Rendered -Shots 01e-library,01e-clients,35-select,35-lineup,35-tag` 检查「我的卡组 → 卡库管理」、自由决斗来源筛选、Mod 对客户端及四席不同来源，确认两种阵容取消授权后仍在。样例牌组只进入确认窗。用 `01e-cdb-art,01e-cdb-window,01e-cdb-card` 检查印刷图裁切、手动取景保存与取消、原图回退和分段效果。
- 有可信桌面安装时，在当前 PowerShell 进程设置 `EGOPRO_CDB_SAMPLE=all` 与 `EGOPRO_TEST_FREE_PLAY=mdpro`（也可用 `ygopro`、`ygopro2`），单独运行 `-PlayDuel -Shots 35-free`。隔离存档内确认来源、重载、从大厅进入单打和双打，核对开局手牌和离场。可另设 `EGOPRO_TEST_FREE_TEAMMATE=ygopro2` 让搭档用另一客户端的配方，脚本仍只授权前者。两处卡片数据须相符，测试不保留本机卡图。
- 同一 `EGOPRO_TEST_FREE_PLAY` 可用于 `dotnet test tests/EgoPro.Duel.Tests -m:1 --filter "FullyQualifiedName~FreePlayMixesPackageAndAddon"`，实际运行含本体、Mod 和本机卡的原生单打与双打到结算。不设置该变量时用例不会启动本机对局。

无需安装客户端时，运行 `tools/verify.ps1 -Godot $Godot -PlayDuel -Shots 30-story,30-integrated,30-saved,30-consent,30-city`。使用本项目的卡文和图片生成临时卡库，覆盖客户端预组与开局卡混编、存盘、试抽、取消确认、重载进城与封面恢复。此流程不执行外部脚本。

真实对局只在确认可信的桌面安装上运行。单独指定 `EGOPRO_TEST_LOCAL_TRIAL` 为 `mdpro`、`ygopro` 或 `ygopro2` 后，执行 `tools/verify.ps1 -Godot $Godot -PlayDuel -Shots 30-local,30-table`。给当前命令临时设置变量，结束后恢复。可另指定 `EGOPRO_MASTER_DECKS` 为 YgoMaster 或 Data 目录，改用其结构预组。不要同时选择其他真人席检查。

[原生验证](../tests/EgoPro.Duel.Tests/LocalTrialPlayTests.cs)用混合配方实际发动外部魔法，检查公开发动与同一环的 LP 变化。游戏端[隔离流程](../apps/game/checks/local_trial_check.gd)从街区自组的「编辑卡组」进入，检查客户端配方、混编、试手、保存到角色、真实终场、战果及回放。读档后核对三区顺序和角色身份，再从同一副故事卡组开局并退出。仅在卡库挂载前留存入口画面，真实卡图和脚本不落入验证输出。[换库时序检查](../tests/EgoPro.Journey.Tests/LocalTrialTests.cs)让两个角色共用同一份卡库，分别在打开编辑器前后加载，核对旧别名冲突只影响原卡位。

## 本机卡库排版对照

可选的[试排工具](../tools/card_preview/mdpro.py)读取自己已有的 MDPro3 简中资源。先完成上面的构建和 Godot 导入，关闭正在更新卡库的程序。将环境变量 `MDPRO_ROOT` 设为本机安装目录，`GODOT_NET` 设为 Godot .NET 控制台程序的路径。

```powershell
python -X utf8 tools/card_preview/mdpro.py "$env:MDPRO_ROOT" 99267150 1861629 13331639 --godot "$env:GODOT_NET"
```

- 工具以只读方式打开 `Data/locales/zh-CN/cards.cdb`，并从同目录的 `strings.conf` 与安装目录下的 `Picture/Art` 读取显示资料。按原卡文中的编号和段落试排。可用 `--credit` 提供已核实的署名，未提供的收录号和署名留空。
- [Godot 对照场景](../tools/card_preview/compare.gd)在 `build/preview-<ID>/` 写出每张卡的三版对照图。每满三张再按样式分别并排。超过 80 字的原文另有 `_detail.png`，用来检查长卡文的省略位置。例子覆盖十二星、连接箭头与灵摆双效果。
- 仅在本机查看。试排不执行外部脚本，不向游戏注册卡片。不要把本机截图、卡库或卡图加入游戏内容和发行包。
