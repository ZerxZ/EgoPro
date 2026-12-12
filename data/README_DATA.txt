EgoPro 项目数据目录

文件采用 UTF-8。下列相对路径取自示例项目，空项目只需建立用到的内容。egopro.project.json 定义项目目录、语言和热重载开关。项目数据目录中 game(...) 声明初始地点、默认卡组等参数，示例见 project.erc。

一、从目标找到要改的文件

  角色与属性    characters/ 按城市与身份分组，每人一份 chara 文件。schema/characters/ 按用途定义分类、天赋、能力和数值，schema/cast_traits/ 补充特质。
  世界与地点    world/maps/00_cities.erc 定义城市。各城市子目录的 00_districts.erc 定义片区，其他文件各自定义一个片区的房间。每日词缀在 world/biome_affixes.erc。
  行动与剧情    actions/commands/00_categories.erc 定义分类。actions/commissions.erc 注册剧场委托入口，ui/commissions.erc 定义步骤。story/ 存放 vn_scene，storytellers/ 存放事件模板，cg/ 注册插画。
  卡牌与构筑    cards/10_triad/ 和 cards/20_starter/ 按系列整理，每份预组各占所属系列 decks/ 下的一个文件。duel/defaults.erc 配置单打、双打与试手参数，duel/rules/ 存放赌约、卡灵与素材组合。
  单人内容      solo/ 的 solo_gate、solo_node，missions/ 的 mission，dungeon/ 的 dungeon_relic、dungeon_mystery、dungeon_enemy。
  迷宫翻译      dungeon.relic.<id>.name、desc、short_tag，dungeon.enemy.<id>.name、node_title，dungeon.mystery.<id>.title、body、option_a 至 option_c 以及 option_a_desc 至 option_c_desc。缺译时保留实体原文。通用提示和奇遇结果见 text/dungeon/。
  建设与访客    altersphere/fields/ 按类型定义地块和反应，economy.erc 配置费用、奖励与好感。visitors/ 按角色定义指定访客，visitor_rules.erc 按标签、属性和时间匹配角色。
  卡店目录      shop/card_shop.erc 定义卡包，tiers.erc 定义店铺等级，facilities.erc 定义设施，customers.erc 定义顾客画像和候选台词。
  住家和地图    ui/residence/ 绑定住宅、卡店、装修与公共店面，ui/map/ 绑定背景图。建筑造价、容量、租金和分红见 ../scripts/housing/。
  界面和配色    ui/lobby/ 与 ui/stage.erc 管理首页和剧场入口。ui/themes/ 按加载顺序定义 ui_theme，详细示例见 ui/README.md。
  文本和对白    text/ 按功能存放 ui_text 原文。世界叙事见 text/world/，剧场面板见 text/rpg/，经营与建筑反馈见 text/shop/。翻译放到项目或 Mod 的 localization/。

每个角色、每套预组分别建一个文件。文件名可以带顺序号，例如 characters/20_starlight/01_aria.erc，也可以直接使用角色 ID。角色 ID 用于存档、立绘与脚本引用，移动文件无需修改 ID。相关文本按页面或功能放在一起。将旧项目迁移到分目录布局时，请移走相应的旧汇总文件，避免同一实体被再次覆盖。

地图编辑器识别 world/maps/00_cities.erc 后，将变更写回节点原文件。新增节点优先放在同一上级的同类节点旁，首批新增的片区或房间没有同组文件时分别写入 maps/91_districts.erc 或 maps/92_rooms.erc。Mod 节点需在 Mod 自身源码中编辑。旧式单文件项目仍写入 world/open_world.erc。

二、用 Mod 覆盖一项数据

在 mods/<id>/data/shop/price.erc 写入下列两行，启用 Mod 后查看卡店采购页。

shop_pack("starter_pack")
    set_cost(90)

修改现有实体时保留实体类型和 ID，只写需要调整的字段。示例设置批发基础价，物流设施仍可能调整实际成交价。游戏进度、玩家输入和库存由后端存档，修改目录不会重新发放开局资金。

配置加载器先读默认数据，再读工作区和启用的 Mod。每个目录递归扫描 .erc，按路径排序，重复的绝对路径只读一次。使用 extends("父 ID") 时先加载父项。集合修改方式以对应配置类型支持的 set_*、add_*、remove_* 为准。

三、原文和脚本

  原文在 text/ 声明 ui_text，译文保留原键与 {name} 等命名占位。见 localization/README_LOCALIZATION.md。
  数值函数和对话分别放在 scripts/ 的 .ers、.erk。见 scripts/README_SCRIPTS.txt。
  卡牌效果由决斗引擎读取，示例项目中的 .lua 位于 data/cards/scripts/。
  data/monster_genders.json 是可选的卡号映射。怪兽默认 genderless。下例使用原创测试卡号。
  {"overrides":{"90000101":"female"}}

修改后在隔离工作区重载，检查配置诊断，再比较实际画面和存档。初始资金、住宅和初始卡组请用新故事验证。旧档需要单独核对迁移情况。
