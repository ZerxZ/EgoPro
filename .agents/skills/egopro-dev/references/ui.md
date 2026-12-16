# 新版界面与动效

## 从输入追踪到画面

1. [入口场景](../../../../apps/game/bootstrap/entry.tscn) 挂载桥接节点。[入口脚本](../../../../apps/game/bootstrap/entry.gd) 管理安全区、页面实例、焦点、返回和通知。页面 ID 在 [routes.gd](../../../../apps/game/bootstrap/routes.gd) 指向 `features/<领域>/<页面>/<页面>.tscn`。新增页面同步登记领域状态、路由和[结构检查](../../../../tools/check_structure.py)。
   决斗背景和全屏遮罩使用 [screen_fill.gd](../../../../apps/game/features/duel/screen_fill.gd)。场格和按钮保留安全区坐标，带定位的 Shader 引用 [stage_uv.gdshaderinc](../../../../apps/game/features/duel/match/stage_uv.gdshaderinc)。用 `-WatchAi -Shots 32-safe` 复查左右挖孔。
2. 每个功能独立持有场景和输入脚本，参考[剧情页](../../../../apps/game/features/story/dialogue/)与[建档页](../../../../apps/game/features/profiles/registration/)。页面之间通过意图和视图数据通信。可复用功能从页面抽到 [EgoGui](../../../../modules/egogui/godot/)，避免反向引用页面。
3. 页面发出 `intent(action, payload)`。入口附上当前 `revision`，由 [BackendBridge](../../../../apps/game/bridge/BackendBridge.cs) 校验。业务状态归所属 C# 模块。过期点击、返回、窗口变化或重复信号都不能造成二次提交。
4. C# 在主线程发出 `Changed` 或 `Rejected`。重绘只读快照。对局页面通过专属读帧函数消费已遮蔽信息，见[观战约定](duels.md)。

## 组件与美术

- 编辑源 [page.gd](../../../../modules/egogui/godot/page.gd)、[skin.gd](../../../../modules/egogui/godot/skin.gd) 和 [backdrop.gd](../../../../modules/egogui/godot/backdrop.gd)。构建将它们复制至 `res://generated/egogui/`。改源后先构建再导入。禁止手改生成副本。
- 页面从 `setup(model)` 初始化，通过 `mount` 和 `adapt` 管理画布与重排。小屏、竖屏和宽屏按可用空间布局，弹层优先接收输入，关闭后恢复焦点。保留原生输入框接收 IME 和软键盘，编辑期间避免返回键连带离场。
- 统一浅蓝、深蓝标题、高对比正文和黄色焦点，使用共享的面板与按钮。文本来源为 [data/text](../../../../content/projects/starcity/data/text/) 的 `ui_text`，按 ID 读取。敌我、禁用和选中状态同时使用文字或图标，避免仅以颜色区分。
- 立绘与背景放在源包 `art/scenes`，卡图放在 [art/cards](../../../../content/projects/starcity/art/cards/)。把可翻译文本和按钮与静态插画分离。只收录拥有相应权限的素材，记录来源和许可。双向检查立绘、文本、卡面和安全区，避免动画过程中改变命中范围或重复触发。
- [旧界面指南](../../../../legacy/egopro/.agents/skills/egopro-dev/references/ui.md)仅供历史对照。请勿在新版使用其 C# 画布宿主、路径和验收工具。

- [构筑工坊](../../../../apps/game/features/decks/workshop/)对照旧版三栏和双栏截图，卡池纵滑、横拖及查卡历史分开验证。卡套经 [sleeve.gd](../../../../modules/egogui/godot/cards/sleeve.gd) 共用缩图。[操作高亮](../../../../apps/game/features/duel/match/action_light.gd)取自真人当前可选项，动作说明放在悬停、点按菜单和无障碍描述中。不要把可发动或已选标记写成已发动。回合交接只从已播放帧读取当前席，不能遮挡真人询问或截获输入。

## 屏幕回归

在仓库根执行 `./tools/verify.ps1 -Godot godot -Rendered`。卡面系列与版式见[卡面说明](../../../../docs/CARD_FRAMES.md)，默认 Ego 全身图。`rd_framed`、`rd_full`、`rd_full_rules` 可验证同一卡片的 RD 系列。按需加 `-Shots 01b-full,01b-full-rules` 选取对应画面，结果在 `build/run-*/shots-*`。成功日志只在加 `-KeepLogs` 时保留。脚本使用独立档案，覆盖的页面以[流程检查](../../../../apps/game/checks/prologue.gd)为准。触摸拖动、中文输入法、手机安全区、焦点和手柄需要对应设备验证。
