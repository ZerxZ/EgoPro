# 共享 Godot 组件

[godot](godot/) 是唯一的控件源码目录。[页面](godot/page.gd)提供挂载与意图，[开局框架](godot/onboarding_frame.gd)组织表单，[外观](godot/skin.gd)创建复用控件，[背景](godot/backdrop.gd)接收资源路径和画面状态。禁止跳转具体页面或反向依赖游戏宿主。

[卡面](godot/cards/card_face.gd)与[详情](godot/cards/card_zoom.gd)供工坊、试手与牌桌复用。缩略卡和大卡的可见性检查相同，隐藏卡只用卡背。工坊检视与牌桌侧栏设 `thumbnail_caption = false`，让全身图小卡旁边的标题和数值只出现一次。显示偏好与版式见[卡面与检视](../../docs/CARD_FRAMES.md)。

[牌盒网格](godot/decks/recipe_grid.gd)为可见卡组及附近行创建三卡封面。大厅、配方管理和观战分别提供目录、封面和选中动作。网格不读取卡库或脚本。

[游戏构建](../../apps/game/Resources.targets)把脚本、场景和图片复制到 `res://generated/egogui/`。在这里修改后重建游戏，生成目录不入库。弹窗栈与无障碍设置仍在完善，见[路线图](../../docs/ROADMAP.md)。

[配色](godot/palette.gd)从[主题目录](../content/README.md#界面主题)与显示偏好生成控件颜色。面板用 `paper/ink/muted/accent`，主按钮用 `primary/on_primary`。牌桌和工坊保持深色，使用 `night/deep/glow`，重要操作用 `gold/on_gold`。保留卡种、队伍和警告色。预览调用 `preview`，仅在启动和保存成功后由宿主调用 `configure`。
