# 星辉城内容读取

[PackReader.Load](PackReader.cs) 接收区分大小写的包内相对路径和 UTF-8 源码。Godot 的资源读取、独立的卡片目录和档案写入各由对应项目处理。加载器按路径序号组装一份 [StoryPack](../contracts/StoryPack.cs)。同一类声明的 ID 必须唯一，重读时从完整的新输入构建，失败不会修改旧快照。

## 开局资产

[星辉城配置](../../content/projects/starcity/data/pack.erc)的 `set_starting_dp` 给出默认现金。另两档用 `set_business_dp`、`set_venture_dp` 一起提供，三档严格递增。`set_contract_debt` 是初始总债，`set_property_arrears` 是其中的历史物业欠费，不得为负或超过总额。改档位不重置已建角色的钱包和欠款。

公寓和卡店缺省名称取自 `district.apartment`、`district.shop`。需要显示本档名称的界面文案和署名使用 `{apartment_name}`、`{shop_name}`，日程仍按地点 ID 编写。

## 街区日程

星辉城按人物 ID 在 [data/schedules](../../content/projects/starcity/data/schedules/) 各写一份 `district_route`。工作日 `set_weekdays` 和周末 `set_weekends` 各含三项，对应 09:00、14:00 和 18:00。`shop` 表示店内，`street` 表示滨海街区，`away` 表示无公开行程，租户空闲时回家，有排班且当班工资足够时到店值班，无其他安排时可以按配置外出。

[公开活动](../../content/projects/starcity/data/outings/)每场一份 `district_event`，文件名、活动 ID 和独立场景 ID 一致。参考[方糖复盘](../../content/projects/starcity/data/outings/out_cafe.erc)。参与者为一到两名有行程的宿敌，场景中每人都要发言。地点可选 `shop`、`street`、`harbor` 或 `cafe`。同一地点同一桌位不能同时使用。主时段和可选的备用时段均以当天分钟数填写，备用时段须更晚。

- `once` 指定首次日期。按周、月、年重复分别用 `weekly`、`monthly`、`yearly`，星期一为 1。`interval` 按对应周期计。月度和年度的 `weeks` 可填多个序号，最后一次用 -1，不能与 4 或 5 同列。年度还要填写月份。
- 标题用 `out_event.<场景>`，预告和人物动作分别用 `.hint` 与 `.<人物>`。次日邀约在[跨场景对白](../../content/projects/starcity/scripts/text/out_recall.erk)取 `invite.<人物>.<场景>.seen` 或 `.heard`。
- 人物行程可一起声明 `set_idle_level`（1 至 9）、`set_idle_place` 和 `set_idle_scene`。地点须已开放，闲聊使用独立的本人场景。详情见[街区日历](../../docs/P3.md#街区日历)。

练习桌对手同时有街区日程时，加载器会检查[邀约对白](../../content/projects/starcity/scripts/text/practice_invite.erk)。预约沿用公开行程的店内或街区地点，空档可以另约在卡店，排班会占用对应时段。见[约练规则](../../docs/P3.md#白栞的试牌邀约)。

让已登记的成年宿敌或住民申请公寓或成为 201 室友，可在自己的行程文件里加入 `set_applicant_age(24)`，见[白栞](../../content/projects/starcity/data/schedules/shiori.erc)。省略时不申请。填写时限 18 至 120 的整数岁，须声明活动或相遇场景，工作日和周末合计至少一个 `away` 时段。年龄不会自动签约。排班另用 `set_shift_wage(12)`，每班工资为 1 至 9999 的整数 DP，要求有可相遇的活动或场景和至少一个空闲时段。

同住者空闲时按 `set_indoor(["kitchen", "cards", "lounge"])` 的早午晚三个公共房间移动。另可选 `entry`、`corridor`，私密房间不能配置为公共活动点。

[林飒](../../content/projects/starcity/data/schedules/hayate.erc)用 `set_pair_partner("shiori")`、`set_pair_weekday(5)`、`set_pair_scene("friday_duo")` 一组字段声明每周双人练牌。星期为 1 至 7，每天最多一组。两位宿敌都要有行程且在独立场景里发言。次日邀约台词用 `invite.<人物>.<场景>.seen` 和 `.heard`，缺省沿用常规邀约。战果台词可按 `note.<挑战>.<宿敌>.<字段>` 覆盖共用便签。

房源在 [data/apartments](../../content/projects/starcity/data/apartments/) 逐间声明。以 [204.erc](../../content/projects/starcity/data/apartments/204.erc) 为例，`apartment_unit("204")` 下的 `set_rent(15)` 指每晚 15 DP，`set_nights(7)` 指一期七晚。房号与文件名一致，接受 202 至 208 与 301 至 308，201 留给店长。声明三楼须先有二楼房源，玩家完成扩建后才可出租。两个字段都必填，租金为 1 至 999999 的整数，晚数为 1 至 365 的整数。可省略整个目录。换房保留原租约，续租按当前房源的一期晚数追加并应用约好的新价格。玩家可在游戏中设置默认租金或逐户免租，不改变 ERC 房源。

[街坊分组](../../content/projects/starcity/data/neighbors/bakery.erc)用 `rental_group`，文件名与组 ID 相同。`set_members` 中的唯一 ID 必须以 `local_` 开头。组名和人名从 `neighbor.<ID>` 取词。工作日和周末返家时间用 `set_home`、`set_weekend`，只接受 9、14、18。首次签约现金、工作日收入和每日支出分别用 `set_cash`、`set_income`、`set_expense`，各为 1 至 999999 DP。周末无工作收入。普通街坊不注册为剧情说话人。

[公寓商铺](../../content/projects/starcity/data/venues/venue_cafe.erc)每店一份 `public_venue`，文件名与 ID 相同。`set_cost` 为一次开设费，`set_income` 为每晚基础净收，`set_bonus` 为每户增收，各为 1 至 999999 DP。店名和介绍取 `estate.<ID>` 与 `estate.<ID>_detail`。设计和结算上限见[楼栋与商铺](../../docs/P3.md#楼栋街坊与一楼商铺)。

用 [林飒](../../content/projects/starcity/data/schedules/hayate.erc) 的 `set_activity` 复用已有活动和当日限制，或像[涂山清芷](../../content/projects/starcity/data/schedules/tushan_qingzhi.erc) 一样用 `set_scene` 指向含本人发言、未被占用的 ERK。两项互斥，也可都省略。集卡客到店时由柜台处理交易。该声明当前用于主工程，不会自动为住民 Mod 注册行程。

[居民钱包](../../docs/P3.md#居民钱包与租金对账)按行程人物 ID 保存。可选的 `set_wallet_dp` 是初次建立钱包时的现金，省略取 `set_budget` 的值，两者均省略则为 0。`set_daily_income` 指当日店外收入，省略为 0。`set_weekend_income` 省略沿用平日金额。`set_living_cost` 为每日支出，省略为 0。换日收租后结算刚度过的一天，余额最低为零。上述金额都接受 0 至 999999 的整数 DP。显式 0 和省略不同。行程新增居民只初始化新 ID，读档不补满其他人的钱包。例见[白栞](../../content/projects/starcity/data/schedules/shiori.erc)。

让在场人物参与[到店选购](../../docs/P3.md#自动营业与展柜流水)时，在同一行程中同时设置 `set_budget` 和 `set_preference`。预算为 1 至 999999 的整数 DP，按天重置。购买时先预留房租和未付旧账，实际支出不超过可用现金。顾客按预算依次选购自组、预组、密封包，再按偏好挑选散卡。偏好填 `"N"`、`"R"`、`"SR"` 或 `"UR"`，宿敌还可填 `"deck"` 取当前角色档为其分配的卡组。两项都省略则只在场，不自动买卡。

## 界面主题

主包和随包扩展都可以在 `data/themes/` 增加 ERC，每个文件只声明一个 `ui_theme`。参见[星辉晴空](../../content/projects/starcity/data/themes/01_sky.erc)。例如用 `data/themes/harbour.erc` 增加一套深色方案。

```text
ui_theme("harbour")
    set_name("港湾")
    set_accent("#74DECF")
    set_base("#102A40")
    set_gold("#F4CF76")
```

ID 以小写英文字母开头，只含小写英文字母、数字和下划线，最多 64 个字符。`custom` 留给玩家。重复 ID、覆盖相同路径、未知字段和不符合 `#RRGGBB` 的颜色会阻止载入。仅名称参与翻译，例为 `data/themes/harbour.erc:ui_theme.harbour.name`。宿主 [ReadWithThemes](PackReader.cs) 同次返回主题目录与剧情。运行时[配色计算](../egogui/godot/palette.gd)根据背景明度调整文字和提示色，预览以实际界面为准。随包加载范围见 [Mod 清单与白名单](../../content/mods/README.md)。

## 修改「潮汐来信」

- [开局配置](../../content/projects/starcity/data/pack.erc) 规定包 ID 和初始 DP，可用 `set_welcome("welcome_tushan")` 指定建档前的独立场景。省略它时直接进入登记。名称、界面提示和占位文本见 [data/text](../../content/projects/starcity/data/text/)。
- [跨场景台词](../../content/projects/starcity/scripts/text/)只允许 `@TEXT`。标题引子、登记问候、章节回顾和信件沿用原有 `StoryPack.Texts` 键。加载时只编译，不执行。键不能与其他文件或 `ui_text` 重复，住民 Mod 不能写入这个目录。
- 多个短键可以共用一个 `@TEXT`，在下方同级缩进写 `键: 正文`。见[大厅文案](../../content/projects/starcity/scripts/text/lobby.erk)。多行题词仍用 `@TEXT inscription` 后换行缩进。
- [三副预组](../../content/projects/starcity/data/decks/)和[两位宿敌](../../content/projects/starcity/data/rivals/)各占一个文件，数字前缀决定顺序。每副主卡 40 张，额外最多 15 张。封面必须在牌组内。卡号、同名与分区还需通过 [CardBook](../cards/CardBook.cs) 检查。
- [额外自由预组](../../content/projects/starcity/data/free_decks/)也使用 `deck` 声明。该目录可省略，卡组 ID 不能与故事初始重复。`StoryPack.Decks` 始终只含三套初始，`FreeDecks` 只含自由追加，`PlayDecks` 合并当前两者并保留故事初始在前。星辉城的三套追加预组均为 40 张主卡。自我共鸣构筑另有 1 张连接怪兽，另外两套无额外卡。详情见[独立对局](../../apps/headless/README.md)。
- [发牌规则](../../content/projects/starcity/scripts/deal.ers) 的 `rival_index(selected, seat)` 接收决斗者所选牌组序号和宿敌座次，两者皆从 0 开始。读取时实际运行六次，任何重复分配、非整数或越界值都会阻止载入。
- [活动声明](../../content/projects/starcity/data/activities/)用 `set_scene` 指向剧情事件，`set_dp_change` 为本次活动结算的增减值。保留至少一项正收益活动，避免新档没钱时只能结束当天。
- [街区练习桌](../../content/projects/starcity/data/challenges/sl_duel_1.erc)可省略，目前每个故事包最多一项 `street_challenge`。用 `set_rival` 指向宿敌 ID，`set_deck` 指向借给玩家的自由预组 ID，`set_reward_dp` 和 `set_personal_reward_dp` 分别填写借组与自组的正整数首胜奖励。只有借组首胜会随配置的教学包发放密封赠包。宿敌沿用本档开局分配的牌组。挑战 ID 用于记录战果，应保持稳定。移除借用的预组时同步更换借组或移除挑战，悬空引用会阻止载入。若配置 `set_clue_activity("shiori")`，可将真实终场的便签贴入手记。见[对白和便签](../../content/projects/starcity/scripts/text/table_note.erk)的 `note.{挑战 ID}.*` 键，分别覆盖胜、负、平与后续复盘。赠包、首胜、发现线索和今日邀约独立记录。
- [主包](../../content/projects/starcity/data/boosters/starter_pack.erc)放在 `data/boosters/` 下，最多一件，用于练习桌首胜赠包。[主题包](../../content/projects/starcity/data/boosters/extra/astral_pack.erc)放在 `data/boosters/extra/` 下。每件商品独立声明一个 `booster`，ID 在所有卡包中唯一。主包 ID 可自定，始终排在主题包前，主题包按文件名排列。省略主包会关闭整组商品，主题包不会顶替首胜赠包。
- 每包单价 `price` 为正整数 DP，张数 `size` 为 1 至 15 张。四个非空数组 `common`、`rare`、`super`、`ultra` 分别收录 N、R、SR、UR 卡号，同一件商品内每张卡只收录一次，封面 `cover` 须在池内。载入时按 `data/cards/` 下的本体 ERC 核对卡号，排除 Mod 与外部卡库。普通位的 `rare_rate`、`super_rate`、`ultra_rate` 均填正整数百分比，总和须小于 100，余量为 N。最后一张至少为 R。
- [店铺预组](../../content/projects/starcity/data/retail/)可省略。每件商品在 `data/retail/` 下单独写一份 ERC。商品可引用三副开局预组或本体自由预组，例如 [`retail_product("ego_resonance")`](../../content/projects/starcity/data/retail/04_ego_resonance.erc)。每副只可声明一次，沿用同 ID 的名称、封面和卡表。每盒进货成本 `set_cost`、常规标价 `set_standard`、溢价标价 `set_premium` 均为正整数 DP，须依次递增。
- 上新时先在 `data/free_decks/` 增加本体配方，再声明商品，无需改开局和宿敌分配。停售只撤商品声明，保留原配方供读档和拆盒。配方和卡片均须来自本体。Mod 预组以 `data/free_decks/mods/<包 ID>/` 虚拟挂载，即使整副只用了本体卡，也不能加入店铺。译文仍按 Mod 内的原始路径查找。
- [散卡价目](../../content/projects/starcity/data/singles/)可省略。每档独立声明一份 `single_price`，ID 为 `N`、`R`、`SR` 或 `UR`。以[稀有卡](../../content/projects/starcity/data/singles/02_rare.erc)为例，`set_buy(48)` 表示玩家买入每张支付 48 DP，`set_sell(2)` 表示卖出每张获得 2 DP。两者均为正整数，买价高于卖价，卖价不超过 4 DP。
- `set_codes` 按本体卡号列出该档卡片，同一编号只可出现一次。卡包收录以在售包中的最高稀有度为准，星辉城仅预组收录的卡归 N 档。收录变化时同步调整价目，移出价目即停售。读档核对本体卡号仍用独立的 `StoryPack.BaseCardCodes`，不依赖在售清单。Mod 与外部卡不进入价目。
- [回信](../../content/projects/starcity/data/replies/)为可选声明。每份 `reply` 用 `set_scene` 指向独立结局。玩家写下的末句放在该结局的 `@TEXT reply` 中，见[等候](../../content/projects/starcity/scripts/scenes/reply_wait.erk)。结局之间以及结局与开场、日常场景均不能复用事件 ID。序章的 `wait` 和 `sail` 在收齐三项活动的线索后出现，选择与进度由外层流程管理。
- [接船结局](../../content/projects/starcity/scripts/scenes/reply_sail.erk)用 `@TEXT reply: 搭船去接你` 定义末句。台词里的 `「{#reply}」` 在编译时引用它。不同结局可以各用一个 `reply`。改稿后重新载入内容，按钮和对白随同更新。`{name}` 等玩家占位符仍在打开对话时替换。
- [剧情](../../content/projects/starcity/scripts/scenes/)每个文件一个 `@EVENT`，`intro` 与 `arrival` 分别在选牌前后出现。台词前的说话人 ID 来自宿敌或住民声明。编译后独立保留显示名和稳定 ID，即使重名也可以正确匹配立绘。姓名用 `{name}`，选牌后可用 `{deck}`、`{hayate}` 和 `{shiori}` 指代各自的卡组名称。
- [决斗口上](../../content/projects/starcity/scripts/duel/)与直线剧情分开编译。角色 ERK 与对应宿敌或住民 ERC 的文件名相同，扩展名不同。可分别写 `@EVENT("draw")`、`@EVENT("activate")` 和 `@EVENT("chain")`，每种事件至多一次。每条对白是独立候选，单个事件须有本人 1 至 16 条短句，每句至多 48 字符。缺少的事件按种类回退到 [default.erk](../../content/projects/starcity/scripts/duel/default.erk) 的 `duelist`。没有通用台词时保持安静。
- 同一角色连续发言只写一次角色名和冒号，下面每行缩进一级。`ryugu_aone:` 使用默认表情 `normal`，见[青音口上](../../content/mods/ryugu_sisters/scripts/duel/02_ryugu_aone.erk)。每句独立进入对应事件的句池。多人场景换人时退回上一层。决斗短句和工作台预览只取可见文字，不播放节奏标签。
- [龙宫初遇](../../content/mods/ryugu_sisters/scripts/scenes/welcome_ryugu.erk)用 `@CALL sisters(level: "八")` 调用后文的无钩子段落。`青璃,青音,青夜.smile: 欢迎！ [AS: 龙宫三姐妹]` 合说一行，只占一个剧情序号。每位参与者都要登记，工作台和大厅按全部 ID 匹配，单人立绘取第一位。决斗口上限本人发言，不能合说或使用 `AS`。
- 顶层 `@ALIAS 青璃 = ryugu_aori` 只简化发言前缀。`@KOJO sisters(level: string)` 的正文可以用 `{level}`。保留游戏称呼占位符 `{honorific}`，不要用同名形参遮蔽它。
- 大厅和剧情中的「台词回看」只显示本场景已读完的台词。` [LOG: false]` 让提示语照常播放并从回看中略过。回看时暂停演出，关闭后继续原句。点「从这里读」会从选中台词的第一拍重新开始，关闭自动模式并保留最远已读位置。不能跨越 `LOG: false`、离开当前场景或撤回活动结算。
- 玩家选「自动」后，只有普通句尾会按 `SPEED` 定时翻页。`[-]`、`[PAUSE]` 和活动的最终结算都等玩家确认。「跳过已读」只越过连续已读台词。原来的「跳过剧情」不会把未看的部分标为已读。
- [阅读进度](../story/Reading.Progress.cs)按句和拍记录。第一句进入第二拍时已有续读位置。读完整句才推进已读范围。中断后载入同一档案可恢复进行中的剧情，大厅或建档前重开同一会话也能续读。按返回会清除当前位置并保留已读范围。改动正文、发言人、语音、停顿或场景动作后旧位置失效。
- ERK 纯对白可自然结束。剧情和决斗口上都以成功执行且取得有效台词为准，最后一句后无需写返回指令。需要提前结束时单写 `@RETURN`。`@RETURN false` 也会结束当前段落，游戏按已收集的台词生成快照。剧情在装载时生成固定序列，当前剧情沙箱按需开放场景和动作，未开放 `Rng`。决斗口上由游戏按事件选句。工作台用 `--resident ryugu_aone --preview` 检查句池。

### 场景切换和角色动作

```erk
@ALIAS 林飒 = hayate.smile
@EVENT("intro")
@KOJO letter_on_the_counter
    @SCENE harbor fade 0.35
    林飒: {name}，帮我按住这封信！[-][@ANIMATE hayate nod 0.3 & @VOICE intro.wind]海风已经把它送到街对面两次了。
```

独立指令挂在下一句开头，句末没有发言承接时会报错。句中指令从所在拍开始，与该拍文字一起呈现。连续的动作组依次播放，确认换拍会结束上一拍的动画。打开回看会暂停当前动画。

- `@SCENE harbor` 立即切换到 `art/scenes/harbor.png`。用 `cut` 瞬切，`fade` 淡入，`fade_black` 经过黑场，`wipe_left` 从右向左擦入，`wipe_right` 从左向右擦入。除瞬切外默认 0.35 秒。客户端装载时检查背景资源。
- `@ANIMATE hayate nod` 只接受主讲人 ID 和 `nod`、`shake`，默认 0.3 秒。单次过渡或动作最多 30 秒。减少动态效果时直接切换背景，略过角色动作。
- 续读从书签所在拍恢复，按清屏标记重建可见文字并恢复背景、角色站位和镜头。已经进入的拍不重播语音或动作。存档只含位置和版本。阅读记录不负责活动结算。

### 双人预设和镜头

[开场信件](../../content/projects/starcity/scripts/scenes/intro.erk)用 `@ALIAS 林飒 = hayate.smile` 继承表情，通过 `@IMPORT { read_letter, pair } FROM "../fragments/letter.erk"` 引入[独立片段](../../content/projects/starcity/scripts/fragments/letter.erk)，再用 `@CALL read_letter(hour: "六")` 传参。片段库可写多个 `@FRAGMENT` 或 `@PRESET`，只允许附带本地 `@ALIAS` 和 `@TEXT`。`@JUMP #name` 可以跳到同一段内的 `@LABEL name`。剧情在装载时生成固定序列，重复跳转须有退出条件。

开场用 `@LET guest = "shiori"` 声明当前段落的变量，再用 `@CALL pair("hayate", guest)` 调用同库的 `@PRESET pair`。这个预设只调整站位，不占用台词序号。`@SET` 只修改可见的局部变量。`@IF` 等条件需要布尔值，持久进度交给故事模块。以下是保留第二句的独立示例。

```erk
@IMPORT { read_letter, pair } FROM "../fragments/letter.erk"

@EVENT("intro")
@KOJO letter_on_the_counter
    @CALL pair("hayate", "shiori")
    shiori.normal: 收件人是你。寄件人……[WAIT 0.3][@FACE hayate normal 0.18 & @CAMERA left 1.12 0.3]是这家卡店失踪的店主。
    @CALL read_letter(hour: "六")
```

- `@SHOW hayate smile right` 指定角色、表情和站位。每个位置只能站一人，可用 `left`、`center`、`right`。`@MOVE shiori left 0.18` 要求角色已登场，保留原表情。
- 两人换位写成 `[@MOVE hayate left & @MOVE shiori right]`。整组结束后检查站位。`@HIDE shiori` 让单人退场，`@HIDE_ALL` 清空舞台，直到下一次 `@SHOW`。
- `@CAMERA left 1.12 0.3` 在 0.3 秒内将左侧放大到 1.12 倍。焦点沿用三个站位，倍率范围为 1 到 2。`@CAMERA center` 复位。开启减少动态效果后直接显示目标构图。
- [资源检查](Dialogue/SceneResources.cs)在执行前扫描各场景和片段中的字面量，包括未选分支。片段传入的动态键在实际绑定时检查。游戏装载时再核对背景和角色图片。

### 外观、表情与图片回退

发言用 `hayate.smile:` 选表情。已登场的听者也可以换表情。开场第二句中，白栞发言时镜头移到左边，同拍让右侧的林飒恢复普通表情。第三句在[读信片段](../../content/projects/starcity/scripts/fragments/letter.erk)里用 `@SCENE card_shop wipe_left 0.4` 切到卡店。楼上卧室的背景键为 `shop`。

[选牌后的信封](../../content/projects/starcity/scripts/scenes/arrival.erk)让白栞从 `shiori.serious:` 切到 `shiori.smile:`。EgoPro 为剧情和独立片段补充了 `serious` 表情。单人连续两句换图时，客户端在原位淡入新表情，保留背景和语音节拍。减少动态效果、续读或回到前文时直接显示目标图。初遇使用整幅合照时不叠加单人立绘。

| 剧本 | 播放规则 |
|---|---|
| `@FACE hayate normal` | 仅改变表情，默认 0.18 秒。主讲人句前的显式 `@FACE` 或带表情的 `@SHOW` 优先于该句发言表情 |
| `@LOOK hayate coat` | 仅改变外观，默认 0.3 秒。先为这套外观准备 `normal.webp` 或 `normal.png` |
| `@LOOK hayate default` | 回到默认外观。退场后重新登场也恢复默认外观 |

`@FACE` 和 `@LOOK` 都需要角色已经登场。同组内每位角色只能接收一条动作指令。切拍和读档直接恢复目标图，开启减少动态效果后省略过渡。立绘、表情和外观键均使用小写英文字母开头，后续只用小写英文字母、数字和下划线。

#### 剧情表情

两位宿敌、六名住民、散卡店的集卡客和家庭线女儿各有 16 种通用表情。集卡客按柜台状态换图，家庭线按台词段落换图。对白用 `hayate.proud:` 等发言人标记。让听者在别人讲话时反应，可在句中插入 `[@FACE hayate normal 0.18]`。角色须已登场。

[龙宫三姐妹](../../content/mods/ryugu_sisters/README.md#全身立绘)另外使用青璃的 `brick_panic`、青音的 `yandere` 和青夜的 `stream_caught`。青夜的 `stream` 外观有自己的一套 16 种通用表情，捂嘴的 `stream_caught` 也只在这套外观下出现。

| 语气 | ERK 表情键 |
|---|---|
| 日常与喜悦 | `normal` 日常、`smile` 微笑、`happy` 开心、`excited` 兴奋 |
| 竞赛与调侃 | `serious` 认真、`confident` 自信、`proud` 得意、`smirk` 坏笑 |
| 窘迫与意外 | `blush` 脸红、`shy` 害羞、`flustered` 慌张、`surprised` 惊讶 |
| 强烈反应 | `shocked` 震惊、`sad` 失落、`annoyed` 不满、`angry` 生气 |

[立绘选择](Dialogue/StoryPortraits.cs)使用角色声明中的立绘 ID，在基础立绘所属包按下列顺序找图。

1. 每个表情一张完整透明立绘。例如穿外套的笑脸用 `art/actors/hayate/coat/smile.webp`。
2. 每个语言目录内先查静态 WebP，再查同名 PNG。保留相同画幅、站姿和人物锚点，切换表情时直接在原位叠化两张图。
3. 缺图时回退到同一套外观的 `art/actors/hayate/coat/normal.webp` 或同名 PNG。非默认外观必须提供通用的普通表情。
4. 默认外观在 `art/actors/hayate/default/` 查找。缺少普通表情时沿用 `art/scenes/<立绘 ID>.webp` 或同名 PNG。涂山、龙宫两组姐妹和集卡客的普通表情放在各自包的 `art/scenes/`。两位宿敌另有透明的 `normal.webp`，保留独立的对战横幅。

[离线转换工具](../../tools/nai/README.md)可把已选定的 PNG 转为透明 WebP。工作台检查 WebP 或 PNG 文件头、尺寸、包归属与实际使用的外观基础图。游戏启动时校验图像映射，渲染由客户端处理。

### 翻译配置、剧情和决斗口上

在包根目录放入 `localization/ja.json`。用[工作台](../../apps/workbench/README.md)导出本包原文，按[语言约定](../../content/localization/README.md)填写译文。`--locale ja-JP --scene intro --preview` 可查看开场。未指定语言时工作台仍检查各语言文件，并显示原文。

[PackLanguages](Localization/PackLanguages.cs)登记源码归属，[StoryLocalization](Localization/StoryLocalization.cs)按文件检查原文、键和占位符。[SceneTexts](Localization/SceneTexts.cs)只替换执行后生成的可见文字。`ContentKey` 及[阅读版本](../story/ReadingVersion.cs)使用原文和原始演出，翻译不触发重新解析或重置书签。

[配置文本](Localization/ConfigTexts.cs)只访问标为 `[EraConfigField(Localized = true)]` 的字段。宿敌、住民和活动在 [PackCatalog](PackCatalog.cs)中读取，卡文在 [CardBook](../cards/CardBook.cs)中读取。保留源姓名供 Lua 使用，家族按原分组值选人。译后的卡片效果按源索引排列，卡片模块负责组合条件和处理文本。

`PackReader.Load` 和 `PackReader.ExportTexts` 只负责剧情与界面。需要完整项目时，按[工作台](../authoring/ProjectReview.cs)使用 `PackLanguages.Open` 或 `ForExport` 创建同一份语言表。依次交给 `PackReader.Read` 和 `CardBook`，再调用 `Validate()`。这让两个模块各自校验自己的字段，扩展卡片的键也始终使用挂载前的包内路径。

### 按语言切换剧情背景和立绘

[图片查找](Dialogue/StoryLocalizedArt.cs)按客户端语言及其父级、中文 `zh`、通用图依次查找。例如日语港口背景放在 `art/locales/ja/scenes/harbor.png`。带文字的立绘可放在 `art/locales/ja/actors/hayate/coat/smile.webp`。先在各语言查找对应表情，再查同外观的 `normal`，最后按上面的默认外观规则回退。基础图决定所属包，变体不能跨包替换图片。语言目录使用小写连字符，如 `zh-hans`。工作台检查归属和图片文件头。普通卡图保留 PNG，收藏全身图由所属包按 ID 解析。详见[语言包约定](../../content/localization/README.md)。

### 可选的剧情配音

第一句在确认后执行 `[-][@ANIMATE hayate nod 0.3 & @VOICE intro.wind]`，可选资源放在星辉城包的 `audio/voices/zh/intro/intro.wind.ogg`。`[@STOP_VOICE]` 停止当前语音，`[@CLEAR]` 在显示下一段前清空对话框。`[@STOP_VOICE & @CLEAR]` 在同一拍停音并清屏。相邻的语音命令按最后一次切换处理。回看仍保留完整文字，句中命令不产生新剧情序号。其他上游行内演出指令在本宿主的剧情中会报错。

大厅与故事会话用 `VOICE` 指定配音键，省略时用 `ID`。来源见 [StoryPresentation](Dialogue/StoryPresentation.cs)。例如龙宫初遇合说行的 `[AS: 龙宫三姐妹, ID: welcome.chorus]` 可以使用同一 Mod 下的 `audio/voices/zh/welcome_ryugu/welcome.chorus.ogg`。资源使用 Ogg Vorbis 编码，键由英文、数字、下划线、连字符和点分隔的非空片段组成。

[资源查找](Dialogue/StoryVoices.cs)按 Godot 当前语言逐级回退，再尝试 `zh` 和通用目录 `audio/voices/<场景ID>/<键>.ogg`。如 `ja_JP` 依次尝试 `ja-jp`、`ja`、`zh` 和通用目录。[包读取](../../apps/game/bridge/PackFiles.cs)只访问该剧本所属的内容包。没有录音时照常显示文字。进入回看暂停配音，退出回看继续。翻页结束当前音频，自动翻页仍按阅读时间计算。工作台、回看记录与决斗短句只显示文字。

- [开局场景](../../content/projects/starcity/scripts/scenes/intro.erk)演示了句中确认和定时等待。剧情与大厅的对白共用[播放器](../../apps/game/features/story/dialogue/playback.gd)。`[-]` 或 `[PAUSE]` 等待点击，`[WAIT 0.3]` 等 0.3 秒。正文末尾的 `[>]` 或行末参数 `[AUTO: true]` 只跳过默认句尾确认。例句 `等我[-]一下。[>]` 在「等我」之后停一次，全句只占一个剧情序号。自动续读的末段按每秒 30 字乘 `SPEED` 逐字显示，活动结算前仍需玩家确认。
- 迁移旧稿时先把原来的 `[-]` 换成 `[WAIT 0.25]`，再把原来的 `[>]` 换成 `[-]`。`@TEXT` 的界面文案保留字面内容。

这版宿主在加载时把直线剧情编译并执行为对白列表。实例的姓名和卡组由阅读界面打开时替换。动态分支和活动结算由外层流程管理。场景虚拟机只挂载[包内片段](Dialogue/SceneFragments.cs)的只读内存副本。不开放磁盘、系统库或档案访问。场景独立运行，住民扩展不增加片段目录。静态配置由 EraScript 编译器、生成的声明绑定与卡号数组读取器共同校验。

## 住民与内置 Mod

[涂山三姐妹](../../content/projects/starcity/data/residents/)属于本体。[龙宫三姐妹](../../content/mods/ryugu_sisters/)展示了如何发布可独立关闭的一组住民。每个 `data/residents/*.erc` 文件声明一人，下列五个字段均需填写。

```text
resident("lan")
    set_name("阿岚")
    set_portrait("guest_lan")
    set_family("旧港商会")
    set_role("引航员")
    set_scene("port_chat")
```

在 `scripts/scenes/port_chat.erk` 中提供问候与个人对话。

```erk
@TEXT greeting
    早班船到港了。

@EVENT("port_chat")
@KOJO port_chat
    lan.smile: 要搭船吗？
```

每位住民必须在自己的会话文件写 `@TEXT greeting`，有纪念卡时可加 `@TEXT inscription`，最多两行、总长不超过 100 个字符。省略题词时卡面沿用问候。场景键仅在本文件内有效，拼错或没有对应用途会在加载时失败。可在台词中写 `{#greeting}` 复用问候。静态声明不算一次演出，`@KOJO` 中仍需至少一句本人对白。

旧包请把 `set_greeting`、`set_inscription` 和回信的 `set_title` 分别迁移为上述 `greeting`、`inscription` 和 `reply` 段。直接换行写正文，不加引号。

- 住民与宿敌共用发言人 ID。住民数量不改变发牌座次。角色、立绘与住民会话 ID 以小写英文字母开头，后续可用小写英文字母、数字和下划线。保留 `player`、`self`、`name` 和 `deck`。
- 立绘放在 `art/scenes/guest_lan.webp`。绑定扩展怪兽的住民可用 `set_full_portrait("guest_lan_full")` 指定同包全身图，需提供 `set_monster`。参见[制图规则](../../tools/nai/README.md)。会话放在 `scripts/scenes/port_chat.erk`，声明 `@EVENT("port_chat")`，至少让 `lan` 说一句话。允许其他人参与，每位住民须有独立会话。多人初遇可另写 `welcome_` 开头的事件，同名 WebP 或 PNG 可作背景。
- [ContentAddons](ContentAddons.cs) 读取 [mod.ers](../../content/mods/ryugu_sisters/mod.ers) 的四行字面量。目录名须匹配 `mod`，`set_enabled` 和 `set_bundle` 同为 `true` 时才合并。接纳 `data/residents/*.erc`、`scripts/scenes/*.erk` 和 `data/free_decks/*.erc`。`data/cards/<八位原创卡号>.erc` 按 Mod ID 分区，由 [CardBook](../cards/CardBook.cs) 检查重复卡号、搭档、模板和投入上限。纪念卡配置见 [KeepsakeCatalog](Dialogue/KeepsakeCatalog.cs)。合并前检查所有路径冲突，随后由 `PackReader` 统一校验声明、说话人及事件引用。
- [作者工作台](../../apps/workbench/README.md) 可用 `--resident ryugu_aori --preview` 检阅所有青璃发言的场景。

## 测试

在仓库根执行以下命令，检查随附剧情、换词换卡、规则更改、坏数据诊断和沙箱中止。

```powershell
dotnet test tests/EgoPro.Content.Tests/EgoPro.Content.Tests.csproj -m:1
```
