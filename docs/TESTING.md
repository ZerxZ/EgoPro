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
| `-PlayDuel` | [真人席检查](../apps/game/checks/player_check.gd)修改为 41 张，工坊开局并返回，选三张封面存盘，重载后进入 WindBot 真实询问。有合法通常召唤时执行一次，核对查卡放大与收起、切视角、战报、总览、离场 | 使用编辑器和独立档案，成功输出 `PLAYER OK`。可选 `24-save`、`25-player`、`25-inspector`、`25-detail`、`25-flat`、`25-log`，存入 `matches/` |
| `-WatchAi` | [观战检查](../apps/game/checks/arena_check.gd)先暂停、恢复、离场，再完成单打、双打与原阵容再战。双打让 A1 和 B2 使用同一预组。核对切视角、隐藏卡遮蔽、公开卡检视、新会话、成员、卡组与终场 LP | 传导出参数时检查 Windows 副本，否则使用编辑器。可选 `20-tag-lineup`、`20-handoff`、`21-Tag`、`22-result-Tag`，存入 `matches/` |
| `-Shots` | 指定[序章操作](../apps/game/checks/prologue.gd)中的图片名，不带扩展名。显式传 `-Shots '*'` 才输出全部 | 编辑器的 `shots-<尺寸>/` 或导出检查的 `screens/`，观战另存 |
| `-KeepLogs` | 保留本次的成功日志。失败时自动保留日志 | 每次各自的 `run-<ID>` 或 `check-<ID>` 根目录 |

[清理逻辑](../tools/verification_output.ps1)只处理本次创建的隔离目录，不扫描历史运行。若测试程序仍在运行或目录内存在链接，保留现场。主动中断进程可能留下未清理的目录。交付程序、已选截图和制图候选不会自动删除。

仅复验已有 Windows 导出时，运行 `./tools/check_player.ps1 -Player "<导出目录>" -WatchAi`。[导出检查](../tools/check_player.ps1)只对测试副本添加 `override.cfg`，并隔离用户目录。交付只用原包，勿带上测试副本、截图和档案。

## 操作与断言

- [场景操作](../apps/game/checks/prologue.gd)从标题进入大厅，核对新档默认全身图、三版轮换、热载、换人。龙宫包开启时检查纪念卡与怪兽卡切换、全身图与带效果版、窄屏翻页、焦点恢复、整组问候、个人会话和切回涂山。[原生卡名检查](../tests/EgoPro.Duel.Tests/RyuguTests.cs)检阅手牌、卡组与墓地的卡名、系列、融合卡名匹配和三人各限一张。确认自由牌组后试手返回，再开始故事。
- [工坊检查](../apps/game/checks/workshop_check.gd)验证预组首次打开的卡种顺序与无修改状态、移除后不能试手、离页保留草稿、撤销重做、跨区触摸拖动、纵滑不改牌、禁限表、筛选、收藏及详情和原画返回位置、非法 YDK 保留原稿、有效导入整步撤销与试手换框后返回。可选 `01e-workshop`、`01e-detail`、`01e-framed`、`01e-limited`、`01e-banlist`、`01e-filters` 或 `01e-ydk`。不会读写实际剪贴板。
- 经涂山契约，用按键事件输入「千帆」，选女性和星咏契约。浏览主卡与额外卡、取消邀约后再次完成、确认跨日、回大厅读档，完成另一次邀约与卡店代班，收齐线索后回信。确认能继续游戏和重看回信。正常结束日志包含 `GAME FLOW OK`。
- Windows 检查要求只有一份新角色档案，第二天、840 DP、`lyra_magica` 和 `sail` 同时成立。观战另用空目录，要求三次正常终场并输出 `AI WATCH OK`，不应新建故事档案。
- 手工调试前将 `EGOPRO_GAME_SLOTS` 设为本次新建的独立目录。手工截图需同时设置目录 `EGOPRO_GAME_SHOTS` 和以逗号分隔的图片名 `EGOPRO_SHOT_NAMES`，`EGOPRO_TEST_ARENA=1` 只运行观战分支，设为 `player` 时只运行真人席检查。不要在个人进度上复验。
- 选择机甲卡组，在试手的额外卡组查看黎明裁决者。核对两段效果是否各有对应的条件、编号和换行，白底同调卡上的文字需有深色衬底。切换查看魔法和陷阱时，核对属性字、速攻标记和卡种底色。切换星阶有无、长短卡名和三种版式，确认大卡与缩略图的标题中线不偏移。检查画窗圆角、上下渐变和底印间距。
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
