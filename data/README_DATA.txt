EgoPro 外部项目数据与本地化

本说明以当前项目的默认目录名为例。文件采用 UTF-8。egopro.project.json 负责项目路径、语言和热加载开关，data/project.erc 的 game(...) 定义游戏本身的初始地点、默认卡组等参数。

一、从目标找到要改的文件

  角色与属性    characters/ 按城市与身份分组，每人一份 chara 文件。schema/characters/ 按用途定义分类、天赋、能力和数值，schema/cast_traits/ 补充特质。
  世界与地点    world/maps/00_cities.erc 定义城市。各城市子目录的 00_districts.erc 定义片区，其他文件各自定义一个片区的房间。每日词缀在 world/biome_affixes.erc。
  行动与剧情    actions/commands/00_categories.erc 定义分类，其余文件按功能列出行动。故事讲述者和事件模板在 storytellers/，CG 注册在 cg/。
  卡牌与构筑    cards/10_triad/ 和 cards/20_starter/ 按系列整理卡牌，预组卡组各占所属系列 decks/ 下一个文件。duel/rules/ 分赌约、卡灵和素材组合，cosmetics/ 按外观类型分文件。
  单人内容      solo/ 的 solo_gate、solo_node，missions/ 的 mission，dungeon/ 的 dungeon_relic、dungeon_mystery、dungeon_enemy。
  迷宫翻译      dungeon.relic.<id>.name、desc、short_tag，dungeon.enemy.<id>.name、node_title，dungeon.mystery.<id>.title、body、option_a 至 option_c 以及 option_a_desc 至 option_c_desc。缺译时保留实体原文。通用提示和奇遇结果见 text/dungeon/。
  建设与访客    altersphere/fields/ 按类型定义地块和反应，economy.erc 配置费用、奖励与好感。visitors/ 按角色定义指定访客，visitor_rules.erc 按标签、属性和时间匹配角色。
  卡店目录      shop/card_shop.erc 定义卡包，tiers.erc 定义店铺等级，facilities.erc 定义设施，customers.erc 定义顾客画像和候选台词。
  住家和地图    ui/residence/ 绑定住宅、卡店、装修与公共店面，ui/map/ 绑定背景图。建筑造价、容量、租金和分红见 ../scripts/housing/。
  界面和配色    ui/lobby/ 与 ui/stage.erc 管理首页和剧场入口。ui/themes/ 按加载顺序定义 ui_theme，详细示例见 ui/README.md。
  文本和对白    text/ 按功能存放 ui_text 原文。世界叙事见 text/world/，剧场面板见 text/rpg/，经营与建筑反馈见 text/shop/。翻译放到项目或 Mod 的 localization/。

项目预置角色和卡组以两位顺序号和稳定 ID 命名，例如 characters/20_starlight/01_aria.erc。工作台新建档案的文件名可以直接使用角色 ID。角色 ID 用于存档、立绘与脚本引用，移动文件无需修改 ID。相关文本按页面或功能放在一起。将旧项目迁移到分目录布局时，请移走相应的旧汇总文件，避免同一实体被再次覆盖。

地图编辑器识别 world/maps/00_cities.erc 后，将变更写回节点原文件。新增节点优先放在同一上级的同类节点旁，首批新增的片区或房间没有同组文件时分别写入 maps/91_districts.erc 或 maps/92_rooms.erc。Mod 节点需在 Mod 自身源码中编辑。旧式单文件项目仍写入 world/open_world.erc。

二、用 Mod 覆盖一项数据

在 mods/<id>/data/shop/price.erc 写入下列两行，启用 Mod 后查看卡店采购页。

shop_pack("starter_pack")
    set_cost(90)

修改现有实体时保留实体类型和 ID，只写需要调整的字段。示例设置批发基础价，物流设施仍可能调整实际成交价。游戏进度、玩家输入和库存由后端存档，修改目录不会重新发放开局资金。

EraGameContentRegistry 先读取能探测到的默认 data/，再读工作区 data/，最后按启用顺序读各 Mod 的 data/。每个目录递归扫描 .erc，按路径排序，重复的绝对路径只读一次。用 mods/mod_load_order.json 和各 Mod 的 mod.json 调整顺序与启停状态。相同类型、相同 ID 的后续声明可增量覆盖已加载字段。使用 extends("父 ID") 时先加载父项。集合修改方式以对应配置类型支持的 set_*、add_*、remove_* 为准。

三、原文和翻译共用同一个键

项目或 Mod 的 data/text/shop/counter.erc 可以提供下列原文。

ui_text("shop.counter.rename")
    set_text("店铺已更名为「{name}」。")

在同一个项目或 Mod 的 localization/en-US/shop.json 放入英文译文。

{
    "shop.counter.rename": "Shop renamed to {name}."
}

保留占位符原名，译文可调整顺序。界面文本先查当前语言及同语种变体，再查 ui_text 原文，最后使用调用方传入的默认值或键名。翻译不改变角色 ID、动作键或存档 ID。每层 localization/ 先读 .zip，再读 JSON、PO、CSV 和 TSV 散文件。项目之后按顺序读取已启用 Mod 的语言包。更多格式见 ../localization/README_LOCALIZATION.md。

四、其他输入与边界

  data/monster_genders.json 是可选的卡号映射。怪兽默认 genderless。下例使用原创测试卡号。
  {"overrides":{"90000101":"female"}}

  玩家档案独立于 NPC。支持 male、female、futanari、genderless 四个值。
  卡牌效果脚本放在 cards/scripts/ 的 .lua 中，由决斗引擎读取。游戏规则和口上分别使用 ../scripts/ 的 .ers、.erk。
  资源图片、可选 package/*.pck 和玩家自备的外部卡库按各自资源入口挂载。普通 JSON、.vox、.conf 不会自动转换为 EraScript 配置。

五、修改后如何验证

桌面工作区开启 hot_reload_enabled 后会监听已有目录。首次新建根目录、移动端或无法监听的文件系统可在工坊执行热载。更改启动路径或工作区清单后重新打开该项目。检查配置诊断、当前语言和页面中的实际数值。单纯更新图片未必触发脚本监听。

目录和文本写 .erc，事件与公式写 .ers，口上写 .erk。C# 后端解析内容、检查输入并保存状态，桥接层转发快照和指令，GDScript 处理显示和输入。新增实体类型时同步更新后端 Content/ 下的配置类型、注册和读取逻辑，并添加无头测试。请在独立测试项目验证存档变更。
