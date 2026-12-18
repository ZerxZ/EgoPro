# 卡面与检视

大厅设置和试手页共用[显示偏好](../modules/lobby/DisplayPreferences.cs)。新档默认 **Ego 全身图**。点「Ego ⇄」或「RD ⇄」切换系列，旁边的样式按钮只切换本系列的版式。[系列和版式](../modules/egogui/godot/cards/card_styles.gd)切换时保留当前卡片，重启后沿用上次的选择。相册中的怪兽卡可单独试排，不覆盖全局偏好。点大卡可放大和查看原画，右键或 Esc 逐层返回。

## 本机卡图

MDPro3、YGOPro 系列和自定义 CDB 的卡片共用[画窗取景](../modules/egogui/godot/cards/local_print.gd)。宽高比 0.68 至 0.735 的图片按完整印刷图处理，普通卡取方形插画，灵摆卡取宽画窗。其他比例按独立插画处理。以卡库字段绘制卡名、星阶、类型和数值，沿用玩家选定的系列与版式。外部卡不添加项目署名。连续编号效果在详情中分段，排版不参与规则判断。

取景只引用原纹理，不写回本机。特殊边框或比例相近的立绘可能裁偏，放大后可点「调整取景」拖动和缩放，预览后保存，或恢复自动取景。[本机偏好](../modules/profiles/Storage/LocalArtWindows.cs)只按卡号记录相对位置与尺寸。同号异图共用设置，原图不变。

## RD 系列

观察 [KONAMI 卡片说明](https://www.konami.com/yugioh/rushduel/howto/)中的[怪兽](https://www.konami.com/yugioh/rushduel/howto/images/card-type-monster.png)、[魔法](https://www.konami.com/yugioh/rushduel/howto/images/card-type-magic.png)和[陷阱](https://www.konami.com/yugioh/rushduel/howto/images/card-type-trap.png)实卡布局。[RD 题栏和读数](../modules/egogui/godot/cards/rd_legend.gd)使用项目已有字体、徽章、卡种色和插画。切换只影响印刷外观，卡号、效果索引、构筑限制和原生对局规则不变。未引入外部卡图和标识。

| [版式](../modules/egogui/godot/cards/rd_print.gd) | 画面与阅读顺序 |
|---|---|
| 卡框版 · `rd_framed` | 卡名左对齐。题栏、属性角、卡边与卡种行共用连续纸纹。画窗左下是星阶，红色 ATK、蓝色 DEF 与数字直接落在插画渐暗处，下接浅底卡文。 |
| 全身图版 · `rd_full` | 插画延伸到边缘，保留题名、属性、卡种和读数，完整效果见详情。 |
| 全身图带效果版 · `rd_full_rules` | 同一张插画向深色底过渡。条件和效果读取本地化卡文，已发动的段落按真实索引标记。 |

[RD 小卡](../modules/egogui/godot/cards/rd_thumbnail.gd)在手牌保留读数，工坊窄格以插画和卡种色为主。登场与发动特写选同系列全身图。魔陷不印星阶与攻守，连接、灵摆等沿用原卡的箭头和刻度。龙宫三姐妹两种全身图保留透明立绘和独立冰晶背景。

## Ego 系列

| 样式 | 画面 | 效果文 |
|---|---|---|
| [卡框版](../modules/egogui/godot/cards/print_framed.gd) · `framed` | 500 × 700 设计尺寸，画窗宽 456，依据卡种和效果条数在 312 至 404 之间分配高度。星阶与属性分居标题两侧 | 插画边缘渐隐到深色底，卡文印在同一底色上，详情栏可读大字 |
| [全身图版](../modules/egogui/godot/cards/print_full.gd) · `full`，默认 | 主体以 488 × 488 为基准，插画边缘延伸至圆角轮廓，攻守与底印留出间距 | 详情栏和放大视图展示全文，卡面不印效果文 |
| [全身图带效果版](../modules/egogui/godot/cards/print_full.gd) · `full_rules` | 插画上移，边缘延伸至卡底。半透明渐变从图注过渡到效果区 | 与卡框版共用[图注、攻守和卡文排版](../modules/egogui/godot/cards/card_rules_band.gd)，可标记已发动效果 |

大卡和手牌缩略图中的卡名都沿卡片中线排版。大卡标题在 500 宽的画布上左右各留 84，星阶缺席时位置不变。长名先减小字号，再按剩余宽度收窄。标题、插画和底印的间隔参考 [Carbon 间距指南](https://www.carbondesignsystem.com/building-blocks/foundations/spacing/overview)。

[工坊和牌桌小卡](../modules/egogui/godot/cards/full_thumbnail.gd)沿用全身图的画窗和卡种色边。工坊窄格加粗色框，单侧最多占卡宽的 8%，保留整幅插画，工坊检视和牌桌查卡的小图把卡名和数值让给旁边的文字区。[手牌](../apps/game/features/duel/match/hand.gd)显示卡名、星阶、属性与数值。斜视下各牌中心在同一圆弧上，牌顶随弧度倾斜，整排统一预留底角空间。俯视平铺。场牌的攻守只取本局快照。两种全身图在小尺寸下共用无卡文版，打开详情可查看所选版式。相同插画共用[缩放纹理](../modules/egogui/godot/cards/card_texture.gd)，关闭视图后可释放。

[画窗](../modules/egogui/godot/cards/art_window.gd)用同一张网格保留插画中心比例，沿边缘逐渐铺满。竖幅两侧逐步压暗，[全幅渐变](../modules/egogui/godot/cards/art_spread.gd)在标题和数值后收光。可点「查看原画」对照底稿。图注沿插画底部居中，两侧短线接到同一块底色。三版共用[题栏与数值](../modules/egogui/godot/cards/card_legend.gd)、[底印](../modules/egogui/godot/cards/imprint.gd)和卡种色。底印直接排在同一片底色上，细线下依次为卡号、署名、收录号和箔标。无收录号时空位让给署名。魔法与陷阱不显示怪兽攻守，速攻魔法带闪电标记。普通手牌缩略图优先卡名、星阶和战斗数值，场上另按本局快照显示即时攻守。缩略图点开可查底印，未知卡只用卡背。

## 住民怪兽的透明全身图

[龙宫三姐妹](../content/mods/ryugu_sisters/README.md)在住民 ERC 中用 `set_full_portrait` 关联独立透明 WebP 全身图。大厅相册与大卡面共用[印刷层](../modules/egogui/godot/cards/keepsake/keepsake_print.gd)。全身图等比放入标题与图注之间，效果版缩短画窗。人物保留原色，独立[冰晶背景](../modules/egogui/godot/cards/keepsake/crystal.gdshader)负责动效。全身图小卡等比放入同一张透明立绘，使用静态底色。未声明独立全身图的普通卡仍按上表绘制。

## 阅读顺序和图标

[放大视图](../modules/egogui/godot/cards/card_zoom.gd)横屏左图右文，竖屏上图下文。卡面固定，阅读区可独立滚动，原画和收起按钮始终可见。参考 [Carbon 字体层级](https://www.carbondesignsystem.com/building-blocks/foundations/typography/type-sets)区分标题、数值、规则和辅助信息。左右共用插画衬底，卡号、署名与收录号只在卡面底印出现一次。[详情抬头](../modules/egogui/godot/cards/zoom_header.gd)的卡名、攻守数字、效果正文分别用 40、32、24 设计字号。分区间距 24，阅读区横屏内边距 32，竖屏 24。已确认发动的段落以黄底、勾选和文字共同提示。

排版参考 oooooohmygosh 的[视觉动线篇](https://www.bilibili.com/video/BV1FZ4y1g74Y/)和[主体文字篇](https://www.bilibili.com/video/BV1tp4y1e7ur/)。本项目让插画和卡名承担辨识，攻守与 LINK 数字集中在图注下。素材与使用限制左右对齐，再依次列出每个效果。编号与条件对齐，较亮的处理结果另起一行。两条效果间距为设计尺寸下的 12 像素，正文在 22 至 17 之间选取字号。无法完整排下时按[实际行宽截取](../modules/egogui/godot/cards/card_excerpt.gd)并显示省略号，放大后仍可滚动阅读完整卡文。

- [字体入口](../apps/game/bootstrap/typefaces.gd)统一使用 Noto Sans SC，正文、印字、攻守与卡名的字重分别为 480、550、640、700。人物纪念卡保留宋体标题与文楷题词。[卡文测量](../modules/egogui/godot/cards/effect_layout.gd)优先在句界和引用卡名之前换行。标点只影响换行。
- [徽章图集](../modules/egogui/godot/cards/badge_atlas.gd)将两张透明灰度底图交给[同一着色器](../modules/egogui/godot/cards/badge_color.gdshader)。通过圆形透明蒙版消除底图白边，512 × 384 图集供全局复用，启动和修改配色时各绘制一次。属性字和数值不写入贴图。
- 主题代码可在游戏入口初始化完成后调用 `get_tree().root.get_meta("card_badges").apply_palette({"level":"ff3413", "rank":"182241", "star":"ffc320"})`。前两项分别改等级和阶级的底色，第三项改星色。属性使用十进制字符串键 `1`、`2`、`4`、`8`、`16`、`32`、`64`，依次为地、水、炎、风、光、暗、神。魔法与陷阱用 `spell`、`trap`。未指定项恢复默认。这是前端配色接口，尚无游戏内取色器。

## 灵摆与连接

在大厅选择「Ego · 自我共鸣构筑」，进入试手。主卡组第一张是[星摆灵狐](../content/projects/starcity/data/cards/ego/90000216.erc)，额外卡组第一张是[双轨巡隼](../content/projects/starcity/data/cards/ego/90000217.erc)。这两张卡只加入自由预组。三套故事初始卡组和宿敌分配保持原样。

- [灵摆](../modules/egogui/godot/cards/pendulum.gd)的上半部沿用怪兽卡种色，下半部过渡到绿。左蓝、右红的刻度从卡片声明读取。卡框版与全身图带效果版中，灵摆效果夹在刻度之间，怪兽效果在攻守下方。全身图版只印刻度，两段文字在详情中分列。当前灵狐刻度为 2 和 2，能召唤检索或作为魔法卡发动抽牌。当前预组没有配套异刻度，尚未实现两端刻度的批量灵摆召唤。
- [连接](../modules/egogui/godot/cards/link_arrows.gd)用蓝底、八个箭位和 LINK 值。有效箭位是红色实心三角形，双层描边，向卡内渐隐。其余位置用较小的暗色三角。缩略图只画有效方向，对局和观战按格子边缘定位。详情栏附本地化方向名。场上对方箭位旋转 180°，检视页始终按原卡方向阅读。巡隼的两支箭头指左下和右下，显示 ATK 1800 与 LINK-2，不显示星级和 DEF。它的[连接召唤](../content/projects/starcity/scripts/cards/lib/link.lua)使用两只 4 星怪兽。
- 两类卡的字段按[官方规则书第 9 页](https://img.yugioh-card.com/en/downloads/rulebook/SD_RuleBook_EN_10.pdf#page=9)与[第 11 页](https://img.yugioh-card.com/en/downloads/rulebook/SD_RuleBook_EN_10.pdf#page=11)识别。[Rush Duel 说明](https://www.konami.com/yugioh/rushduel/howto/)用于对照卡名、画窗和战斗数值的阅读顺序。三种样式只改变显示，切换时沿用同一局的规则。

## 卡片作者

每张卡在 [data/cards](../content/projects/starcity/data/cards/) 单独声明，示例见[宙隙终焉龙](../content/projects/starcity/data/cards/chrono_dragon/90000329.erc)。视图读取 [CardPreview](../apps/game/bridge/CardPreview.cs) 生成的快照，卡图不需额外的遮罩、手绘轮廓或逐卡坐标。

| ERC 声明 | 含义 |
|---|---|
| `set_id(90000329)` | 规则卡号，与文件名、插画和效果 Lua 对应，底部左侧显示八位数字 |
| `set_print("SC05-005")` | 右侧收录编号。本项目自编，最长 20 字符，不含空白，卡表内忽略大小写唯一 |
| `set_credit("© EgoPro contributors")` | 中间的单行署名，按实际来源填写。放大视图另列出完整文字。外部素材仍需独立核对授权 |
| `set_setcode(...)` | OCG 系列值，独立于收录编号和外观 |
| `set_materials(...)`、`set_restriction(...)` | 可选的素材说明与次数限制，分别排版 |
| `set_effects(["…", "…"])` | 必填，按顺序定义可独立标记的效果。条件和处理分段时含 `{requirement}` 和 `{resolution}`，另写 `set_resolution` 和可选的 `set_requirement` |
| `set_left_scale(2)`、`set_right_scale(2)`、`set_pendulum_effect(...)` | 灵摆卡声明两端数值和单独的灵摆效果。效果索引接在怪兽效果之后 |
| `set_link_markers(0x005)` | 连接箭位。位序按左下、下、右下、左、中间留空、右、左上、上、右上。置位数等于 `set_level` 写入的 LINK 值，DEF 字段填 0 |

单效果的条件和处理用 `set_requirement`、`set_resolution` 分开写。多效果卡可在 `set_effects` 每个字符串中用首个 `\n` 分开条件和处理，两行仍共用一个发动索引，见[黎明裁决者](../content/projects/starcity/data/cards/astral_mecha/90000305.erc)。

分段卡的规则文本在[读卡时](../modules/cards/CardRules.cs)合并，详情栏按[文案键](../content/projects/starcity/data/text/card_frame.erc)显示条件和效果。详细卡文的语言不参与逻辑判断。

## 发动记录

[效果注册](../content/projects/starcity/scripts/cards/lib/base.lua)默认用第一条效果。第二条写作 `s.numbered(2, action)`。传统 OCGCore 描述号低四位对应从零开始的索引，每张卡最多 16 条，包含灵摆效果。身份和逻辑与语言无关。

[本席记录](../modules/duel/Protocol/ActivationLedger.cs)先记下 `MSG_CHAINING`，等对应连锁的 `MSG_CHAINED` 才点亮整段，用对勾替代序号。只提问、取消和没有匹配描述号的事件不点亮。[位置追踪](../modules/duel/Protocol/ActivationPositions.cs)按实际卡片区分同名副本，移动或换位后保留能够连续确认的绑定，洗牌、不可见和替换时停止沿用。战报逐次记录，点卡图只强调当次效果。换回合清空当前卡面勾选。标记仅表示本回合已发动，不判断是否结算成功或能否再次发动。

## 动效与可读性

[背光](../modules/egogui/godot/cards/backlight.gd)只给当前检视的大卡添加一圈贴合圆角的窄带，合成一次绘制，绘制在父卡片后方。指针移动或触摸滑动改变光源位置。缩略图、场上卡、卡背和放大窗口后方的检视卡不启用这种背光。关闭卡背氛围光或启用减少动态效果即可停用。真人决斗的[操作高亮](../apps/game/features/duel/match/action_light.gd)独立于大卡背光，减少动态效果时保留静态轮廓。标题、正文、数字的字体来源见[随包声明](../THIRD_PARTY_NOTICES.md)。

## 设计对照

以下是实图构图观察及本项目的取舍。没有把这些卡图、标志、商用字体或着色器代码放进游戏。

| 实体 TCG | 取用的排版原则 |
|---|---|
| [宝可梦集换式卡牌 · Kingdra ex](https://eternacards.co.uk/products/pokemon-tcg-scarlet-violet-shrouded-fable-kingdra-ex-svp-131-promo) | 让名称和角标占固定位置。主体与环境之间保留可辨认的轮廓 |
| [万智牌 · Doubling Season](https://www.mtgstocks.com/prints/96982-doubling-season-anime-borderless-confetti-foil) | 画面向上下边缘延伸，收录与署名独立成行 |
| [ONE PIECE · Shanks](https://store.401games.ca/products/shanks-english-version-2nd-anniversary-set-op09-001-leader) | 卡种、数值有稳定锚点，中心保留给动作 |
| [数码宝贝 · Omnimon Alter-S](https://boutiquelechevalier.com/products/omnimon-alter-s-alternate-art-ex4-060-alternative-being-booster) | 机翼、四肢与装备要留空间，读数集中在边缘 |
| [迪士尼 Lorcana · Aurora](https://threestarssportscards.com/products/aurora-2023-disney-lorcana-enchanted-psa-9-mint) | 色带承载类别与数值，正文单独控制对比度 |

| 电子卡牌 | 取用的排版原则 |
|---|---|
| [Marvel Snap · 变体画廊](https://marvelsnap.com/media/) | 缩略状态优先少量关键数字 |
| [符文之地传说 · 单位牌](https://www.gameskinny.com/tips/legends-of-runeterra-deck-archetypes-aggro-control-and-midrange/) | 攻守同一基线，名称与战斗信息分层 |
| [炉石传说 · 异画](https://hearthstonehungary.hu/node/uj-kinezet-a-signature-kartyaknak-a-260-tol-kezdve-es-betorhetoek-lesznek) | 全图展示时按需查看规则，避免长文淹没插画 |
| [Shadowverse Worlds Beyond · 进化前后](https://www.4gamer.net/games/760/G076037/20250313060/SS/007.jpg) | 形态变化保留关键数值的相对位置 |
| [昆特牌 · 检视](https://cdn.alza.sk/Foto/ImgGalery/Image/gwent-sihil.jpg) | 大图与说明并排，窄屏上下重排 |

对照[原版规则书](https://img.yugioh-card.com/en/downloads/rulebook/SD_RuleBook_EN_10.pdf#page=6)与 [Rush Duel 的卡片说明](https://www.konami.com/yugioh/rushduel/howto/)，保留属性、星阶、种族、效果类别及攻守标识。动效参考 [Godot Shaders 的全息分层](https://godotshaders.com/shader/2d-holographic-card-shader/)与[动态箔](https://godotshaders.com/shader/simple-dynamic-holographic-card-effect-foil/)的交互思路，最终在卡背实现柔光，不在卡图上叠加扫光。
