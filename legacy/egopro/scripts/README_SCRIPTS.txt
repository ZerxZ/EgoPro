EgoPro 外部 EraScript 脚本指南

以下使用示例项目目录名。自建项目按需提供脚本，实际目录由 egopro.project.json 指定。

星讯规则在 circuit/ 下，按通信、练习机、赛季和调查分开。文件后缀为 .activity.ers，只接受传入的值并返回规则结果。世界写入和开赛由宿主验证。详见 docs/CITY_LINK.md。

一、先选文件类型

  .erc   项目或 mods/<id>/data/ 下的声明式配置，包含角色、商品目录、界面入口、主题和带 ID 的文本。
  .ers   项目或 mods/<id>/scripts/ 下的 export function，提供公式、事件处理和行动脚本。
  .erk   同一 scripts/ 目录下的 @EVENT 和 @KOJO 事件，处理人物对话、旁白和决斗口上。
  译文   项目或 Mod 的 localization/，用与原文相同的 ID 和占位符。

脚本只通过当前宿主提供的接口读写游戏。C# 后端装载脚本、校验请求、执行交易和存档。GDScript 读取后端快照，处理布局、输入与演出。视图刷新可能反复查询报价和显示条件，数值函数要避免扣款、发奖或修改世界。

二、按玩法找到入口

  world_story.ers             世界初始化、进城、进房与新的一天。会触发多次的奖励可用 World.has_flag 和 World.set_flag 记录。
  world_gameplay.ers          日常行动、多人聊天和赠礼，含 calc_gift_cost、on_action_group_chat 与 on_action_group_gift。
  story/opening.ers           开局和月账的默认场景、任务及奖励。vn_scene("story.opening") 和 vn_scene("story.monthly") 可分别替换入口。
  story/rivals.ers            开局宿敌席位、相遇地点、停留时间与预组分配。
  story/commissions.ers       剧场委托板的 world_commission_dp。此处与星域建筑的 field_commission 分开。
  story/commands.ers          data/actions/commands/07_story.erc 注册的自定义行动处理函数。
  kojo/tushan_onboarding.erk  默认故事登记、选牌和月账。签约后从 crisis_active 继续，避免重复发牌。
  kojo/world_journey.erk      新游戏和同行事件。通用交谈见 kojo/world_generic.erk。
  *.activity.ers              伙伴活动的专用规则沙箱，预览和提交共用计算。通过 partner_activity 指令关联入口。
  altersphere_rules.ers       地块联动、周期结算与债务。地块、访客及经营参数见 data/altersphere/。
  altersphere/opening.ers     field_initial_tile(destination, index) 设定新游戏的住家周边建筑和手牌。
  altersphere/economy.ers     field_cycle 设置周期产出。field_commission 设定每日委托的好感、DP、口碑和经验。
  altersphere/bills.ers       field_bill_contact 选择账单联系人。field_bill_relief 设定利息减免比例和下限、信用、补贴、口碑及好感。
  dungeon_rules.ers           迷宫回复、净化、战斗奖励和事件分支。
  dungeon/rewards.ers         dungeon_initial_lp、dungeon_reward、dungeon_bonus_card、dungeon_bonus_rarity 和远征组牌/奖励卡池。
  dungeon/merchant.ers        迷宫行商的单卡和遗物数量、售价与折扣，含 calc_dungeon_card_price。
  shop_rules.ers              roll_pack_rarity 抽取稀有度，shop_pool_card 选择主题卡池中的卡片。返回卡号 0 代表使用通用池。
  shop/stock.ers              初始资金、口碑、库存、批发、配额、回收和批量拆包。shop_purchase_batch_size 控制批量进货数量。
  shop/pricing.ers            单卡估价、热销趋势、标价下限和步长，含 shop_card_price、calc_shelf_smart_price 与 shop_premium_ask。
  shop/market.ers             热度、每日限购、商品报价 calc_shop_quote、招牌长度、日志条数和每游戏分钟对应的经营秒数 world_seconds_per_minute。
  shop/customer.ers           顾客类型、到店间隔、耐心、出价、议价和成交口碑。
  shop/staff.ers              编制、代售时机、最低报价百分比和每日奖励。
  shop/promotion.ers          挑战奖励和赠礼好感 calc_trade_gift。
  housing/property.ers        首层、每层户数、楼宇上限、入住停留时长、住宅和分店的 property_value。
  housing/venues.ers          公共店面的 public_venue_value。build 返回造价，daily 返回每日净收入。

开局和热载的生效时机

  经营和住宅    初始资金和库存仅用于新档与新游戏。读档恢复营业、委托、租约与楼宇状态。自然跨日与就寝共用每日结算。World.advance_time 每次最多推进 31 天，按经过的日界逐日结算。
  星域开局      field_initial_tile 的 board 按左上、右上、左下、右下读取住家周围 4 格，hand 从 0 开始读取，空串结束，最多 32 张。ID 必须指向有效地块。热载不会重置已建建筑。
  星域周期      同一日内按 morning、noon、dusk、night 的顺序结算。重复同步和较早时段不发收益。field_cycle 支持 yield_percent、bonus_percent、min_dp、min_rep、empty_dp、empty_rep。field_commission(key, attracted, empathy, level) 的 key 可以是 favor、dp、rep、xp。同一角色每天可完成一次委托，地点须与住家连通。
  迷宫远征      dungeon_initial_lp 用于出发前预览和新远征，已有远征保留存档 LP。calc_dungeon_rest_heal(max_lp) 由后端限制到实际缺失 LP，预览与结算一致。行商入场时生成报价，读档保留已售和价格。决斗结果只能提交给当前进入的决斗节点，一次结算后失效。
  迷宫奇遇      data/dungeon/ 定义奇遇，on_dungeon_mystery_choice(id, title, choice) 仅接受已配置的 option_a、option_b、option_c。返回 true 表示已处理，可用 Dungeon.set_outcome_message 提供反馈，省略反馈也不会额外发奖。若热载移除待选奇遇，后端将跳过该节点。宝箱优先保留有效选项，全部失效时重新抽取，仍无遗物则跳过。相关文本位于 data/text/dungeon/。
  奇遇本地化    推荐 Dungeon.set_outcome_text("dungeon.outcome.shrine_card", card_name)。第二个参数没有物品时传空字符串。模板按实际结算展开 {item}、{title}、{dp}、{lp}、{max}、{gain} 和 {loss}。gain 和 loss 表示当前 LP 的净变化量。分支依然由 .erc 有无相应选项决定。

三、添加一项可翻译的行动

在 mods/<id>/data/actions/notice.erc 放入以下定义。示例使用 861，实际接入前确认编号和 ID 在当前项目与其他 Mod 中没有冲突。

command("garden_notice")
    set_code(861)
    set_category("all")
    set_label("查看公告")
    set_icon("book-open")
    set_script_hook("on_cmd_garden_notice")
    set_order(95)

在 mods/<id>/data/text/garden.erc 增加原文。

ui_text("garden.notice")
    set_text("周末的手作课改到一楼。")

在 mods/<id>/scripts/garden.ers 接收宿主传入的指令编号、当前房间 ID 和目标 ID。没有目标时 target_id 是空字符串。

export function on_cmd_garden_notice(code: int, room_id: string, target_id: string) {
    Story.narrate(Story.text("garden.notice"))
}

在 mods/<id>/localization/en-US/garden.json 同时翻译按钮和提示。

{"command.garden_notice.label":"Read notice","garden.notice":"The weekend class has moved to the ground floor."}

启用该 Mod，热载后在行动总览测试按钮，再切换语言核对显示。需要和特定角色交谈时，先检查 target_id，再调用 Story.say(target_id, Story.text("garden.notice"))。

四、宿主接口和覆盖顺序

剧场 .erk 支持 @CAST "场景ID"、@SHOW_CG "图鉴ID"、@HIDE_CG、@WAIT 0.25、@CUE "标记ID"。@CHOICE "ride" 试骑 [MIN_STAMINA: 10, MIN_DP: 100] 展示并检查最低资源，不扣款。旧函数调用仍可用。普通世界事件与数值沙箱没有完整的剧场演出环境。详见 docs/STORY_RUNTIME.md 和 docs/GAL_SLG.md。

世界事件使用 World、Chara、Story 和 Cards。多人行动用 Chara.get_interaction_count()、Chara.get_interaction_id_at(i) 和 Chara.get_interaction_names() 读取后端确认的参与者。下标从 0 开始。房间里的全部角色、同行者和互动名单可能不同。

世界 .erk 触发时会同步玩家、目标和地点等上下文。Story.text("键") 可展开 {player}、{target_name}、{room_name} 等已注入的变量。普通函数中的局部变量不会自动成为模板参数。player 与 self 表示玩家本人。性别值为 male、female、futanari、genderless，怪兽默认 genderless。

玩法规则按服务提供 Shop、Dungeon、AlterSphere、DuelBridge 等接口。不同运行时只提供对应的宿主能力。自定义查询示例可用 Shop.get_shop_level() 或 Shop.get_facility_level("auto_logistics")。更多接口见 backend/EgoPro.Backend/Scripting/ 内的 EraModule 声明。游戏脚本运行在有配额限制的沙箱中，不能使用 os、io、debug、package 等底层库。

工作区递归扫描 scripts/，再扫描按加载顺序启用的 mods/<id>/scripts/。每个根目录内先列出 .ers，再列出 .erk，各自按路径排序。若工作区没有脚本，才尝试旧 content/kojo/ 和 content/scripts/。玩法脚本发现器还会先探测默认 scripts/，按绝对路径去重。

  数值和字符串公式使用最后加载的同名导出。Mod 可仅覆写一项，例如 export function shop_ask_step() { return 5 }。
  世界生命周期和自定义指令的普通钩子按加载顺序依次执行，同名函数都可能生效。
  布尔行动规则按加载逆序尝试，返回 true 表示已处理。返回 false 前避免部分扣款或发奖。
  .erk 使用事件名、候选顺序和 PRIORITY 分派，可参考 kojo/world_journey.erk 的 @EVENT、@KOJO、@DO 和 @RETURN。

五、热载与排查

桌面端可开启 hot_reload_enabled，移动端在工坊手动重载。检查 Mod 启用状态、加载顺序、导出函数名和参数。重载后查看编译诊断，再实际触发一次事件。不同服务分别装载脚本，需核对出错的文件和服务。

测试开局或发奖事件前，请在隔离项目中建档。剧场续读时核对脚本的相对路径和源码摘要。发布剧情更新前先在当前对话结束处另存，保留原版脚本以便恢复旧检查点。
