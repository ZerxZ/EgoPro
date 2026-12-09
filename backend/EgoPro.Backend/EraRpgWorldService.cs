using System.Text.Json;
using System.Text.Json.Serialization;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>
/// Semantic role of a 2D room tile inside a Starlight City District (drives NPC daily routines &amp; event placement).
/// </summary>
public enum RpgRoomPoiKind
{
	Plaza = 0,
	ArenaCourt = 1,
	ShopCounter = 2,
	ShelterRest = 3,
	RaidEntry = 4,
	DropPodSpot = 5,
	CaravanPlaza = 6,
	HomeBedroom = 7,
}

public sealed record RpgDistrictDef(
	string Id,
	string Name,
	string Subtitle,
	string Icon,
	string AccentHex,
	float NodeX,
	float NodeY,
	string EntryRoomId,
	string[] ConnectedDistrictIds,
	string CityId = "city_starlight",
	string BackgroundKey = "");

public sealed record RpgRoomDef(
	string Id,
	string DistrictId,
	int GridX,
	int GridY,
	string Name,
	string Icon,
	string Description,
	RpgRoomPoiKind PoiKind,
	bool CanSleepHere = false,
	bool HasCardShopCounter = false,
	bool IsTransitStation = false,
	float NodeX = 0.5f,
	float NodeY = 0.5f,
	string[]? ConnectedRoomIds = null);

public enum RpgNpcJobKind
{
	WanderSocialize = 0,
	VisitCardShop = 1,
	SeekDuelArena = 2,
	RestAtShelter = 3,
	FollowingPlayer = 4,
}

public sealed class RpgNpcState
{
	public string Id { get; set; } = "";
	public string Name { get; set; } = "";
	public string Title { get; set; } = "";
	public EraGender Gender { get; set; } = EraGender.Female;
	public string AvatarKey { get; set; } = "";
	public string AccentHex { get; set; } = "#38BDF8";
	public string PreferredDeckId { get; set; } = "builtin:ego_resonance";
	public string HomeDistrictId { get; set; } = "dist_starlight_city";
	public string CurrentRoomId { get; set; } = "city_hall";
	public int Favorability { get; set; } = 120;
	public float DuelDrive { get; set; } = 55f;
	public float ShopCuriosity { get; set; } = 45f;
	public float Rest { get; set; } = 82f;
	public float Mood { get; set; } = 78f;
	public RpgNpcJobKind CurrentJob { get; set; } = RpgNpcJobKind.WanderSocialize;
	public string ThoughtTag { get; set; } = "🃏 调试 Ego 卡组";
	public int TalkStage { get; set; }
	public int DuelsFought { get; set; }
	public bool IsFollowingPlayer { get; set; }
	public int CompanionOrder { get; set; }
	public bool IsCardSpirit { get; set; }
	public bool IsUnlocked { get; set; } = true;
	public bool IsFavorite { get; set; }
	public int FavoriteSlot { get; set; }
	public bool AssignedToShop { get; set; }
	public string OutfitTag { get; set; } = "BODY";
	public int LinkedCardCode { get; set; }
	public string PersonalityArchetype { get; set; } = "energetic";
	public string SpeechStyleKey { get; set; } = "";
	public string CustomDialogColorHex { get; set; } = "";
}

/// <summary>
/// Structured narrative entry rendered by the 2D Stationery Dialogue Feed:
/// <c>npc_speech</c> (left card), <c>player_speech</c> (right mirrored card),
/// <c>narration</c> (prose with inline highlight quote), <c>thought</c> (dashed ✦ 心声 bar),
/// <c>incident</c> (Storyteller dispatch), or <c>system</c> (timestamped log).
/// </summary>
public sealed class RpgFeedEntry
{
	public int Seq { get; set; }
	public string Kind { get; set; } = "system";
	public string Timestamp { get; set; } = "08:30";
	public string SpeakerId { get; set; } = "";
	public string SpeakerName { get; set; } = "";
	public string AvatarKey { get; set; } = "";
	public string AccentHex { get; set; } = "#94A3B8";
	public int Favorability { get; set; } = -1;
	public string MoodGlyph { get; set; } = "☀";
	public string Text { get; set; } = "";
	public string HighlightQuote { get; set; } = "";
	public string TagLabel { get; set; } = "";
}

public sealed class EraRpgSaveData
{
	public int SchemaVersion { get; set; } = 3;
	public EraWorldGameMode GameMode { get; set; } = EraWorldGameMode.Story;
	public bool AutoGenericKojo { get; set; } = true;
	public int ActiveSaveSlotId { get; set; } = 1;
	public int OverworldSeed { get; set; } = 202607;
	public int Day { get; set; } = 1;
	public int MinuteOfDay { get; set; } = 8 * 60 + 30;
	public int WeatherIndex { get; set; }
	public string CurrentRoomId { get; set; } = "city_hall";
	public string SelectedTargetNpcId { get; set; } = "aria";
	public bool IsGroupInteractionMode { get; set; }
	public int Stamina { get; set; } = 100;
	public int MaxStamina { get; set; } = 100;
	public int Spirit { get; set; } = 100;
	public int MaxSpirit { get; set; } = 100;
	public int Mood { get; set; } = 86;
	public int TotalDuelsPlayed { get; set; }
	public int TotalDuelsWon { get; set; }
	public int TotalExplorations { get; set; }
	public List<string> VisitedRoomIds { get; set; } = ["city_hall"];
	public List<RpgNpcState> Npcs { get; set; } = [];
	public List<RpgFeedEntry> RecentFeed { get; set; } = [];
	public Dictionary<string, string> ScriptFlags { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// Pure C# 14 / .NET 10 Open-World Exploration + SLG Daily Life + Multi-Character World Simulation Engine:
/// zero Godot dependencies; loads Cities, Districts, Rooms &amp; Cast from external EraScript (.erc/.ers) via <see cref="World.OpenWorldCatalog"/>,
/// drives GoRogue 3×3 Nine-Grid per City, 24-hour time/weather/day cycle, autonomous NPC routines &amp; companion party, and JSON persistence.
/// </summary>
public sealed partial class EraRpgWorldService
{
	public const int MaxPartySize = 3;
	private const int MaxFeedEntries = 56;

	private static readonly JsonSerializerOptions s_jsonOptions = new()
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		Converters = { new JsonStringEnumConverter() },
	};

	private static readonly string[] s_weathers = ["晴朗", "微云", "樱风晴空", "细雨微凉"];
	private static readonly string[] s_weatherIconKeys = ["star", "sparkles", "sparkles", "zap"];
	private static readonly string[] s_weekdays = ["周一", "周二", "周三", "周四", "周五", "周六", "周日"];

	private static readonly IReadOnlyList<RpgDistrictDef> s_districts =
	[
		new("dist_starlight_city", "星辉城区", "现代决斗核心街区 · 决斗馆与中央大厅", "🏙", "#38BDF8", 0.50f, 0.50f, "city_hall",
			["dist_home_shop", "dist_academy", "dist_commercial", "dist_waterfront", "dist_amphitheater"]),
		new("dist_home_shop", "玩家卡店据点", "你的专属旗舰卡店与私人起居室（可就寝存档）", "🏪", "#FBBF24", 0.80f, 0.50f, "home_shop_floor",
			["dist_starlight_city", "dist_waterfront", "dist_harbor"]),
		new("dist_academy", "星辉决斗学院", "红/蓝双宿与露天照明球场 · 牌手切磋圣地", "🎓", "#60A5FA", 0.50f, 0.18f, "acad_campus_court",
			["dist_starlight_city", "dist_observatory", "dist_waterfront"]),
		new("dist_commercial", "西区商业大道", "卡牌精品馆、星光咖啡厅与街头对战角", "🛍", "#C084FC", 0.20f, 0.50f, "comm_promenade",
			["dist_starlight_city", "dist_observatory", "dist_workshop"]),
		new("dist_waterfront", "东岸樱溪公园", "清溪玻璃天桥、樱花小径与亲水观景亭", "🌉", "#34D399", 0.80f, 0.18f, "water_glass_bridge",
			["dist_starlight_city", "dist_academy", "dist_home_shop"]),
		new("dist_amphitheater", "南区星轨剧场", "高地环形锦标赛舞台与古符文柱遗迹", "🏟", "#FB7185", 0.50f, 0.82f, "amph_center_stage",
			["dist_starlight_city", "dist_workshop", "dist_harbor"]),
		new("dist_observatory", "北域天文塔台", "云端星象观星穹顶 · 卡灵共鸣圣地", "🔭", "#818CF8", 0.20f, 0.18f, "obs_deck",
			["dist_academy", "dist_commercial"]),
		new("dist_workshop", "旧城机械工坊", "决斗盘锻造厂与全息蓝图构筑工作室", "⚙", "#FB923C", 0.20f, 0.82f, "wrk_forge",
			["dist_commercial", "dist_amphitheater"]),
		new("dist_harbor", "星海港湾夜市", "玻璃灯塔栈桥 · 远洋商队与海风夜市", "⚓", "#2DD4BF", 0.80f, 0.82f, "hrb_boardwalk",
			["dist_home_shop", "dist_amphitheater"]),
	];

	private static readonly IReadOnlyList<RpgRoomDef> s_rooms =
	[
		// 1. 星辉城区 (3x3 tile grid)
		new("city_stadium", "dist_starlight_city", 1, 0, "星辉决斗馆", "🏛",
			"挑高玻璃幕墙折射着柔和天光，全息卡盘在中央场地上泛起淡蓝波纹，空气里弥漫着决斗前特有的紧张与雀跃。", RpgRoomPoiKind.ArenaCourt),
		new("city_east_plaza", "dist_starlight_city", 2, 0, "东星轨广场", "✨",
			"开阔整洁的现代石板广场，抬头可见高轨决斗卫星划过的银白航迹，是星轨空投最常降落的区域。", RpgRoomPoiKind.DropPodSpot),
		new("city_atelier", "dist_starlight_city", 0, 1, "牌匠工坊街", "🛠",
			"橱窗里陈列着手工卡套、金属卡盒与最新期的「Ego」构筑杂志，牌手们常在此交流组卡心得。", RpgRoomPoiKind.ShelterRest),
		new("city_hall", "dist_starlight_city", 1, 1, "星辉决斗大厅", "★",
			"星辉城区的交通与社交枢纽。大屏幕实时滚动着街区排名与今日赏金委托，来往牌手络绎不绝。", RpgRoomPoiKind.ArenaCourt),
		new("city_shop_branch", "dist_starlight_city", 2, 1, "卡店城区橱窗", "🏪",
			"面向主街的透明展示橱窗，实时同步着你的卡店货架行情，路过的收藏家总忍不住驻足打量。", RpgRoomPoiKind.ShopCounter, HasCardShopCounter: true),
		new("city_south_gate", "dist_starlight_city", 1, 2, "星辉南大门", "🚧",
			"高耸的银灰拱门连接城外大道，来自外区的踢馆牌手与远行旅人多半从这里踏入星辉城区。", RpgRoomPoiKind.RaidEntry),
		new("city_station", "dist_starlight_city", 2, 2, "中央磁浮车站", "🚆",
			"干净明亮的无人磁浮站台，随时可以乘车快速往返六大城区与玩家卡店据点。", RpgRoomPoiKind.CaravanPlaza, IsTransitStation: true),

		// 2. 玩家卡店据点 (3x3 tile grid)
		new("home_bedroom", "dist_home_shop", 1, 0, "店长私人卧室", "🛏",
			"二楼安静温暖的个人房间，书桌上整齐摞着卡组草稿与日程笔记。躺下来就能结束今天、彻底恢复体力与精气。", RpgRoomPoiKind.HomeBedroom, CanSleepHere: true),
		new("home_storage", "dist_home_shop", 0, 1, "藏卡室与调牌桌", "📚",
			"恒温防潮的单卡收藏柜靠墙排开，台灯下的牌垫非常适合静心微调你的「Ego」核心构筑。", RpgRoomPoiKind.ShelterRest),
		new("home_shop_floor", "dist_home_shop", 1, 1, "旗舰卡店营业厅", "🏪",
			"属于你的星辉旗舰卡店！玻璃展柜熠熠生辉，随时可以开门迎客、拆开 Ego 补充包并亲自以牌促单。", RpgRoomPoiKind.ShopCounter, HasCardShopCounter: true),
		new("home_duel_table", "dist_home_shop", 2, 1, "店内试牌对战桌", "⚔",
			"店里特设的精致双人试牌桌，老顾客与牌友常喜欢在这里跟你切磋检验新卡手感。", RpgRoomPoiKind.ArenaCourt),
		new("home_courtyard", "dist_home_shop", 1, 2, "店前樱花庭院", "🌿",
			"铺着浅灰石砖的前院，商队访客、星轨补给舱或是前来踢馆的不速之客都会在这里停步。", RpgRoomPoiKind.CaravanPlaza),
		new("home_stop", "dist_home_shop", 2, 2, "据点磁浮站", "🚆",
			"紧邻卡店的便捷轻轨站点，几分钟就能直达星辉城区或西区商业大道。", RpgRoomPoiKind.RaidEntry, IsTransitStation: true),

		// 3. 星辉决斗学院 (3x3 tile grid)
		new("acad_main_hall", "dist_academy", 1, 0, "学院大礼堂", "🏛",
			"悬挂着历届决斗冠军旗帜的现代礼堂，安静庄严，适合赛前静坐调整思路。", RpgRoomPoiKind.ShelterRest),
		new("acad_red_dorm", "dist_academy", 0, 1, "红宿特训室", "🔴",
			"热血洋溢的实战切磋室，空气里满是拍卡与欢呼声，最适合高强度实战磨炼卡组。", RpgRoomPoiKind.ArenaCourt),
		new("acad_campus_court", "dist_academy", 1, 1, "露天照明主球场", "⚔",
			"学院中央标志性的双人露天决斗球场，四周环绕着高功率灯塔与观战看台。", RpgRoomPoiKind.DropPodSpot),
		new("acad_blue_lib", "dist_academy", 2, 1, "蓝宿战术资料室", "📘",
			"安静整洁的理论阅览室，收藏着 Ego 宇宙规则演进史与高阶连锁解析文献。", RpgRoomPoiKind.ShelterRest),
		new("acad_gate", "dist_academy", 1, 2, "学院正门广场", "🚪",
			"宽阔的迎宾校门，校外挑战者与巡游商队常在此与学生们交换稀有单卡。", RpgRoomPoiKind.RaidEntry, IsTransitStation: true),
		new("acad_cafeteria", "dist_academy", 2, 2, "学院咖啡露台", "☕",
			"飘着现磨咖啡与黄油松饼香气的阳光露台，小憩片刻就能迅速补回精气与心情。", RpgRoomPoiKind.CaravanPlaza),

		// 4. 西区商业大道 (3x3 tile grid)
		new("comm_boutique", "dist_commercial", 1, 0, "高阶卡册精品馆", "✨",
			"柔和射灯打在极罕闪卡展柜上，是打听市价波动与偶遇罕贵收藏家的绝佳去处。", RpgRoomPoiKind.ShopCounter, HasCardShopCounter: true),
		new("comm_cafe", "dist_commercial", 0, 1, "星光卡牌咖啡馆", "☕",
			"原木桌椅与轻爵士乐交织出慵懒氛围，卡座里三三两两坐着正在复盘牌局的牌手。", RpgRoomPoiKind.ShelterRest),
		new("comm_promenade", "dist_commercial", 1, 1, "商业步行街中庭", "🛍",
			"人声鼎沸的玻璃穹顶商业中庭，巡游商队与街头活动经常在这里搭台亮相。", RpgRoomPoiKind.CaravanPlaza, IsTransitStation: true),
		new("comm_street_duel", "dist_commercial", 2, 1, "街头自由对战角", "⚡",
			"摆满便携式决斗终端的霓虹街角，路过的牌手一言不合就会亮出卡组切磋一番。", RpgRoomPoiKind.ArenaCourt),
		new("comm_west_gate", "dist_commercial", 1, 2, "西区商街入口", "🚧",
			"连接城外商路的繁华入口，偶有好胜的卡团成员前来试探街区实力。", RpgRoomPoiKind.RaidEntry),

		// 5. 东岸樱溪公园 (3x3 tile grid)
		new("water_sakura_path", "dist_waterfront", 1, 0, "樱花漫步小径", "🌸",
			"淡粉花瓣随风掠过河岸石阶，清净雅致，时常有散步的牌手在此放空思绪。", RpgRoomPoiKind.DropPodSpot),
		new("water_glass_bridge", "dist_waterfront", 0, 1, "清溪玻璃天桥", "🌉",
			"横跨清澈溪流的现代玻璃桥，微风拂面，在这里展开水韵对决别有一番意境。", RpgRoomPoiKind.ArenaCourt),
		new("water_pavilion", "dist_waterfront", 1, 1, "东岸亲水观景亭", "🍵",
			"极简钢木结构的河畔凉亭，听着潺潺水声整理手牌，能让人迅速沉淀心境。", RpgRoomPoiKind.ShelterRest),
		new("water_pier", "dist_waterfront", 2, 1, "星河观景码头", "⛵",
			"停靠着水上巴士与观光游艇的木质码头，也是跨区来往的风景线节点。", RpgRoomPoiKind.CaravanPlaza, IsTransitStation: true),
		new("water_embankment", "dist_waterfront", 1, 2, "溪岸长堤", "🌊",
			"视野开阔的河堤步道，偶尔会有远道而来的挑战者顺着河岸找上门来。", RpgRoomPoiKind.RaidEntry),

		// 6. 南区星轨剧场 (3x3 tile grid)
		new("amph_north_steps", "dist_amphitheater", 1, 0, "剧场北石阶", "🪜",
			"通往高地剧场的宏伟石阶，每隔数步便立着一座泛着淡金微光的符文灯柱。", RpgRoomPoiKind.RaidEntry, IsTransitStation: true),
		new("amph_ruins", "dist_amphitheater", 0, 1, "星轨古符文柱", "❖",
			"高地边缘的四座古老石柱，据说铭刻着最早以卡牌平息纷争的誓言，灵气汇聚。", RpgRoomPoiKind.DropPodSpot),
		new("amph_center_stage", "dist_amphitheater", 1, 1, "环形决斗主舞台", "🏆",
			"阶梯状看台环抱的露天星轨主舞台！联盟锦标赛与高额悬赏决斗的荣耀殿堂。", RpgRoomPoiKind.ArenaCourt),
		new("amph_lounge", "dist_amphitheater", 2, 1, "选手备战休息区", "🛋",
			"半开放式选手休憩区，提供冰饮与战术白板，供参赛者赛前休整。", RpgRoomPoiKind.ShelterRest),
		new("amph_plaza", "dist_amphitheater", 1, 2, "高地商队广场", "🐪",
			"俯瞰整座星辉城的南侧观景广场，远行卡牌商队常在此摆摊以牌议价。", RpgRoomPoiKind.CaravanPlaza),

		// 7. 北域天文塔台 (3x3 tile grid)
		new("obs_dome", "dist_observatory", 1, 0, "星象天穹厅", "🌌",
			"悬浮星盘在深蓝穹顶下静静旋转，与卡灵产生共鸣时仿佛能听见星轨回响。", RpgRoomPoiKind.DropPodSpot),
		new("obs_skybridge", "dist_observatory", 0, 1, "云端玻璃天桥", "🌠",
			"凌空架设在云雾之上的弧形玻璃廊道，晚风清冽，视野可一览整座星辉城。", RpgRoomPoiKind.ShelterRest),
		new("obs_deck", "dist_observatory", 1, 1, "星轨观星主台", "🔭",
			"北域最高处的环状星象露台，星盘微光折射在全息卡盘上，格外适合卡灵契约对局。", RpgRoomPoiKind.ArenaCourt),
		new("obs_resonance", "dist_observatory", 2, 1, "卡灵共振圣所", "✦",
			"静谧的水晶大厅内陈列着古老星辉碑文，是召唤与倾听卡灵心声的绝佳场所。", RpgRoomPoiKind.ShelterRest),
		new("obs_station", "dist_observatory", 1, 2, "高空磁浮站台", "🚆",
			"连接北域塔台与城区的悬空轨道站点，流光列车每刻钟穿云驶过。", RpgRoomPoiKind.CaravanPlaza, IsTransitStation: true),

		// 8. 旧城机械工坊 (3x3 tile grid)
		new("wrk_blueprint", "dist_workshop", 1, 0, "全息蓝图工坊", "📐",
			"暖黄台灯与青色全息图纸交织，牌匠们常在此测试最新卡组构筑与卡盒配件。", RpgRoomPoiKind.ShelterRest),
		new("wrk_vault", "dist_workshop", 0, 1, "精工卡盒库房", "🧰",
			"一排排恒温密封金属柜整齐罗列，陈列着限量卡套与高阶构筑零件。", RpgRoomPoiKind.ShopCounter, HasCardShopCounter: true),
		new("wrk_forge", "dist_workshop", 1, 1, "决斗盘锻造厂", "⚙",
			"红砖与钢梁构筑的蒸汽赛博工坊，火花四溅间诞生出最可靠的定制决斗盘。", RpgRoomPoiKind.ArenaCourt),
		new("wrk_holo_test", "dist_workshop", 2, 1, "全息投影试验场", "⚡",
			"配备高功率全息引擎的封闭演练室，适合检验高爆发展开与怪兽立体特效。", RpgRoomPoiKind.DropPodSpot),
		new("wrk_station", "dist_workshop", 1, 2, "工坊轻轨站点", "🚆",
			"旧城红砖拱顶下的轻轨站，来往的工匠与牌手拎着金属卡箱匆匆登车。", RpgRoomPoiKind.RaidEntry, IsTransitStation: true),

		// 9. 星海港湾夜市 (3x3 tile grid)
		new("hrb_lighthouse", "dist_harbor", 1, 0, "玻璃灯塔观景台", "🗼",
			"矗立在防波堤尽头的全透明星光灯塔，夜风携着微咸海气拂过栏杆。", RpgRoomPoiKind.DropPodSpot),
		new("hrb_market", "dist_harbor", 0, 1, "海风卡片夜市", "🏮",
			"暖金灯笼连绵成片的海滨集市，各地旅人与卡商在此叫卖珍稀异画单卡。", RpgRoomPoiKind.ShopCounter, HasCardShopCounter: true),
		new("hrb_boardwalk", "dist_harbor", 1, 1, "港湾灯火栈桥", "⚓",
			"倒映着漫天星河与暖金灯影的亲海木栈道，海浪轻拍堤岸，氛围浪漫惬意。", RpgRoomPoiKind.CaravanPlaza),
		new("hrb_pier", "dist_harbor", 2, 1, "远洋决斗邮轮堤", "🛳",
			"停泊着星辉决斗邮轮的深水泊位，不时有跨海而来的强敌在此下战书。", RpgRoomPoiKind.ArenaCourt),
		new("hrb_station", "dist_harbor", 1, 2, "港湾磁浮车站", "🚆",
			"紧邻海滨长廊的开放式轨交站，坐上列车即可快速返回城中或自家卡店。", RpgRoomPoiKind.RaidEntry, IsTransitStation: true),
	];

	private readonly object _sync = new();
	private readonly string _saveFilePath;
	private readonly PlayerCardShopService _cardShop;
	private readonly EgoDuelStorytellerService _storyteller;
	private readonly Func<EraPlayerProfile> _playerProfileProvider;
	private readonly Dictionary<string, RpgDistrictDef> _districtsById;
	private readonly Dictionary<string, RpgRoomDef> _roomsById;
	private readonly Random _rng;
	private EraRpgSaveData _state = new();
	private int _feedSeq;
	private int _snapshotRevision = 1;
	private bool _loadedFromExistingSaveFile;
	private string _lastStatusMessage = "欢迎回到星辉城。";
	private RoguelikeOverworldLayout _overworldLayout = null!;

	private EraPlayerProfile CurrentPlayerProfile => _playerProfileProvider();

	public EraRpgWorldService(
		string saveFilePath,
		PlayerCardShopService cardShop,
		EgoDuelStorytellerService storyteller,
		Func<EraPlayerProfile> playerProfileProvider,
		int? seed = null,
		EraGameContentSnapshot? initialContent = null)
	{
		_saveFilePath = saveFilePath;
		_cardShop = cardShop;
		_storyteller = storyteller;
		_playerProfileProvider = playerProfileProvider;
		_rng = seed.HasValue ? new Random(seed.Value) : new Random();
		_districtsById = new Dictionary<string, RpgDistrictDef>(StringComparer.Ordinal);
		_roomsById = new Dictionary<string, RpgRoomDef>(StringComparer.Ordinal);

		InitializeOpenWorldCatalogInternal(initialContent);
		LoadOrInitializeState();
		MergeMissingCharactersFromCatalogLocked();
		RebuildOverworldLayoutInternal();
		_cardShop.CardPulledResonanceResolver = HandleCardPulledResonance;
	}

	private void RebuildOverworldLayoutInternal(bool proceduralCluster = false)
	{
		if (_state.OverworldSeed == 0)
			_state.OverworldSeed = 202607;
		_openWorld.RebuildAllCityLayouts(_state.OverworldSeed, proceduralCluster);
		string curCity = _openWorld.ResolveCityIdForRoom(GetCurrentRoomInternal().Id);
		_overworldLayout = _openWorld.GetCityOverworldLayout(curCity);
	}

	private string BuildDistrictRoomMaskInternal(string districtId) =>
		_openWorld.BuildDistrictRoomMask(districtId);

	/// <summary>Regenerates an organic Roguelike Grid-Room overworld floorplan, orthogonal corridors, and daily biome modifiers with a fresh seed.</summary>
	public ExplorationActionOutcome RerollOverworldTopologyTyped()
	{
		lock (_sync)
		{
			_state.OverworldSeed = _rng.Next(100000, 999999);
			RebuildOverworldLayoutInternal(proceduralCluster: true);
			AppendSystemEntry($"✦ 肉鸽格子大地图已按新种子 #{_state.OverworldSeed} 重新生成有机正交地牢结构与今日区域词缀！");
			_lastStatusMessage = $"已生成全新肉鸽格子地图与词缀（种子 #{_state.OverworldSeed}）！";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public IReadOnlyList<RpgDistrictDef> Districts => _dynamicDistricts;
	public IReadOnlyList<RpgRoomDef> Rooms => _dynamicRooms;

	/// <summary>Optional hook invoked after sleeping/advancing to a new day so <see cref="WorldSaveSlotService"/> can rotate autosaves.</summary>
	public Action<string>? OnAutoSaveRequested { get; set; }

	public EraRpgSaveData ExportSaveDataCopy()
	{
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(_state, s_jsonOptions);
			return JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions) ?? new EraRpgSaveData();
		}
	}

	public void ImportSaveData(EraRpgSaveData data)
	{
		ArgumentNullException.ThrowIfNull(data);
		lock (_sync)
		{
			string json = JsonSerializer.Serialize(data, s_jsonOptions);
			EraRpgSaveData copy = JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions) ?? new EraRpgSaveData();
			copy.VisitedRoomIds ??= [];
			copy.Npcs ??= [];
			copy.RecentFeed ??= [];
			if (!_roomsById.ContainsKey(copy.CurrentRoomId))
				copy.CurrentRoomId = "city_hall";
			_state = copy;
			MarkRoomVisitedInternal(_state.CurrentRoomId);
			EnsureDefaultCardSpiritsPresent();
			if (_state.OverworldSeed == 0) _state.OverworldSeed = 202607;
			RebuildOverworldLayoutInternal();
			_feedSeq = _state.RecentFeed.Count > 0 ? _state.RecentFeed.Max(static e => e.Seq) : 0;
			EnsureValidTargetInCurrentRoom();
			_lastStatusMessage = $"已读取存档：第 {_state.Day} 日 ({GetWeekdayLabel()}) {FormatClock()} · {GetCurrentRoomInternal().Name}";
			_snapshotRevision++;
			SaveStateSafe();
		}
	}

	public void ResetForNewGame(WorldNewGameOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);
		lock (_sync)
		{
			_feedSeq = 0;
			_state = CreateFreshInitialState(options.GameMode, options.AutoGenericKojo, options.TargetSaveSlot);
			_state.OverworldSeed = _rng.Next(100000, 999999);
			RebuildOverworldLayoutInternal();
			EnsureDefaultCardSpiritsPresent();

			if (options.GameMode == EraWorldGameMode.Free)
			{
				foreach (RpgNpcState npc in _state.Npcs)
				{
					if (npc.IsCardSpirit)
					{
						npc.IsUnlocked = true;
						npc.ThoughtTag = "自由模式已解锁 · 可随时召唤具现";
					}
				}
			}

			string pName = string.IsNullOrWhiteSpace(options.PlayerName) ? EraGenderRules.DefaultPlayerName : options.PlayerName.Trim();
			string modeLabel = options.GameMode == EraWorldGameMode.Free ? "自由模式" : "故事模式";
			string deckLabel = FormatDeckDisplayName(options.StarterDeckId);

			AppendNarrationEntry(
				$"【{modeLabel} · 新旅程开启】清晨的日光穿透【星辉城区 · 星辉决斗大厅】的弧形玻璃穹顶。{pName} 整装携带着初始卡组「{deckLabel}」踏入星辉城——在这里，你可以切磋决斗、结交同行伙伴、经营专属卡店、唤醒卡灵并攀登星轨分支迷宫塔。",
				$"“{pName} 的全新星辉物语正式启幕”");
			AppendNpcSpeechEntry(_state.Npcs[0],
				$"欢迎来到星辉城，{pName}！你选的「{deckLabel}」手感很棒呢。大厅里雷欧和莲都在——先随便逛逛、打场切磋，或者打开顶部【迷宫塔】【卡灵】体验星辉城的全部玩法吧！");
			if (options.GameMode == EraWorldGameMode.Free)
				AppendSystemEntry("✦ 自由模式特权已生效：全部星辉/Ego 卡灵已解锁，初始资金与卡店启动资源已全部到位！");
			AppendThoughtEntry("全新存档已经就绪——今天也从星辉决斗大厅出发吧。");

			EnsureValidTargetInCurrentRoom();
			_lastStatusMessage = $"欢迎开启{modeLabel}新旅程，{pName}！";
			_snapshotRevision++;
			SaveStateSafe();
		}
	}

	public bool HasExistingWorldSaveFile() => _loadedFromExistingSaveFile;

	/// <summary>
	/// Returns the immutable strongly-typed <see cref="ExplorationUiSnapshot"/> for the Orbital Ring UI.
	/// Strictly omits Duel LP. Zero Godot dependencies.
	/// </summary>
	public ExplorationUiSnapshot GetExplorationSnapshot()
	{
		lock (_sync)
		{
			return BuildExplorationSnapshotInternal();
		}
	}

	public IReadOnlyDictionary<string, object?> GetSnapshot()
	{
		lock (_sync)
		{
			return BuildSnapshotInternal();
		}
	}

	/// <summary>Toggles multi-character all-present interaction mode (<c>[全员互动]</c>).</summary>
	public ExplorationActionOutcome ToggleGroupInteractionMode()
	{
		lock (_sync)
		{
			_state.IsGroupInteractionMode = !_state.IsGroupInteractionMode;
			string msg = _state.IsGroupInteractionMode
				? "已切换为「全员互动」模式：日常对话与赠礼将面向同室全部在场角色。"
				: "已切换回单人焦点模式：指令将面向当前选定目标。";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Promotes a traveling companion to lead 2v2 Tag Duel partner (<c>CompanionOrder = 1</c>).</summary>
	public ExplorationActionOutcome SetLeadCompanionTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsFollowingPlayer);
			if (npc is null)
				return new ExplorationActionOutcome(false, "该角色目前不在同行队伍中。", BuildExplorationSnapshotInternal());

			int order = 2;
			foreach (RpgNpcState other in _state.Npcs.Where(static n => n.IsFollowingPlayer).OrderBy(static n => n.CompanionOrder))
			{
				if (other.Id == npc.Id)
				{
					other.CompanionOrder = 1;
					other.ThoughtTag = "主搭档 · 随时可 2v2 联手";
				}
				else
				{
					other.CompanionOrder = order++;
				}
			}
			_state.SelectedTargetNpcId = npc.Id;
			string msg = $"已将「{npc.Name}」设为 2v2 双打主搭档。";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SelectTargetNpcTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) &&
				string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "该角色当前不在同一地点。", BuildExplorationSnapshotInternal());

			_state.SelectedTargetNpcId = npc.Id;
			_state.IsGroupInteractionMode = false;
			string msg = $"当前焦点已切换为「{npc.Name}」。";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome MoveToRoomTyped(string targetRoomId)
	{
		var legacy = MoveToRoom(targetRoomId);
		bool ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
		string msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		lock (_sync)
		{
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome TravelToDistrictTyped(string districtId)
	{
		var legacy = TravelToDistrict(districtId);
		bool ok = legacy.TryGetValue("success", out var s) && s is bool b && b;
		string msg = legacy.TryGetValue("message", out var m) && m is string str ? str : "";
		lock (_sync)
		{
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome ToggleCompanionTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = ResolveTargetInternal(npcId);
			if (npc is null)
				return new ExplorationActionOutcome(false, "当前房间没有可同行或暂别的角色。", BuildExplorationSnapshotInternal());

			bool wasFollowing = npc.IsFollowingPlayer;
			var res = wasFollowing ? DismissCompanion(npc.Id) : InviteCompanion(npc.Id);
			bool ok = res.TryGetValue("success", out var s) && s is bool b && b;
			string msg = res.TryGetValue("message", out var m) && m is string str ? str : "";
			_lastStatusMessage = msg;
			_snapshotRevision++;
			return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Dispatches Era-numbered commands (<c>[100]</c>–<c>[400]</c>) and returns an immutable <see cref="ExplorationActionOutcome"/>
	/// with optional <see cref="PendingExplorationDuelLaunch"/> or modal panel trigger.
	/// </summary>
	public ExplorationActionOutcome ExecuteCommandByCode(int commandCode)
	{
		(EraCommandDef Cmd, string RoomId, string TargetId)? pendingEraCmd = null;
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			RpgNpcState? target = ResolveTargetInternal(null);
			var party = _state.Npcs
				.Where(static n => n.IsFollowingPlayer)
				.OrderBy(static n => n.CompanionOrder)
				.ToList();

			switch (commandCode)
			{
				case 100: // 日常对话 / 全员畅谈
				{
					string act = _state.IsGroupInteractionMode ? "group_chat" : "talk";
					var res = ExecuteAction(act, target?.Id);
					return WrapLegacyOutcome(res);
				}
				case 101: // 1v1 决斗
				{
					var roomIncs = GetMappedIncidentsForRoomInternal(room.Id);
					var duelInc = roomIncs.FirstOrDefault(static i => i.RequiresDuel);
					if (duelInc is not null && target is null)
					{
						var launch = new PendingExplorationDuelLaunch(
							ModeKey: "single_1v1",
							OpponentName: duelInc.OpponentName,
							BotDeckId: duelInc.BotDeckId,
							PartnerName: "",
							PartnerDeckId: "",
							Opp2DeckId: "",
							NpcId: "",
							PartnerNpcId: "",
							IncidentId: duelInc.IncidentId,
							ShopCustomerId: "");
						string msg = $"迎战「{duelInc.OpponentName}」，展开 1v1 决斗！";
						_lastStatusMessage = msg;
						_snapshotRevision++;
						return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal(), DuelLaunch: launch);
					}

					if (target is null)
					{
						const string emptyMsg = "当前房间暂无可切磋的决斗对手，可先在右侧雷达图移动寻找牌手。";
						_lastStatusMessage = emptyMsg;
						return new ExplorationActionOutcome(false, emptyMsg, BuildExplorationSnapshotInternal());
					}

					var duel1v1 = new PendingExplorationDuelLaunch(
						ModeKey: "single_1v1",
						OpponentName: target.Name,
						BotDeckId: target.PreferredDeckId,
						PartnerName: "",
						PartnerDeckId: "",
						Opp2DeckId: "",
						NpcId: target.Id,
						PartnerNpcId: "",
						IncidentId: "",
						ShopCustomerId: "");
					string okMsg = $"已向「{target.Name}」发起 1v1 决斗！";
					_lastStatusMessage = okMsg;
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, okMsg, BuildExplorationSnapshotInternal(), DuelLaunch: duel1v1);
				}
				case 102: // 2v2 双打
				{
					RpgNpcState? partner = party.Count > 0 ? party[0] : target;
					if (partner is null)
					{
						const string needPartner = "需要先邀请一位伙伴同行（或在有角色同室时）才能展开 2v2 搭档双打。";
						_lastStatusMessage = needPartner;
						return new ExplorationActionOutcome(false, needPartner, BuildExplorationSnapshotInternal());
					}

					// Choose primary rival: non-partner NPC in room, or room incident challenger, or district sparring rival
					RpgNpcState? rival1 = _state.Npcs.FirstOrDefault(n =>
						n.Id != partner.Id &&
						string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));
					RpgNpcState? rival2 = _state.Npcs.FirstOrDefault(n =>
						n.Id != partner.Id &&
						(rival1 is null || n.Id != rival1.Id) &&
						string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));

					string oppName = rival1?.Name ?? "星辉双打挑战组";
					string opp1Deck = rival1?.PreferredDeckId ?? "builtin:ego_resonance";
					string opp2Deck = rival2?.PreferredDeckId ?? "builtin:vanguard_leon";
					var launch2v2 = new PendingExplorationDuelLaunch(
						ModeKey: "tag_2v2",
						OpponentName: oppName,
						BotDeckId: opp1Deck,
						PartnerName: partner.Name,
						PartnerDeckId: partner.PreferredDeckId,
						Opp2DeckId: opp2Deck,
						NpcId: rival1?.Id ?? "",
						PartnerNpcId: partner.Id,
						IncidentId: "",
						ShopCustomerId: "");
					string msg2v2 = $"与搭档「{partner.Name}」联手，展开 2v2 双打对决！";
					_lastStatusMessage = msg2v2;
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, msg2v2, BuildExplorationSnapshotInternal(), DuelLaunch: launch2v2);
				}
				case 103: // 邀请同行 / 暂别同行
				{
					if (target is null)
					{
						const string noTgt = "当前房间没有可邀请同行的角色。";
						_lastStatusMessage = noTgt;
						return new ExplorationActionOutcome(false, noTgt, BuildExplorationSnapshotInternal());
					}
					return ToggleCompanionTyped(target.Id);
				}
				case 104: // 赠送卡包
				{
					if (_state.IsGroupInteractionMode)
						return WrapLegacyOutcome(ExecuteGroupGiftInternal(room));
					return WrapLegacyOutcome(ExecuteAction("gift", target?.Id));
				}
				case 105: // 咖啡闲聊 (+气力/+好感/+心情)
				{
					if (target is null)
						return FailCommand("当前房间没有可一起喝咖啡闲聊的对象。");
					AdvanceTimeInternal(18);
					_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 16);
					_state.Mood = Math.Min(100, _state.Mood + 8);
					target.Favorability += 14;
					target.Mood = MathF.Min(100f, target.Mood + 10f);
					AppendNarrationEntry($"你在【{room.Name}】点了两杯星辉手冲，与 {target.Name} 闲话近况，气氛格外轻松。", "☕ 轻松惬意的午后时光");
					AppendNpcSpeechEntry(target, $"谢谢你请客，{CurrentPlayerProfile.Name}！偶尔这样放下紧张的卡组构筑聊聊天，感觉整个人都神清气爽了。");
					return CommitCommand($"与「{target.Name}」喝茶闲聊，好感 +14、气力 +16！");
				}
				case 106: // 交换卡谱 (+好感/+口碑)
				{
					if (target is null)
						return FailCommand("当前房间没有可交换卡谱心得的对象。");
					if (_state.Stamina < 6)
						return FailCommand("体力不足，先休整片刻再钻研卡谱吧。");
					_state.Stamina -= 6;
					AdvanceTimeInternal(20);
					target.Favorability += 16;
					target.DuelDrive = MathF.Min(100f, target.DuelDrive + 14f);
					_cardShop.GrantStorytellerReward(0, 4, 0, CardShopRarity.R, "街区卡谱交流");
					AppendNarrationEntry($"你与 {target.Name} 并排翻阅彼此的备牌笔记，交换了多套展开链与手坑应对方案。", "📖 牌手间的深度共鸣");
					AppendNpcSpeechEntry(target, $"原来还能这样衔接额外卡组！{CurrentPlayerProfile.Name} 的构筑直觉果然厉害，我记下来了！");
					return CommitCommand($"与「{target.Name}」交换卡谱，好感 +16、口碑 +4！");
				}
				case 107: // 构筑探讨 (+心情/+好感/+气力)
				{
					if (target is null)
						return FailCommand("当前房间没有可探讨卡组的对象。");
					AdvanceTimeInternal(15);
					_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 10);
					_state.Mood = Math.Min(100, _state.Mood + 6);
					target.Favorability += 12;
					AppendNarrationEntry($"你和 {target.Name} 在【{room.Name}】摊开卡垫模拟了三套起手概率与解场顺序。", "✦ 战术思路愈发清晰");
					return CommitCommand($"与「{target.Name}」探讨构筑，好感 +12、气力 +10。");
				}
				case 108: // 赠送星辉礼盒 (180 DP, 大幅好感++)
				{
					if (target is null)
						return FailCommand("当前房间没有可赠送星辉礼盒的对象。");
					(int curDp, _, _) = _cardShop.GetEconomySummary();
					if (curDp < 180)
						return FailCommand($"DP 不足（需要 180 DP，当前 {curDp} DP）。");
					_cardShop.GrantStorytellerReward(-180, 6, 0, CardShopRarity.R, "星辉限定礼盒赠礼");
					AdvanceTimeInternal(10);
					target.Favorability += 42;
					target.Mood = MathF.Min(100f, target.Mood + 18f);
					AppendNarrationEntry($"你递出一份精致烫金的星辉限定收藏礼盒，{target.Name} 惊喜地接过礼盒，眼底漾起耀眼笑意。", "🎁 珍贵心意 · 好感大幅提升");
					AppendNpcSpeechEntry(target, $"这、这是限量款星辉闪卡套礼盒？！{CurrentPlayerProfile.Name}，你居然特意为我准备了这个……我会一直珍藏的！");
					return CommitCommand($"向「{target.Name}」赠送星辉礼盒（-180 DP），好感 +42、口碑 +6！");
				}
				case 109: // 切换同室目标服装差分
				{
					if (target is null)
						return FailCommand("当前房间没有可切换服装造型的角色。");
					_lastStatusMessage = $"正在为「{target.Name}」切换服装造型…";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "cycle_outfit");
				}
				case 110: // 设为主搭档
				{
					if (target is null)
						return FailCommand("当前房间没有可设为主搭档的角色。");
					if (!target.IsFollowingPlayer)
						ToggleCompanionTyped(target.Id);
					return SetLeadCompanionTyped(target.Id);
				}
				case 111: // 解散同行队伍
				{
					if (party.Count == 0)
						return FailCommand("当前没有正在同行的伙伴。");
					return WrapLegacyOutcome(DismissCompanion("all"));
				}
				case 112: // 全员互动开关
					return ToggleGroupInteractionMode();
				case 120: // 零风险切磋战 (直接带 friendly 赌约)
				case 121: // 筹码赌斗 (dp_double)
				case 122: // 卡牌赌约战 (card_ante)
				case 123: // 荣耀赌斗 (reputation_clash)
				{
					if (target is null)
						return FailCommand("当前房间暂无决斗对手，可先移动或召唤卡灵后再约战。");
					string wKey = commandCode switch
					{
						121 => "dp_double",
						122 => "card_ante",
						123 => "reputation_clash",
						_ => "friendly",
					};
					DuelWagerDefinition wDef = EraDuelBridgeService.GetWagerDefinition(wKey);
					var wLaunch = new PendingExplorationDuelLaunch(
						ModeKey: "single_1v1",
						OpponentName: target.Name,
						BotDeckId: target.PreferredDeckId,
						PartnerName: "",
						PartnerDeckId: "",
						Opp2DeckId: "",
						NpcId: target.Id,
						PartnerNpcId: "",
						IncidentId: "",
						ShopCustomerId: "",
						WagerKind: wKey);
					_lastStatusMessage = $"向「{target.Name}」发起【{wDef.Label}】！";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), DuelLaunch: wLaunch, OpenPanelKey: "direct_wager_duel");
				}
				case 124: // 牌技单人特训 (-14体力 / +口碑 / +气力 / +DP补贴)
				{
					if (_state.Stamina < 14)
						return FailCommand("体力不足（需要 14 体力），先休整调牌或就寝恢复吧。");
					_state.Stamina -= 14;
					_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 12);
					_state.Mood = Math.Min(100, _state.Mood + 5);
					AdvanceTimeInternal(30);
					_cardShop.GrantStorytellerReward(45, 5, 0, CardShopRarity.R, "街区特训演练");
					AppendNarrationEntry($"你在【{room.Name}】开启单人全息模拟终端，反复演练了 10 轮先手展开与反手突破。", "⚔ 基本功更加扎实");
					return CommitCommand("完成牌技特训（-14 体力）：口碑 +5、气力 +12、补贴 +45 DP！");
				}
				case 125: // 观摩街头牌局 (+气力 / +DP小费)
				{
					AdvanceTimeInternal(20);
					_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 18);
					_state.Mood = Math.Min(100, _state.Mood + 6);
					_cardShop.GrantStorytellerReward(30, 2, 0, CardShopRarity.R, "牌局复盘赏金");
					AppendNarrationEntry($"你在【{room.Name}】旁观了一场精彩纷呈的街区对局，并给双方提出了关键回合的连锁复盘建议。", "👁 洞察对手节奏");
					return CommitCommand("观摩牌局并复盘指导：气力 +18、口碑 +2、小费 +30 DP！");
				}
				case 126: // 整理卡盒调手感 (+气力/+心情)
				{
					AdvanceTimeInternal(12);
					_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 14);
					_state.Mood = Math.Min(100, _state.Mood + 10);
					AppendNarrationEntry($"你仔细擦拭卡套、按星级与费用重新梳理卡组顺序，手牌起手手感焕然一新。", "✨ 卡组顺畅度提升");
					return CommitCommand("整理卡盒与牌序：气力 +14、心情 +10。");
				}
				case 127: // 迎战最新决斗电报
				{
					var allIncs = BuildMappedIncidentsInternal(room.Id);
					ExplorationIncidentSnapshot? best = allIncs.FirstOrDefault(static i => i.IsInCurrentRoom && i.RequiresDuel)
						?? allIncs.FirstOrDefault(static i => i.RequiresDuel)
						?? allIncs.FirstOrDefault();
					if (best is null)
						return FailCommand("当前暂无活跃星辉电报，可在「卡店与卡灵」标签点击接收新电报。");
					if (!best.IsInCurrentRoom)
					{
						MoveToRoom(best.RoomId);
					}
					if (best.RequiresDuel)
					{
						var incLaunch = new PendingExplorationDuelLaunch(
							ModeKey: "single_1v1",
							OpponentName: string.IsNullOrWhiteSpace(best.OpponentName) ? best.Title : best.OpponentName,
							BotDeckId: best.BotDeckId,
							PartnerName: "",
							PartnerDeckId: "",
							Opp2DeckId: "",
							NpcId: "",
							PartnerNpcId: "",
							IncidentId: best.IncidentId,
							ShopCustomerId: "");
						_lastStatusMessage = $"直奔【{best.RoomName}】迎战电报「{best.Title}」！";
						_snapshotRevision++;
						return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), DuelLaunch: incLaunch, OpenPanelKey: "direct_wager_duel");
					}
					_storyteller.ResolveIncident(best.IncidentId, true);
					return CommitCommand($"已抵达【{best.RoomName}】并处理星辉电报「{best.Title}」！");
				}
				case 200: // 开放世界节点大地图区域移动
				{
					_lastStatusMessage = "已展开开放世界节点大地图，点击任意城市或片区节点即刻前往。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "transit_map");
				}
				case 201: // 探索搜寻
					return WrapLegacyOutcome(ExecuteAction("explore"));
				case 202: // 休整调牌
					return WrapLegacyOutcome(ExecuteAction("rest"));
				case 203: // 经营卡店
				{
					_lastStatusMessage = "打开玩家旗舰卡店柜台。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "card_shop");
				}
				case 204: // 就寝至次日
					return WrapLegacyOutcome(ExecuteAction("sleep"));
				case 210: return TravelToDistrictTyped("dist_starlight_city");
				case 211: return TravelToDistrictTyped("dist_home_shop");
				case 212: return TravelToDistrictTyped("dist_academy");
				case 213: return TravelToDistrictTyped("dist_commercial");
				case 214: return TravelToDistrictTyped("dist_waterfront");
				case 215: return TravelToDistrictTyped("dist_amphitheater");
				case 216: // 搜寻隐藏卡包 (-16体, 稳定收获 DP 与口碑)
				{
					if (_state.Stamina < 16)
						return FailCommand("体力不足（需要 16 体力），先休整恢复后再搜寻隐藏补给吧。");
					_state.Stamina -= 16;
					AdvanceTimeInternal(25);
					int bonusDp = 85 + _rng.Next(65);
					_cardShop.GrantStorytellerReward(bonusDp, 3, 0, CardShopRarity.SR, "街区隐藏卡包寻宝");
					AppendNarrationEntry($"你在【{room.Name}】角落发现了星轨空投遗留的加密卡盒，成功回收了 +{bonusDp} DP 等值单卡与收藏点！", $"🎁 发现隐藏补给 +{bonusDp} DP");
					return CommitCommand($"搜寻隐藏卡包成功（-16 体力）：获得 +{bonusDp} DP、口碑 +3！");
				}
				case 217: // 街头打听情报 (揭露全区 NPC 动向 + 推进电报)
				{
					AdvanceTimeInternal(15);
					var distRooms = _dynamicRooms.Where(r => r.DistrictId == room.DistrictId).ToList();
					foreach (var dr in distRooms)
						MarkRoomVisitedInternal(dr.Id);
					var distNpcs = _state.Npcs.Where(n => n.IsUnlocked && _roomsById.TryGetValue(n.CurrentRoomId, out var nr) && nr.DistrictId == room.DistrictId).ToList();
					string npcSummary = distNpcs.Count > 0
						? string.Join("、", distNpcs.Select(n => $"{n.Name.Split('·')[^1].Trim()}({_roomsById[n.CurrentRoomId].Name})"))
						: "本片区目前较安静，可打开节点大地图前往其它街区或城市看看";
					AppendNarrationEntry($"你在【{room.Name}】向路过的牌手打听了本区动向，已完整绘制本区 3×3 地图！当前在区牌手：{npcSummary}。", "🗺 本区全图情报已探明");
					return CommitCommand($"打听情报完成：已探明本区全部地点（{npcSummary}）。");
				}
				case 300: // 卡组构筑
				{
					SaveStateSafe();
					_lastStatusMessage = "正在前往卡组构筑工坊…";
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "deck_editor");
				}
				case 400: // 角色情报
				{
					_lastStatusMessage = "已展开同室与同行队伍角色档案。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "character_info");
				}
				case 450: // 卡灵召唤室（灵感源自 eraOCG2 COMF450）
				{
					_lastStatusMessage = "已开启卡灵召唤与星辉店员调度台。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "spirit_chamber");
				}
				case 451: // 一键召唤收藏卡灵
					return BatchSummonFavoritesTyped();
				case 452: // 派驻/撤回当前目标为卡店店员
				{
					if (target is null)
						return FailCommand("当前房间没有可派驻/撤回的伙伴或卡灵。");
					return ToggleShopStaffTyped(target.Id);
				}
				case 453: // 收回同室所有卡灵回卡中
				{
					var roomSpirits = _state.Npcs.Where(n => n.IsCardSpirit && string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal)).ToList();
					if (roomSpirits.Count == 0)
						return FailCommand("当前房间暂无已具现的卡灵。");
					foreach (var sp in roomSpirits)
					{
						sp.CurrentRoomId = "";
						sp.IsFollowingPlayer = false;
						sp.CompanionOrder = 0;
						sp.ThoughtTag = "静候于卡组之中";
					}
					EnsureValidTargetInCurrentRoom();
					AppendSystemEntry($"已将同室 {roomSpirits.Count} 位卡灵安然收回卡片。");
					return CommitCommand($"已将同室 {roomSpirits.Count} 位卡灵收回卡片。");
				}
				case 454: // 店铺货架巡检 (+口碑/+店铺收入)
				{
					AdvanceTimeInternal(18);
					int rev = 55 + _cardShop.AssignedStaffCount * 35;
					_cardShop.GrantStorytellerReward(rev, 4, 0, CardShopRarity.R, "卡店巡检与调价");
					AppendNarrationEntry($"你远程核对了旗舰卡店的热销单卡标价与库存曲线，今日预计额外创收 +{rev} DP。", $"🏪 卡店巡检 +{rev} DP");
					return CommitCommand($"店铺货架巡检完成：收入 +{rev} DP、口碑 +4！");
				}
				case 455: // 街头宣传卡店 (-12体 / +口碑 / +客流)
				{
					if (_state.Stamina < 12)
						return FailCommand("体力不足（需要 12 体力），先休息一下再发传单吧。");
					_state.Stamina -= 12;
					AdvanceTimeInternal(22);
					_cardShop.GrantStorytellerReward(40, 9, 0, CardShopRarity.R, "街区卡店宣传");
					AppendNarrationEntry($"你在【{room.Name}】派发了旗舰卡店的新弹试玩券，引来不少收藏家驻足询问！", "📣 卡店口碑显著上升");
					return CommitCommand("街头宣传卡店成功（-12 体力）：口碑 +9、预购定金 +40 DP！");
				}
				case 456: // 珍稀闪卡布展 (+口碑/+DP)
				{
					AdvanceTimeInternal(15);
					_cardShop.GrantStorytellerReward(60, 6, 0, CardShopRarity.R, "珍稀闪卡巡回展示");
					AppendNarrationEntry($"你亮出精心装裱的星辉珍稀原画闪卡进行小型鉴赏会，引得周围牌手赞叹连连。", "✨ 闪卡鉴赏好评如潮");
					return CommitCommand("珍稀闪卡布展成功：口碑 +6、鉴赏收益 +60 DP！");
				}
				case 457: // 切换叙事司书（动态遍历 EraScript data/storytellers/*.erc 注册的全部司书！）
				{
					IReadOnlyList<EgoStorytellerProfile> allProfiles = _storyteller.Profiles;
					int curIdx = -1;
					for (int i = 0; i < allProfiles.Count; i++)
					{
						if (allProfiles[i].Id.Equals(_storyteller.ActiveStorytellerId, StringComparison.OrdinalIgnoreCase))
						{ curIdx = i; break; }
					}
					string nextSt = allProfiles.Count > 0
						? allProfiles[(curIdx + 1 + allProfiles.Count) % allProfiles.Count].Id
						: "order_cass";
					_storyteller.SetStoryteller(nextSt);
					var snapSt = _storyteller.GetSnapshot();
					string stLabel = snapSt.TryGetValue("storyteller_name", out var nm) ? nm?.ToString() ?? nextSt : nextSt;
					return CommitCommand($"叙事司书已切换为：{stLabel}。");
				}
				case 458: // 立即接收新街区电报
				{
					_storyteller.TriggerNow(room.DistrictId, null);
					return CommitCommand("已接收一条新的星辉城市通告电报！");
				}
				case 459: // 打开世界多槽位存档窗
				{
					_lastStatusMessage = "已打开世界多槽位存读档管理面板。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "save_load_modal");
				}
				case 460: // 切换立绘舞台 / 纯文模式
				{
					_lastStatusMessage = "正在切换展示模式…";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "toggle_presentation");
				}
				case 500: // 星轨分支迷宫塔
				{
					_lastStatusMessage = "已接入星轨分支迷宫塔终端。";
					_snapshotRevision++;
					return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal(), OpenPanelKey: "dungeon_tower");
				}
				default:
					if (TryPrepareEraScriptCommandLocked(commandCode, out EraCommandDef? eraCmd, out string eraRoomId, out string eraTargetId) && eraCmd is not null)
					{
						// Break out of lock to invoke EraScript command hook safely!
						pendingEraCmd = (eraCmd, eraRoomId, eraTargetId);
						break;
					}
					return new ExplorationActionOutcome(false, $"未知指令编号：[{commandCode}]", BuildExplorationSnapshotInternal());
			}
		}

		if (pendingEraCmd is { } exec)
			return ExecutePreparedEraScriptCommand(exec.Cmd, exec.RoomId, exec.TargetId);
		return new ExplorationActionOutcome(false, $"未知指令编号：[{commandCode}]", GetExplorationSnapshot());
	}

	private ExplorationActionOutcome FailCommand(string message)
	{
		_lastStatusMessage = message;
		return new ExplorationActionOutcome(false, message, BuildExplorationSnapshotInternal());
	}

	private ExplorationActionOutcome CommitCommand(string message)
	{
		_lastStatusMessage = message;
		_snapshotRevision++;
		SaveStateSafe();
		return new ExplorationActionOutcome(true, message, BuildExplorationSnapshotInternal());
	}

	/// <summary>Summons an unlocked Card Spirit directly into the player's current room.</summary>
	public ExplorationActionOutcome SummonSpiritToCurrentRoomTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? spirit = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsCardSpirit);
			if (spirit is null)
				return new ExplorationActionOutcome(false, "未找到该卡灵档案。", BuildExplorationSnapshotInternal());
			if (!spirit.IsUnlocked)
				return new ExplorationActionOutcome(false, $"「{spirit.Name}」尚未唤醒！可通过卡店拆包、卡灵共鸣赌约或迷宫塔精锐战唤醒。", BuildExplorationSnapshotInternal());

			RpgRoomDef room = GetCurrentRoomInternal();
			spirit.CurrentRoomId = room.Id;
			spirit.ThoughtTag = "卡灵具现中 · 响应主人的召唤";
			spirit.Mood = MathF.Min(100f, spirit.Mood + 8f);
			_state.SelectedTargetNpcId = spirit.Id;
			_state.IsGroupInteractionMode = false;

			AppendNarrationEntry(
				$"你举起蕴含星辉共鸣的实体卡牌。一道流光在【{room.Name}】中绽开，{spirit.Name} 的身影轻盈具现在你的面前。",
				$"✦ 卡灵召唤 · {spirit.Name}");
			AppendNpcSpeechEntry(spirit, $"呼唤我了吗，{CurrentPlayerProfile.Name}？无论是一起切磋牌局、漫步街区还是帮忙看店，我都随时听候差遣！");

			_lastStatusMessage = $"✦ 已将卡灵「{spirit.Name}」召唤至【{room.Name}】！";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Returns a summoned Card Spirit back into card form (removes from room &amp; party cleanly).</summary>
	public ExplorationActionOutcome DismissSpiritToCardTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? spirit = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsCardSpirit);
			if (spirit is null)
				return new ExplorationActionOutcome(false, "未找到该卡灵。", BuildExplorationSnapshotInternal());

			spirit.CurrentRoomId = "";
			spirit.IsFollowingPlayer = false;
			spirit.CompanionOrder = 0;
			spirit.ThoughtTag = "静候于卡组之中";
			EnsureValidTargetInCurrentRoom();

			AppendSystemEntry($"卡灵「{spirit.Name}」化作星辉流光，安然回归卡片之中。");
			_lastStatusMessage = $"已将「{spirit.Name}」收回卡片。";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>Batch-summons all favorited unlocked Card Spirits (or all unlocked Card Spirits if none favorited) into the current room.</summary>
	public ExplorationActionOutcome BatchSummonFavoritesTyped()
	{
		lock (_sync)
		{
			RpgRoomDef room = GetCurrentRoomInternal();
			var targets = _state.Npcs.Where(static n => n.IsCardSpirit && n.IsUnlocked && n.IsFavorite).ToList();
			if (targets.Count == 0)
				targets = _state.Npcs.Where(static n => n.IsCardSpirit && n.IsUnlocked).ToList();

			if (targets.Count == 0)
				return new ExplorationActionOutcome(false, "目前还没有已唤醒的卡灵可供召唤。", BuildExplorationSnapshotInternal());

			foreach (RpgNpcState s in targets)
			{
				s.CurrentRoomId = room.Id;
				s.ThoughtTag = "卡灵具现中 · 全员集结";
				s.Mood = MathF.Min(100f, s.Mood + 6f);
			}
			_state.SelectedTargetNpcId = targets[0].Id;
			string names = string.Join("、", targets.Select(static s => s.Name.Split('·')[^1].Trim()));
			AppendNarrationEntry($"你展开卡灵共鸣阵，{names} 同时自卡牌光幕中现身于【{room.Name}】！", $"一键召唤 {targets.Count} 位卡灵");
			_lastStatusMessage = $"✦ 已召唤 {targets.Count} 位卡灵至【{room.Name}】：{names}！";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome ToggleFavoriteNpcTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			npc.IsFavorite = !npc.IsFavorite;
			if (!npc.IsFavorite)
				npc.FavoriteSlot = 0;
			else if (npc.FavoriteSlot <= 0)
				npc.FavoriteSlot = FindFirstFreeFavoriteSlotLocked();
			_lastStatusMessage = npc.IsFavorite
				? $"★ 已将「{npc.Name}」加入星辉收藏（喜爱{(npc.FavoriteSlot > 0 ? $"{npc.FavoriteSlot}号" : "名单")} · 支持一键召唤）。"
				: $"已取消收藏「{npc.Name}」。";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	private int FindFirstFreeFavoriteSlotLocked()
	{
		for (int slot = 1; slot <= 5; slot++)
		{
			if (!_state.Npcs.Any(n => n.FavoriteSlot == slot))
				return slot;
		}
		return 0;
	}

	public ExplorationActionOutcome SetNpcFavoriteSlotTyped(string npcId, int slot)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			int clamped = Math.Clamp(slot, 0, 5);
			if (clamped == 0 || npc.FavoriteSlot == clamped)
			{
				npc.FavoriteSlot = 0;
				npc.IsFavorite = false;
				_lastStatusMessage = $"已取消「{npc.Name}」的喜爱槽位标记。";
			}
			else
			{
				foreach (RpgNpcState other in _state.Npcs)
				{
					if (!ReferenceEquals(other, npc) && other.FavoriteSlot == clamped)
						other.FavoriteSlot = 0;
				}
				npc.FavoriteSlot = clamped;
				npc.IsFavorite = true;
				_lastStatusMessage = $"★ 已将「{npc.Name}」设为喜爱 {clamped} 号！";
			}
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SetNpcSpeechProfileTyped(string npcId, string speechStyleKey, string customColorHex)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			npc.SpeechStyleKey = (speechStyleKey ?? "").Trim();
			string cleanHex = (customColorHex ?? "").Trim();
			if (!string.IsNullOrEmpty(cleanHex) && !cleanHex.StartsWith('#'))
				cleanHex = "#" + cleanHex;
			npc.CustomDialogColorHex = cleanHex.Length is 7 or 9 ? cleanHex : "";
			if (!string.IsNullOrEmpty(npc.CustomDialogColorHex))
				npc.AccentHex = npc.CustomDialogColorHex;

			string styleLabel = string.IsNullOrEmpty(npc.SpeechStyleKey) ? "默认口上" : npc.SpeechStyleKey;
			_lastStatusMessage = $"✦ 已更新「{npc.Name}」的通用台词与配色：[{styleLabel}]";
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, _lastStatusMessage, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome ToggleShopStaffTyped(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());
			if (!npc.IsUnlocked)
				return new ExplorationActionOutcome(false, "尚未唤醒该卡灵，无法派遣驻店。", BuildExplorationSnapshotInternal());

			(bool assigned, string msg) = _cardShop.ToggleShopStaff(npc.Id, npc.Name, npc.AccentHex, npc.Favorability);
			npc.AssignedToShop = assigned;
			if (assigned && !npc.IsFollowingPlayer)
			{
				npc.CurrentRoomId = "home_shop_floor";
				npc.ThoughtTag = "驻守星辉卡店 · 招呼来客";
			}
			else if (!assigned)
			{
				npc.ThoughtTag = npc.IsCardSpirit ? "卡灵待命中" : "自由活动";
			}
			AppendSystemEntry(msg);
			_lastStatusMessage = msg;
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, msg, BuildExplorationSnapshotInternal());
		}
	}

	public ExplorationActionOutcome SetNpcOutfitTagTyped(string npcId, string outfitTag)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal));
			if (npc is null)
				return new ExplorationActionOutcome(false, "未找到该角色。", BuildExplorationSnapshotInternal());

			npc.OutfitTag = string.IsNullOrWhiteSpace(outfitTag) ? "BODY" : outfitTag.Trim().ToUpperInvariant();
			_snapshotRevision++;
			SaveStateSafe();
			return new ExplorationActionOutcome(true, $"已保存「{npc.Name}」的服装设定。", BuildExplorationSnapshotInternal());
		}
	}

	/// <summary>
	/// Attempts to awaken a locked Card Spirit matching a pulled card code (or next locked spirit on SR/UR/SER resonance).
	/// Returns the awakened spirit's display name if newly unlocked, else null.
	/// </summary>
	public string? HandleCardPulledResonance(int cardCode, CardShopRarity rarity)
	{
		lock (_sync)
		{
			// 1. Direct linked card code match always awakens that Card Spirit!
			RpgNpcState? direct = _state.Npcs.FirstOrDefault(n =>
				n.IsCardSpirit && !n.IsUnlocked && n.LinkedCardCode == cardCode);
			if (direct is not null)
				return UnlockSpiritInternal(direct, "从卡包抽出的对应实体卡片中感受到了强烈的灵魂共鸣");

			// 2. High-rarity pulls (UR/SER, or 35% on SR) awaken the next locked Card Spirit!
			bool rollResonance = rarity >= CardShopRarity.UR || (rarity == CardShopRarity.SR && _rng.Next(100) < 35);
			if (!rollResonance)
				return null;

			RpgNpcState? nextLocked = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (nextLocked is null)
				return null;

			return UnlockSpiritInternal(nextLocked, $"从 [{rarity}] 罕贵闪卡中感受到了跨越次元的灵魂共鸣");
		}
	}

	/// <summary>Awakens the next locked Card Spirit from a major milestone (Dungeon Elite/Boss or Spirit Resonance Wager).</summary>
	public string? UnlockNextSpiritForMilestone(string reason)
	{
		lock (_sync)
		{
			RpgNpcState? nextLocked = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (nextLocked is null)
				return null;
			return UnlockSpiritInternal(nextLocked, reason);
		}
	}

	private string UnlockSpiritInternal(RpgNpcState spirit, string reason)
	{
		spirit.IsUnlocked = true;
		spirit.ThoughtTag = "灵魂共鸣已唤醒 · 可在 [卡灵] 面板召唤";
		AppendIncidentEntry(
			$"✦ 卡灵唤醒 · {spirit.Name}",
			$"你{reason}——感受到了《{spirit.Name}》的灵魂共鸣！现在可在【卡灵召唤 [450]】面板随时将之具现至当前房间。",
			spirit.AccentHex);
		_snapshotRevision++;
		SaveStateSafe();
		return spirit.Name;
	}

	private ExplorationActionOutcome WrapLegacyOutcome(IReadOnlyDictionary<string, object?> res)
	{
		bool ok = res.TryGetValue("success", out var s) && s is bool b && b;
		string msg = res.TryGetValue("message", out var m) && m is string str ? str : "";
		_lastStatusMessage = msg;
		_snapshotRevision++;
		return new ExplorationActionOutcome(ok, msg, BuildExplorationSnapshotInternal());
	}

	/// <summary>Moves the player to another room inside the current district (+5 min) or across a connected district (+15 min).</summary>
	public IReadOnlyDictionary<string, object?> MoveToRoom(string targetRoomId)
	{
		lock (_sync)
		{
			if (!_roomsById.TryGetValue(targetRoomId ?? "", out RpgRoomDef? target))
				return BuildResult(false, $"未找到目标地点：{targetRoomId}");

			if (string.Equals(_state.CurrentRoomId, target.Id, StringComparison.Ordinal))
				return BuildResult(true, $"你已经在【{target.Name}】了。");

			RpgRoomDef current = GetCurrentRoomInternal();
			bool sameDistrict = string.Equals(current.DistrictId, target.DistrictId, StringComparison.Ordinal);

			// Move all accompanying party members synchronously with the player!
			var companions = _state.Npcs
				.Where(static n => n.IsFollowingPlayer)
				.OrderBy(static n => n.CompanionOrder)
				.ToList();
			foreach (RpgNpcState comp in companions)
				comp.CurrentRoomId = target.Id;

			string partySuffix = companions.Count > 0
				? $"（与 {string.Join("、", companions.Select(static c => c.Name.Split('·')[^1].Trim()))} 同行）"
				: "";

			if (sameDistrict)
			{
				int manhattan = Math.Abs(current.GridX - target.GridX) + Math.Abs(current.GridY - target.GridY);
				int mins = manhattan <= 1 ? 5 : 10;
				_state.CurrentRoomId = target.Id;
				MarkRoomVisitedInternal(target.Id);
				AppendDividerEntry($"{GetDistrictInternal(target.DistrictId).Name} · {target.Name}{partySuffix}  ·  +{mins}分");
				AppendNarrationEntry(target.Description);
				AdvanceTimeInternal(mins);
			}
			else
			{
				int mins = 15;
				_state.CurrentRoomId = target.Id;
				MarkRoomVisitedInternal(target.Id);
				RpgDistrictDef destDist = GetDistrictInternal(target.DistrictId);
				AppendDividerEntry($"磁浮抵达 · {destDist.Name} · {target.Name}{partySuffix}  ·  +{mins}分");
				AppendNarrationEntry(target.Description);
				if (companions.Count > 0)
				{
					AppendNpcSpeechEntry(companions[0], $"抵达{destDist.Name}了！{CurrentPlayerProfile.Name}，看看周围有哪些牌友或新鲜委托吧。");
				}
				AdvanceTimeInternal(mins);
			}

			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, $"已抵达【{target.Name}】{partySuffix}");
		}
	}

	/// <summary>Invites a character in the current room to join the player's traveling companion party (up to 3).</summary>
	public IReadOnlyDictionary<string, object?> InviteCompanion(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = ResolveTargetInternal(npcId);
			if (npc is null)
				return BuildResult(false, "当前地点没有可邀请同行的角色。");
			if (npc.IsFollowingPlayer)
				return BuildResult(true, $"「{npc.Name}」已经在你的同行队伍中了。");

			int curCount = _state.Npcs.Count(static n => n.IsFollowingPlayer);
			if (curCount >= MaxPartySize)
				return BuildResult(false, $"同行队伍已满（最多同时与 {MaxPartySize} 位角色同行），请先与一位队友暂别。");

			int nextOrder = _state.Npcs.Where(static n => n.IsFollowingPlayer).Select(static n => n.CompanionOrder).DefaultIfEmpty(0).Max() + 1;
			npc.IsFollowingPlayer = true;
			npc.CompanionOrder = nextOrder;
			npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
			npc.ThoughtTag = nextOrder == 1 ? "主搭档 · 随时可 2v2 联手" : "同行中 · 随你漫步星辉城";
			npc.Mood = MathF.Min(100f, npc.Mood + 10f);
			npc.Favorability = Math.Clamp(npc.Favorability + 8, 0, 999);
			_state.SelectedTargetNpcId = npc.Id;

			AppendNarrationEntry(
				$"你向 {npc.Name} 发出同行邀请。对方轻快地将卡组收进腰间卡盒，自然地迈步站到你的身侧。",
				"“一起去逛逛街区、顺便打双打吧”");
			AppendNpcSpeechEntry(npc,
				$"好呀，{CurrentPlayerProfile.Name}！跟你一起在星辉城里到处转转肯定比一个人有趣多了。要是遇到强敌或踢馆的，随时拉我一起打 2v2 搭档双打哦！");
			AppendThoughtEntry($"队伍里多了一位默契搭档（当前同行 {curCount + 1}/{MaxPartySize} 人），不管是切磋还是逛店都更热闹了。");

			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, $"「{npc.Name}」已加入同行队伍（{curCount + 1}/{MaxPartySize}）。");
		}
	}

	/// <summary>Politely parts ways with one traveling companion (or <c>"all"</c> to dissolve the entire party).</summary>
	public IReadOnlyDictionary<string, object?> DismissCompanion(string npcId)
	{
		lock (_sync)
		{
			if (string.Equals(npcId, "all", StringComparison.OrdinalIgnoreCase))
			{
				var allComps = _state.Npcs.Where(static n => n.IsFollowingPlayer).ToList();
				if (allComps.Count == 0)
					return BuildResult(false, "当前没有正在同行的角色。");
				foreach (var c in allComps)
				{
					c.IsFollowingPlayer = false;
					c.CompanionOrder = 0;
					c.CurrentJob = RpgNpcJobKind.WanderSocialize;
					c.ThoughtTag = "自由活动 · 漫步街区";
				}
				AppendDividerEntry($"已解散同行队伍（{allComps.Count} 位伙伴各自自由活动）");
				_snapshotRevision++;
				SaveStateSafe();
				return BuildResult(true, "已与所有同行伙伴暂别。");
			}

			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal) && n.IsFollowingPlayer);
			if (npc is null)
				return BuildResult(false, "该角色目前不在同行队伍中。");

			npc.IsFollowingPlayer = false;
			npc.CompanionOrder = 0;
			npc.CurrentJob = RpgNpcJobKind.WanderSocialize;
			npc.ThoughtTag = "自由活动 · 整理卡组";

			// Re-compact CompanionOrder so slot #1 stays valid lead partner
			int ord = 1;
			foreach (RpgNpcState rem in _state.Npcs.Where(static n => n.IsFollowingPlayer).OrderBy(static n => n.CompanionOrder))
			{
				rem.CompanionOrder = ord++;
				if (rem.CompanionOrder == 1)
					rem.ThoughtTag = "主搭档 · 随时可 2v2 联手";
			}

			AppendNpcSpeechEntry(npc, $"今天一路同行很开心，{CurrentPlayerProfile.Name}！我先在这附近逛逛，想找我打牌随时再叫我。");
			_snapshotRevision++;
			SaveStateSafe();
			return BuildResult(true, $"已与「{npc.Name}」暂别同行。");
		}
	}

	/// <summary>Transits to another District on the Cross-District Orbital Transit map (lands at its entry room, +15 min).</summary>
	public IReadOnlyDictionary<string, object?> TravelToDistrict(string districtId)
	{
		if (!_districtsById.TryGetValue(districtId ?? "", out RpgDistrictDef? dist))
		{
			lock (_sync)
				return BuildResult(false, $"未知城区：{districtId}");
		}
		return MoveToRoom(dist.EntryRoomId);
	}

	/// <summary>Selects a present NPC in the current room as the active <c>TARGET</c>.</summary>
	public IReadOnlyDictionary<string, object?> SelectTargetNpc(string npcId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n =>
				string.Equals(n.Id, npcId, StringComparison.Ordinal) &&
				string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
			if (npc is null)
				return BuildResult(false, "该角色当前不在同一地点。");

			_state.SelectedTargetNpcId = npc.Id;
			_state.IsGroupInteractionMode = false;
			_snapshotRevision++;
			return BuildResult(true, $"已将对话与互动对象切换为「{npc.Name}」。");
		}
	}

	/// <summary>Executes an exploration action command and appends structured narrative entries.</summary>
	public IReadOnlyDictionary<string, object?> ExecuteAction(string actionId, string? targetNpcId = null)
	{
		lock (_sync)
		{
			string act = (actionId ?? "").Trim().ToLowerInvariant();
			RpgRoomDef room = GetCurrentRoomInternal();
			RpgNpcState? target = ResolveTargetInternal(targetNpcId);

			switch (act)
			{
				case "talk":
					return ExecuteTalkInternal(room, target);

				case "group_chat":
					return ExecuteGroupChatInternal(room);

				case "gift":
					return ExecuteGiftInternal(room, target);

				case "explore":
					return ExecuteExploreInternal(room);

				case "rest":
					return ExecuteRestInternal(room);

				case "sleep":
					return ExecuteSleepInternal(room);

				case "train_deck":
					return ExecuteTrainDeckInternal(room);

				case "wait":
					AppendSystemEntry($"你在【{room.Name}】稍作停留，静观往来牌手（+20 分钟）。");
					AdvanceTimeInternal(20);
					EnsureValidTargetInCurrentRoom();
					_snapshotRevision++;
					SaveStateSafe();
					return BuildResult(true, "时间推进了 20 分钟。");

				default:
					return BuildResult(false, $"未知指令：{actionId}");
			}
		}
	}

	public ExplorationActionOutcome RecordDuelOutcomeTyped(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId = null,
		string? partnerNpcId = null,
		bool isTagDuel = false,
		string? incidentId = null,
		string? shopCustomerId = null,
		string wagerKind = "friendly")
	{
		var res = RecordDuelOutcomeInternal(playerWon, isDraw, turns, npcId, partnerNpcId, isTagDuel, incidentId, shopCustomerId, wagerKind);
		return WrapLegacyOutcome(res);
	}

	/// <summary>
	/// Records the true outcome of a 1v1 or 2v2 duel launched from the exploration world, updates stats/favorability/storyteller,
	/// and appends a rich post-duel narrative scene into the feed.
	/// </summary>
	public IReadOnlyDictionary<string, object?> RecordDuelOutcome(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId = null,
		string? incidentId = null,
		string? shopCustomerId = null,
		string wagerKind = "friendly") =>
		RecordDuelOutcomeInternal(playerWon, isDraw, turns, npcId, partnerNpcId: null, isTagDuel: false, incidentId, shopCustomerId, wagerKind);

	private Dictionary<string, object?> RecordDuelOutcomeInternal(
		bool playerWon,
		bool isDraw,
		int turns,
		string? npcId,
		string? partnerNpcId,
		bool isTagDuel,
		string? incidentId,
		string? shopCustomerId,
		string wagerKind = "friendly")
	{
		lock (_sync)
		{
			_state.TotalDuelsPlayed++;
			if (playerWon) _state.TotalDuelsWon++;
			_state.Stamina = Math.Max(0, _state.Stamina - 14);
			_state.Spirit = Math.Max(0, _state.Spirit - 10);
			_state.Mood = Math.Clamp(_state.Mood + (playerWon ? 10 : -4), 0, 100);

			IReadOnlyDictionary<string, object?>? shopSnap = null;
			IReadOnlyDictionary<string, object?>? stSnap = null;
			string headline;
			string modeTag = isTagDuel ? "2v2 双打" : "1v1 决斗";
			DuelWagerDefinition wager = EraDuelBridgeService.GetWagerDefinition(wagerKind);

			if (!string.IsNullOrWhiteSpace(incidentId))
			{
				var res = _storyteller.ResolveIncident(incidentId, playerWon || isDraw);
				headline = res.TryGetValue("message", out var m) && m is string s ? s : (playerWon ? "事件决斗胜利！" : "事件决斗惜败。");
				if (res.TryGetValue("card_shop_snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
					shopSnap = sdict;
				if (res.TryGetValue("snapshot", out var sts) && sts is IReadOnlyDictionary<string, object?> stdict)
					stSnap = stdict;

				AppendIncidentEntry(
					playerWon ? $"事件{modeTag}凯旋" : $"事件{modeTag}惜败",
					$"经过 {Math.Max(1, turns)} 回合的激战——{headline}",
					playerWon ? "#4ADEB8" : "#F26D7D");
				AppendThoughtEntry(playerWon
					? "果然在星辉城里，没有什么麻烦是一副顺手的「Ego」卡组解决不了的……今天又进账不少。"
					: "刚才的展开差了一点点节奏……回去在卡组构筑里微调几张 Ego 魔陷，下次一定赢回来。");
			}
			else if (!string.IsNullOrWhiteSpace(shopCustomerId))
			{
				if (playerWon)
				{
					var res = _cardShop.ClaimDuelReward(shopCustomerId);
					headline = res.TryGetValue("message", out var m) && m is string s ? s : "以牌促单成功！";
					if (res.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
						shopSnap = sdict;
					AppendIncidentEntry("以牌促单大成功", headline, "#E6C682");
				}
				else
				{
					headline = "以牌促单惜败，顾客笑着收起卡组离开了柜台。";
					AppendSystemEntry(headline);
				}
			}
			else
			{
				RpgNpcState? npc = !string.IsNullOrWhiteSpace(npcId)
					? _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, npcId, StringComparison.Ordinal))
					: ResolveTargetInternal(null);

				int baseCoins = playerWon ? (isTagDuel ? 160 : 120) : 45;
				int baseRep = playerWon ? (isTagDuel ? 12 : 8) : 2;
				int bonusCoins = playerWon ? wager.WinDpBonus : 0;
				int bonusRep = playerWon ? wager.WinRepBonus : 0;
				int bonusCard = (playerWon && wager.GrantsBonusCardOnWin) ? OriginalEgoArchetypePack.EgoAceDragonCode : 0;
				int totalCoins = baseCoins + bonusCoins;
				int totalRep = baseRep + bonusRep;

				string wagerNote = "";
				if (!playerWon && !isDraw && wager.Kind != DuelWagerKind.Friendly)
				{
					if (wager.LoseDpPenalty > 0)
					{
						(int curCoins, _, _) = _cardShop.GetEconomySummary();
						int deduct = Math.Min(curCoins, wager.LoseDpPenalty);
						if (deduct > 0)
							_cardShop.TrySpendCoins(deduct, $"【{wager.Label}】赌约履约结算");
					}
					if (wager.LoseStaminaPenalty > 0)
						_state.Stamina = Math.Max(0, _state.Stamina - wager.LoseStaminaPenalty);
					if (wager.LoseSpiritPenalty > 0)
						_state.Spirit = Math.Max(0, _state.Spirit - wager.LoseSpiritPenalty);
					wagerNote = $" · 赌约履约（{wager.RiskSummary}）";
				}
				else if (playerWon && wager.Kind != DuelWagerKind.Friendly)
				{
					wagerNote = $" · 【{wager.Label}】大胜（{wager.RewardSummary}）";
				}

				var reward = _cardShop.GrantStorytellerReward(totalCoins, totalRep, bonusCard, wager.WinCardRarity,
					playerWon ? $"街区{modeTag}·{wager.Label}" : "切磋参与奖");
				if (reward.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sdict)
					shopSnap = sdict;

				headline = playerWon
					? $"{modeTag}胜利（{Math.Max(1, turns)} 回合）！获得 +{totalCoins} DP、口碑 +{totalRep}{wagerNote}。"
					: $"{modeTag}落幕（{Math.Max(1, turns)} 回合），获得切磋经验{wagerNote}。";

				AppendIncidentEntry(
					playerWon ? $"{modeTag}凯旋 · {wager.ShortBadge}" : $"{modeTag}复盘 · {wager.ShortBadge}",
					headline,
					playerWon ? wager.AccentHex : "#8497B8");
				if (npc is not null)
				{
					npc.DuelsFought++;
					int favDelta = (playerWon ? 24 + wager.WinFavorBonus : 14);
					npc.Favorability = Math.Clamp(npc.Favorability + favDelta, 0, 999);
					npc.DuelDrive = MathF.Max(12f, npc.DuelDrive - 35f);
					npc.Mood = MathF.Min(100f, npc.Mood + 12f);

					AppendNpcSpeechEntry(npc, playerWon
						? $"呼……精彩的 {Math.Max(1, turns)} 回合！你手里的「Ego」共鸣节奏完全打乱了我的防线，这份赌约我输得心服口服！"
						: $"哈哈，这局承让了！你的直觉很敏锐，再补强几张手坑或 Ego 陷阱，我们很快就能再来一场势均力敌的对决！");
					AppendPlayerSpeechEntry(playerWon
						? "多谢指教，这场决斗的手感非常痛快。下次随时再约。"
						: "打得真漂亮，刚才那一手展开让我学到了不少。");
				}

				// Spirit Resonance Wager / Shadow Trial win awakens a locked Card Spirit!
				if (playerWon && wager.BoostsSpiritUnlock)
				{
					RpgNpcState? lockedSpirit = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
					if (lockedSpirit is not null)
						UnlockSpiritInternal(lockedSpirit, $"在【{wager.Label}】的激烈决斗胜利后与卡片产生了深层共鸣");
				}
			}

			// Award 2v2 Tag Duel bond bonus & celebratory dialogue to participating companion!
			if (isTagDuel && !string.IsNullOrWhiteSpace(partnerNpcId))
			{
				RpgNpcState? partner = _state.Npcs.FirstOrDefault(n => string.Equals(n.Id, partnerNpcId, StringComparison.Ordinal));
				if (partner is not null)
				{
					int bondGain = playerWon ? 32 : 18;
					partner.DuelsFought++;
					partner.Favorability = Math.Clamp(partner.Favorability + bondGain, 0, 999);
					partner.Mood = MathF.Min(100f, partner.Mood + 15f);
					AppendNpcSpeechEntry(partner, playerWon
						? $"击掌！{CurrentPlayerProfile.Name}，刚才我们俩的连锁衔接简直天衣无缝——这就是星辉城最强双打拍档的默契吧！（羁绊好感 +{bondGain}）"
						: $"虽然惜败了一步，但和你并肩打 2v2 特别过瘾！回头我们再磨合一下魔陷配合，下回一定赢回来！（羁绊好感 +{bondGain}）");
				}
			}

			AdvanceTimeInternal(25);
			EnsureValidTargetInCurrentRoom();
			_snapshotRevision++;
			SaveStateSafe();

			var outRes = BuildResult(true, headline);
			if (shopSnap is not null) outRes["card_shop_snapshot"] = shopSnap;
			if (stSnap is not null) outRes["storyteller_snapshot"] = stSnap;
			return outRes;
		}
	}

	/// <summary>Finds which 2D room a Storyteller incident occupies right now (used for glowing cell markers &amp; quick travel).</summary>
	public string ResolveRoomForIncident(IReadOnlyDictionary<string, object?> incident)
	{
		string zoneId = incident.TryGetValue("zone_id", out var z) ? z?.ToString() ?? "" : "";
		string poiKind = incident.TryGetValue("poi_kind", out var p) ? p?.ToString() ?? "" : "";

		string distId = zoneId switch
		{
			"zone_home_shop" or "dist_home_shop" => "dist_home_shop",
			"zone_duel_academy" or "dist_academy" => "dist_academy",
			"zone_commercial_plaza" or "dist_commercial" => "dist_commercial",
			"zone_east_waterfront" or "dist_waterfront" => "dist_waterfront",
			"zone_south_amphitheater" or "dist_amphitheater" => "dist_amphitheater",
			_ => "dist_starlight_city",
		};

		RpgRoomPoiKind desired = poiKind switch
		{
			"RaidEntry" => RpgRoomPoiKind.RaidEntry,
			"DropPodSpot" => RpgRoomPoiKind.DropPodSpot,
			"CaravanPlaza" => RpgRoomPoiKind.CaravanPlaza,
			"ArenaCourt" => RpgRoomPoiKind.ArenaCourt,
			"ShopCounter" => RpgRoomPoiKind.ShopCounter,
			_ => RpgRoomPoiKind.CaravanPlaza,
		};

		RpgRoomDef? match = _dynamicRooms.FirstOrDefault(r => r.DistrictId == distId && r.PoiKind == desired)
			?? _dynamicRooms.FirstOrDefault(r => r.DistrictId == distId);
		return match?.Id ?? "city_hall";
	}

	public void SaveNow()
	{
		lock (_sync)
			SaveStateSafe();
	}

	// -------------------------------------------------------------------------
	// Action Implementations (Stationery Dialogue Beats!)
	// -------------------------------------------------------------------------

	private Dictionary<string, object?> ExecuteTalkInternal(RpgRoomDef room, RpgNpcState? target)
	{
		if (target is null)
			return BuildResult(false, $"【{room.Name}】目前没有可以交谈的角色。试试移动去其他房间吧！");

		if (_state.Spirit < 5)
			return BuildResult(false, "精气不足，先休息片刻或回据点睡一觉再聊天吧！");

		_state.Spirit = Math.Max(0, _state.Spirit - 5);
		_state.Mood = Math.Min(100, _state.Mood + 5);
		int favGain = 14 + (target.Mood >= 75f ? 6 : 0);
		target.Favorability = Math.Clamp(target.Favorability + favGain, 0, 999);
		target.Mood = MathF.Min(100f, target.Mood + 8f);
		target.TalkStage++;

		(string narration, string highlight, string npcLine, string thought, string playerReply) = BuildRichDialogueBeat(target, room);

		AppendNarrationEntry(narration, highlight);
		AppendNpcSpeechEntry(target, npcLine);

		// Multi-character companion interjection when a traveling companion stands alongside the player!
		RpgNpcState? companionWitness = _state.Npcs.FirstOrDefault(n =>
			n.IsFollowingPlayer &&
			n.Id != target.Id &&
			string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal));
		if (companionWitness is not null)
		{
			companionWitness.Favorability = Math.Clamp(companionWitness.Favorability + 5, 0, 999);
			string targetShort = target.Name.Split('·')[^1].Trim();
			AppendNpcSpeechEntry(companionWitness,
				$"我在旁边听着都手痒了，{targetShort}！等会儿不如直接和 {CurrentPlayerProfile.Name} 来一场 2v2 双打切磋？");
		}

		AppendThoughtEntry(thought);
		AppendPlayerSpeechEntry(playerReply);
		AppendSystemEntry($"与「{target.Name}」交流完毕（好感度 +{favGain} → {target.Favorability} · 耗时 15 分钟）。");

		AdvanceTimeInternal(15);
		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, $"与「{target.Name}」畅聊了一番（好感度 +{favGain}）。");
	}

	private Dictionary<string, object?> ExecuteGroupChatInternal(RpgRoomDef room)
	{
		var inRoom = _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.ToList();
		if (inRoom.Count < 2)
			return BuildResult(false, "需要至少 2 位角色同处一室才能开启全员畅谈，先邀请伙伴同行或前往热闹的决斗大厅吧。");

		if (_state.Spirit < 8)
			return BuildResult(false, "精气不足，先休息片刻再一起聊天吧！");

		_state.Spirit = Math.Max(0, _state.Spirit - 8);
		_state.Mood = Math.Min(100, _state.Mood + 12);

		RpgNpcState a = inRoom[0];
		RpgNpcState b = inRoom[1];
		RpgNpcState? c = inRoom.Count >= 3 ? inRoom[2] : null;
		string namesStr = string.Join("、", inRoom.Select(static n => n.Name.Split('·')[^1].Trim()));

		foreach (RpgNpcState n in inRoom)
		{
			n.Favorability = Math.Clamp(n.Favorability + 16, 0, 999);
			n.Mood = MathF.Min(100f, n.Mood + 12f);
		}

		AppendNarrationEntry(
			$"在【{room.Name}】的融洽氛围里，你与 {namesStr} 围坐在一起摊开各自的「Ego」主卡组，热火朝天地交流起构筑心得与街区趣闻。",
			$"与 {namesStr} 全员畅谈");
		AppendNpcSpeechEntry(a,
			$"哈哈，没想到 {b.Name.Split('·')[^1].Trim()} 也在研究「Ego·共鸣反击波」的投入比例！{CurrentPlayerProfile.Name}，要不待会儿我们直接组队来一场 2v2 双打演练？");
		AppendNpcSpeechEntry(b,
			$"正合我意！有 {CurrentPlayerProfile.Name} 坐镇指挥，这支小队的爆发力绝对能横扫整个星辉城区——顺便还能帮卡店攒一波口碑呢！");
		if (c is not null)
		{
			AppendNpcSpeechEntry(c,
				$"算我一个！刚好我也带了几张新调好的 Ego 备牌，人多一起复盘比单练有意思多了。");
		}
		AppendThoughtEntry($"几个人凑在一起聊牌就是热闹，每个人的兴致都被彻底点燃了（在场 {inRoom.Count} 人好感度均 +16）。");
		AppendPlayerSpeechEntry("好主意，等大家调整好备牌，随时可以开一场热热闹闹的双打对局！");

		AdvanceTimeInternal(20);
		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, $"与 {namesStr} 全员畅谈甚欢（在场 {inRoom.Count} 人好感度均 +16）。");
	}

	private Dictionary<string, object?> ExecuteGroupGiftInternal(RpgRoomDef room)
	{
		var inRoom = _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, room.Id, StringComparison.Ordinal))
			.ToList();
		if (inRoom.Count == 0)
			return BuildResult(false, $"【{room.Name}】当前没有可赠礼的对象。");

		int cost = 60 * inRoom.Count;
		if (!_cardShop.TrySpendCoins(cost, $"向【{room.Name}】全员赠送限定 Ego 主题卡包（共 {inRoom.Count} 份）"))
			return BuildResult(false, $"DP 不足（全员赠礼需要 {cost} DP）。");

		string namesStr = string.Join("、", inRoom.Select(static n => n.Name.Split('·')[^1].Trim()));
		foreach (RpgNpcState n in inRoom)
		{
			n.Favorability = Math.Clamp(n.Favorability + 28, 0, 999);
			n.Mood = MathF.Min(100f, n.Mood + 14f);
		}
		_state.Mood = Math.Min(100, _state.Mood + 10);

		AppendNarrationEntry($"你向在场的 {namesStr} 每人递出一包限定「Ego 自我共鸣」主题卡包，大厅里顿时响起一片惊喜的拆包声。", $"全员赠礼（{inRoom.Count} 份）");
		AppendNpcSpeechEntry(inRoom[0], $"居然给大家每人都准备了补充包？太破费了，{CurrentPlayerProfile.Name}！今天就用拆出来的新卡切磋吧！");
		AppendSystemEntry($"全员赠礼成功：{namesStr} 好感度均 +28（消耗 {cost} DP）。");

		AdvanceTimeInternal(10);
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, $"向 {namesStr} 赠送了限定卡包（全员好感 +28）！");
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteGiftInternal(RpgRoomDef room, RpgNpcState? target)
	{
		if (target is null)
			return BuildResult(false, $"【{room.Name}】当前没有可赠礼的对象。");

		(int coins, _, _) = _cardShop.GetEconomySummary();
		const int giftCost = 60;
		if (coins < giftCost)
			return BuildResult(false, $"DP 不足（选购一份限定 Ego 卡包礼盒需要 {giftCost} DP，当前 {coins} DP）。");

		bool paid = _cardShop.TrySpendCoins(giftCost, $"向「{target.Name}」赠送限定 Ego 主题卡包礼盒");
		if (!paid)
			return BuildResult(false, $"DP 不足（需要 {giftCost} DP）。");

		int favGain = 34;
		target.Favorability = Math.Clamp(target.Favorability + favGain, 0, 999);
		target.Mood = MathF.Min(100f, target.Mood + 16f);
		_state.Mood = Math.Min(100, _state.Mood + 8);

		AppendNarrationEntry(
			$"你递出一盒印着星轨纹路的限定「Ego 自我共鸣」卡包礼盒。{target.Name} 轻轻摩挲着丝绒盒面，眼底泛起掩不住的笑意。",
			"限定「Ego 自我共鸣」卡包礼盒");
		AppendNpcSpeechEntry(target, $"居然挑中了我最想要的那款限定卡包……谢谢你，{CurrentPlayerProfile.Name}！这份心意我一定会好好珍藏在主卡组里。");
		AppendThoughtEntry($"看样子这 {giftCost} DP 花得相当值，对方的眼神明显柔和了许多。");
		AppendPlayerSpeechEntry("刚好在卡店进货时看到很衬你的卡组风格，顺手带了一份。");
		AppendSystemEntry($"赠礼成功！「{target.Name}」好感度 +{favGain}（当前 {target.Favorability}）。");

		AdvanceTimeInternal(10);
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, $"向「{target.Name}」送出卡包礼盒，好感度 +{favGain}！");
		res["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteExploreInternal(RpgRoomDef room)
	{
		if (_state.Stamina < 12)
			return BuildResult(false, "体力不足（需要至少 12 点体力），先休整或回家睡一觉吧！");

		_state.Stamina = Math.Max(0, _state.Stamina - 12);
		_state.Spirit = Math.Max(0, _state.Spirit - 6);
		_state.TotalExplorations++;

		int partyBonus = _state.Npcs.Count(static n => n.IsFollowingPlayer);
		int roll = _rng.Next(100);
		IReadOnlyDictionary<string, object?>? shopSnap = null;
		string summary;

		if (roll < 38)
		{
			int foundCoins = 45 + _rng.Next(6) * 15 + partyBonus * 15;
			var rw = _cardShop.GrantStorytellerReward(foundCoins, 2, 0, CardShopRarity.N, $"在【{room.Name}】探索收获");
			if (rw.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sd) shopSnap = sd;
			summary = $"在【{room.Name}】协助整理决斗终端，获赠 +{foundCoins} DP。";
			string compNote = partyBonus > 0 ? "在同行伙伴的热心协助下，" : "";
			AppendNarrationEntry($"{compNote}你在【{room.Name}】巡视时，顺手替年轻牌手校正好了一副卡手严重的构筑。对方连声道谢，递上一份 DP 谢礼。", $"+{foundCoins} DP");
			AppendThoughtEntry("在星辉城里，只要懂构筑，走到哪儿都不愁赚 DP。");
		}
		else if (roll < 72)
		{
			var entries = OriginalEgoArchetypePack.Entries;
			var picked = entries[_rng.Next(entries.Count)];
			var rarity = _rng.Next(100) < (22 + partyBonus * 10) ? CardShopRarity.SR : CardShopRarity.R;
			var rw = _cardShop.GrantStorytellerReward(20, 3, picked.Id, rarity, $"在【{room.Name}】淘到原创 Ego 单卡");
			if (rw.TryGetValue("snapshot", out var ss) && ss is IReadOnlyDictionary<string, object?> sd) shopSnap = sd;
			summary = $"在【{room.Name}】淘到 [{rarity}] 单卡「{picked.Name}」×1！";
			AppendNarrationEntry($"你在【{room.Name}】角落的旧卡交换箱里翻找片刻，指尖触到一张微光流转的「{picked.Name}」，仔细核对品相几乎全新。", $"「{picked.Name}」");
			AppendThoughtEntry("品相完美无损……既可以编进自己的「Ego」主力卡组，也能摆上卡店货架卖个好价钱。");
		}
		else
		{
			var stRes = _storyteller.TriggerNow(room.DistrictId, null);
			summary = stRes.TryGetValue("message", out var m) && m is string s ? s : "探索中触发了新的街区事件！";
			AppendNarrationEntry($"你在【{room.Name}】打探街区近况时，腕表终端突然亮起——星辉电报刚刚推送了一条新的动态讯号。", "新的星辉电报");
			AppendIncidentEntry("探索触发电报", summary, "#38E1FF");
		}

		AdvanceTimeInternal(20);
		EnsureValidTargetInCurrentRoom();
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, summary);
		if (shopSnap is not null) res["card_shop_snapshot"] = shopSnap;
		res["storyteller_snapshot"] = _storyteller.GetSnapshot();
		return res;
	}

	private Dictionary<string, object?> ExecuteRestInternal(RpgRoomDef room)
	{
		int stamGain = room.PoiKind is RpgRoomPoiKind.ShelterRest or RpgRoomPoiKind.HomeBedroom ? 28 : 18;
		int spirGain = room.PoiKind is RpgRoomPoiKind.ShelterRest or RpgRoomPoiKind.HomeBedroom ? 32 : 20;
		_state.Stamina = Math.Min(_state.MaxStamina, _state.Stamina + stamGain);
		_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + spirGain);
		_state.Mood = Math.Min(100, _state.Mood + 10);

		AppendNarrationEntry($"你在【{room.Name}】找了张安静的座位坐下，一边抿着热饮一边重新理顺主卡组的抽滤曲线，疲惫感随热气一同散去。", "体力与精气显著恢复");
		AppendThoughtEntry("急于求成容易错算连锁，保持清醒的头脑才能在关键回合神抽逆转。");
		AppendSystemEntry($"休整完成（体力 +{stamGain}、精气 +{spirGain} · 耗时 30 分钟）。");

		AdvanceTimeInternal(30);
		_snapshotRevision++;
		SaveStateSafe();
		return BuildResult(true, $"在【{room.Name}】休整片刻，体力 +{stamGain}、精气 +{spirGain}。");
	}

	private Dictionary<string, object?> ExecuteTrainDeckInternal(RpgRoomDef room)
	{
		if (_state.Stamina < 8)
			return BuildResult(false, "体力不足，先休息一下再模拟演练卡组吧！");

		_state.Stamina = Math.Max(0, _state.Stamina - 8);
		_state.Spirit = Math.Min(_state.MaxSpirit, _state.Spirit + 8);
		_state.Mood = Math.Min(100, _state.Mood + 6);
		var rw = _cardShop.GrantStorytellerReward(30, 4, 0, CardShopRarity.N, "单人牌序演练心得");

		AppendNarrationEntry($"你在【{room.Name}】铺开便携卡垫，连续模拟了五轮「Ego·初醒观测者」接「Ego·终焉箱庭龙」的先攻展开，手顺得令人安心。", "先攻展开模拟");
		AppendThoughtEntry("这套「Ego」抽滤与反击陷阱的配比已经越来越成熟了。");
		AppendSystemEntry("牌序演练完成（口碑 +4、+30 DP · 耗时 20 分钟）。");

		AdvanceTimeInternal(20);
		_snapshotRevision++;
		SaveStateSafe();
		var res = BuildResult(true, "完成一轮 Ego 构筑演练（口碑 +4、+30 DP）。");
		if (rw.TryGetValue("snapshot", out var ss)) res["card_shop_snapshot"] = ss;
		return res;
	}

	private Dictionary<string, object?> ExecuteSleepInternal(RpgRoomDef room)
	{
		if (!room.CanSleepHere)
		{
			_state.CurrentRoomId = "home_bedroom";
			MarkRoomVisitedInternal("home_bedroom");
		}

		_state.Day++;
		_state.MinuteOfDay = 8 * 60;
		_state.WeatherIndex = _rng.Next(s_weathers.Length);
		_state.Stamina = _state.MaxStamina;
		_state.Spirit = _state.MaxSpirit;
		_state.Mood = Math.Clamp(_state.Mood + 18, 65, 100);

		foreach (RpgNpcState npc in _state.Npcs)
		{
			npc.Rest = 92f;
			npc.DuelDrive = 45f + _rng.Next(32);
			npc.ShopCuriosity = 40f + _rng.Next(30);
			npc.Mood = MathF.Max(74f, npc.Mood);
			if (npc.IsFollowingPlayer)
				npc.CurrentRoomId = _state.CurrentRoomId;
		}

		// Daily Card Shop Auto-Restock + Assigned Staff Passive Revenue!
		var restockRes = _cardShop.RestockAllBoxes(isDailyAutoRestock: true);
		(int staffCoins, int staffRep, int staffCnt, string staffSummary) = _cardShop.ApplyDailyStaffPassiveRevenue();
		if (staffCnt > 0)
		{
			foreach (RpgNpcState npc in _state.Npcs.Where(static n => n.AssignedToShop))
				npc.Favorability = Math.Clamp(npc.Favorability + 6, 0, 999);
		}

		TickNpcRoomRoutines(minutesElapsed: 60, emitPlayerRoomLogs: false);
		EnsureValidTargetInCurrentRoom();

		string restockNote = restockRes.TryGetValue("restocked_packs", out var rp) && rp is int rpi && rpi > 0
			? $" 卡店晨间物流已自动补满 {rpi} 包卡箱。"
			: "";
		AppendIncidentEntry(
			$"第 {_state.Day} 天（{GetWeekdayLabel()}）· {GetWeatherLabel()}",
			$"一夜好眠，体力与精气已完全回满！晨光洒进店长卧室，星辉城区的牌手们开始了新一天的决斗日常。{restockNote}",
			"#E6C682");
		if (!string.IsNullOrWhiteSpace(staffSummary))
			AppendSystemEntry(staffSummary);
		AppendThoughtEntry("新的一天开始了——先去看看卡店货架，再约顺眼的牌手打几局「Ego」吧。");

		_snapshotRevision++;
		SaveStateSafe();
		OnAutoSaveRequested?.Invoke($"第 {_state.Day} 天清晨自动存档");
		var outRes = BuildResult(true, $"晚安！已迎来第 {_state.Day} 天清晨（体力与精气全满{(staffCoins > 0 ? $"，店员创收 +{staffCoins} DP" : "")}）。");
		outRes["card_shop_snapshot"] = _cardShop.GetSnapshot();
		return outRes;
	}

	// -------------------------------------------------------------------------
	// Time Clock & Autonomous Room-Level NPC Daily Routines
	// -------------------------------------------------------------------------

	private void AdvanceTimeInternal(int minutes)
	{
		if (minutes <= 0)
			return;

		_state.MinuteOfDay += minutes;
		if (_state.MinuteOfDay >= 24 * 60)
		{
			_state.MinuteOfDay -= 24 * 60;
			_state.Day++;
			_state.WeatherIndex = _rng.Next(s_weathers.Length);
			AppendSystemEntry($"午夜钟声敲响，迎来第 {_state.Day} 天（{GetWeekdayLabel()} · {GetWeatherLabel()}）。");
		}

		float simSeconds = minutes * 1.4f;
		_cardShop.TickWorld(simSeconds);
		string activeDist = GetCurrentRoomInternal().DistrictId;
		if (_storyteller.Tick(simSeconds, activeDist))
		{
			var stSnap = _storyteller.GetSnapshot();
			if (stSnap.TryGetValue("incidents", out var listObj) && listObj is List<object?> list && list.Count > 0)
			{
				if (list[^1] is IReadOnlyDictionary<string, object?> latest)
				{
					string incRoom = ResolveRoomForIncident(latest);
					string rName = _roomsById.TryGetValue(incRoom, out var rd) ? rd.Name : "星辉城区";
					AppendIncidentEntry(
						$"星辉电报 · {latest["title"]}",
						$"地点：【{rName}】 · 点击右侧电报详情或前往该街区以决斗解决。",
						latest["accent_hex"]?.ToString() ?? "#38E1FF");
				}
			}
		}

		TickNpcRoomRoutines(minutes, emitPlayerRoomLogs: true);
	}

	private void TickNpcRoomRoutines(int minutesElapsed, bool emitPlayerRoomLogs)
	{
		(_, _, bool isShopOpen) = _cardShop.GetEconomySummary();
		bool isNight = _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60;
		float scale = minutesElapsed / 10f;

		foreach (RpgNpcState npc in _state.Npcs)
		{
			if (!npc.IsUnlocked || (npc.IsCardSpirit && string.IsNullOrWhiteSpace(npc.CurrentRoomId)))
				continue;

			if (npc.IsFollowingPlayer)
			{
				npc.CurrentRoomId = _state.CurrentRoomId;
				npc.CurrentJob = RpgNpcJobKind.FollowingPlayer;
				npc.Mood = Math.Clamp(npc.Mood + 2.0f * scale, 40f, 100f);
				npc.DuelDrive = Math.Clamp(npc.DuelDrive + 4f * scale, 0f, 100f);
				npc.ThoughtTag = npc.CompanionOrder == 1 ? "主搭档 · 跃跃欲试 2v2 双打" : "同行中 · 随你漫步星辉城";
				continue;
			}

			if (npc.AssignedToShop)
			{
				npc.CurrentRoomId = "home_shop_floor";
				npc.CurrentJob = RpgNpcJobKind.VisitCardShop;
				npc.ThoughtTag = "驻守星辉卡店 · 招呼来客";
				continue;
			}

			npc.DuelDrive = Math.Clamp(npc.DuelDrive + (npc.CurrentJob == RpgNpcJobKind.SeekDuelArena ? -8f : 7f) * scale, 0f, 100f);
			npc.ShopCuriosity = Math.Clamp(npc.ShopCuriosity + (npc.CurrentJob == RpgNpcJobKind.VisitCardShop ? -10f : (isShopOpen ? 10f : -3f)) * scale, 0f, 100f);
			npc.Rest = Math.Clamp(npc.Rest + (npc.CurrentJob == RpgNpcJobKind.RestAtShelter ? 14f : (isNight ? -9f : -4f)) * scale, 0f, 100f);
			npc.Mood = Math.Clamp(npc.Mood + (npc.CurrentJob == RpgNpcJobKind.RestAtShelter ? 4f : 1.5f) * scale, 20f, 100f);

			RpgNpcJobKind chosenJob;
			RpgRoomPoiKind desiredPoi;
			string thoughtTag;

			if (isShopOpen && npc.ShopCuriosity >= 58f)
			{
				chosenJob = RpgNpcJobKind.VisitCardShop;
				desiredPoi = RpgRoomPoiKind.ShopCounter;
				thoughtTag = "逛玩家卡店 · 淘选 Ego 单卡";
			}
			else if (npc.DuelDrive >= 66f)
			{
				chosenJob = RpgNpcJobKind.SeekDuelArena;
				desiredPoi = RpgRoomPoiKind.ArenaCourt;
				thoughtTag = $"战意 {(int)MathF.Round(npc.DuelDrive)}% · 决斗场寻战";
			}
			else if (npc.Rest <= 30f || (isNight && npc.Rest <= 58f))
			{
				chosenJob = RpgNpcJobKind.RestAtShelter;
				desiredPoi = RpgRoomPoiKind.ShelterRest;
				thoughtTag = isNight ? "夜间休整 · 构筑新卡组" : "稍作休息 · 整理手牌";
			}
			else
			{
				chosenJob = RpgNpcJobKind.WanderSocialize;
				desiredPoi = RpgRoomPoiKind.CaravanPlaza;
				thoughtTag = "漫步街区 · 交流 Ego 构筑";
			}

			npc.CurrentJob = chosenJob;
			npc.ThoughtTag = thoughtTag;

			// 3. Decide whether NPC migrates to a matching POI room (gentle probability so NPCs don't teleport every 5 min)
			string oldRoomId = npc.CurrentRoomId;
			RpgRoomDef? curRoom = _roomsById.GetValueOrDefault(oldRoomId);
			if (curRoom is not null && curRoom.PoiKind == desiredPoi && _rng.Next(100) < 68)
				continue;

			string homeCityId = _districtsById.TryGetValue(npc.HomeDistrictId, out var hDist) ? hDist.CityId : "city_starlight";
			var candidates = _dynamicRooms.Where(r =>
				r.PoiKind == desiredPoi &&
				_districtsById.TryGetValue(r.DistrictId, out var rDist) &&
				string.Equals(rDist.CityId, homeCityId, StringComparison.OrdinalIgnoreCase)).ToList();
			if (candidates.Count == 0)
				continue;

			// Bias toward NPC's home district (70%) so neighborhoods feel anchored yet dynamic
			var homeCandidates = candidates.Where(r => r.DistrictId == npc.HomeDistrictId).ToList();
			RpgRoomDef dest = (homeCandidates.Count > 0 && _rng.Next(100) < 70)
				? homeCandidates[_rng.Next(homeCandidates.Count)]
				: candidates[_rng.Next(candidates.Count)];

			if (string.Equals(dest.Id, oldRoomId, StringComparison.Ordinal))
				continue;

			npc.CurrentRoomId = dest.Id;
			if (emitPlayerRoomLogs)
			{
				if (string.Equals(dest.Id, _state.CurrentRoomId, StringComparison.Ordinal))
					AppendSystemEntry($"{npc.Name} 走进了【{dest.Name}】（{npc.ThoughtTag}）。");
				else if (string.Equals(oldRoomId, _state.CurrentRoomId, StringComparison.Ordinal))
					AppendSystemEntry($"{npc.Name} 挥手告别，动身前往了【{dest.Name}】。");
			}
		}
	}

	private (string Narration, string Highlight, string NpcLine, string Thought, string PlayerReply) BuildRichDialogueBeat(RpgNpcState npc, RpgRoomDef room)
	{
		string pName = CurrentPlayerProfile.Name;
		int idx = npc.TalkStage % 3;

		return npc.Id switch
		{
			"aria" => idx switch
			{
				0 => (
					$"日光斜照在【{room.Name}】的玻璃窗棂上，{npc.Name} 轻轻洗开手中泛着银蓝光泽的「Ego」卡组，唇角扬起温柔而笃定的笑意。",
					"“用打牌把一切讲清楚”",
					$"早安，{pName}！星辉城里的新牌手最近都在聊「Ego·终焉箱庭龙」的展开思路呢。既然在这儿遇上了，要不要顺手来一局检验下最新构筑？",
					"艾莉亚一提到决斗眼神就会亮起来……不过她的「Ego」检索链确实很棘手，得留好反击陷阱。",
                    "正好我也刚把「Ego·自我共鸣」卡组微调完，随时可以开打。"
				),
				1 => (
					$"{npc.Name} 靠在栏杆边，把一张「Ego·箱庭展开」夹在指间轻轻晃了晃，声音放柔了些许。",
					"“其实很期待和你并肩站在舞台上”",
					$"……其实啊，{pName}，我偶尔也会想，如果哪天黑曜卡团的大部队真的杀到城门前，只要你在我身边亮出决斗盘，我就一点也不会慌了。",
					"这人平时总是导师做派，突然打起直球来还挺让人招架不住的……",
                    "放心吧，不管是踢馆还是锦标赛，有我接招，绝不会让星辉城丢面子。"
				),
				_ => (
					$"微风掠过【{room.Name}】，{npc.Name} 仔细翻看着你的备牌构筑，不时用铅笔在卡表旁写下批注。",
					"“这套牌已经有了只属于你的灵魂”",
					$"你的卡组节奏比刚来星辉城时凌厉多了。记住哦，真正厉害的决斗者不是照抄上位，而是让每一张牌都回应自己的心意。",
					"能得到首席导师这么高的评价，说明这段时间的卡店经营和实战没白费。",
                    "谢谢你的建议，回头我就把那两张 Ego 陷阱也补进构筑里。"
				),
			},
			"craft_ren" => (
				$"{npc.Name} 从工作台后探出身子，手指灵巧地把一枚刚压好金边的卡盒推到你面前。",
				"“稀有的 Ego 闪卡正在升值”",
				$"哟，{pName}！最近商业街的收藏家都在高价扫货「Ego」系列原画卡。你店里要是有多余的 SR 或 UR，趁着行情好快摆上货架！",
				"不愧是工坊牌匠，对星辉城单卡市价的嗅觉比谁都灵。",
                "收到情报！回头我就去拆两包 Ego 主题包补货。"
			),
			"shion" => (
				$"水光映在 {npc.Name} 柔和的侧脸上，她轻哼着不成调的旋律，将一副浅碧色卡套的牌组收进袖口。",
				"“牌局就像溪水一样讲究顺势而流”",
				$"在这里遇到 {pName} 真巧呀……如果觉得城里太喧闹，随时可以来东岸找我喝茶、或者打一局慢节奏的消耗战哦。",
				"听汐音说话整个人都安静下来了，精气似乎都恢复了不少。",
                "这里的风景确实让人放松，待会儿陪你来一局水韵对决吧。"
			),
			"challenger_leo" => (
				$"{npc.Name} 兴致勃勃地拍了拍腰间的决斗盘，眼里闪烁着纯粹的战意。",
				"“不打一架手痒得不行！”",
				$"嘿，{pName}！听大家说你最近连踢馆的家伙都一并收拾了？太酷了！快跟我打一局，让我见识见识「Ego·终焉箱庭龙」真正的爆发力！",
				"雷欧这股子纯粹的牌瘾还真让人讨厌不起来，简直是最佳陪练。",
                "行啊，正愁没热身对手，亮出你的先锋卡组吧！"
			),
			_ => (
				$"在【{room.Name}】清爽的微风中，{npc.Name} 微笑着向你颔首致意，顺手聊起了最近街区里流传的新奇卡组。",
				"“牌桌上的默契最不会骗人”",
				$"见到你真高兴，{pName}。听说最近叙事者频繁在街区里投放「Ego 补给舱」，出门探索时可别错过那些发光的讯号哦！",
				"多跟街区里的大家打好关系，不仅情报灵通，连店里的口碑也会跟着水涨船高。",
                "多谢提醒，有空我们也在牌桌上好好切磋一局。"
			),
		};
	}

	// -------------------------------------------------------------------------
	// Feed Helpers, Initialization & Serialization
	// -------------------------------------------------------------------------

	private void AppendNpcSpeechEntry(RpgNpcState npc, string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "npc_speech",
		Timestamp = FormatClock(),
		SpeakerId = npc.Id,
		SpeakerName = npc.Name,
		AvatarKey = npc.AvatarKey,
		AccentHex = npc.AccentHex,
		Favorability = npc.Favorability,
		MoodGlyph = npc.Mood >= 75f ? "☀" : (npc.Mood >= 45f ? "☁" : "💧"),
		Text = text,
	});

	private void AppendPlayerSpeechEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "player_speech",
		Timestamp = FormatClock(),
		SpeakerId = "player",
		SpeakerName = CurrentPlayerProfile.Name,
		AvatarKey = "player",
		AccentHex = "#FBBF24",
		MoodGlyph = "☀",
		Text = text,
	});

	private void AppendNarrationEntry(string text, string highlightQuote = "") => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "narration",
		Timestamp = FormatClock(),
		Text = text,
		HighlightQuote = highlightQuote,
	});

	private void AppendThoughtEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "thought",
		Timestamp = FormatClock(),
		TagLabel = "✦ 心声",
		Text = text,
	});

	private void AppendIncidentEntry(string title, string text, string accentHex) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "incident",
		Timestamp = FormatClock(),
		TagLabel = title,
		AccentHex = accentHex,
		Text = text,
	});

	private void AppendSystemEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "system",
		Timestamp = FormatClock(),
		Text = text,
	});

	private void AppendDividerEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "divider",
		Timestamp = FormatClock(),
		Text = text,
	});

	private void AddFeedEntry(RpgFeedEntry entry)
	{
		_feedSeq++;
		entry.Seq = _feedSeq;
		_state.RecentFeed.Add(entry);
		while (_state.RecentFeed.Count > MaxFeedEntries)
			_state.RecentFeed.RemoveAt(0);
	}

	private void LoadOrInitializeState()
	{
		try
		{
			if (File.Exists(_saveFilePath))
			{
				string json = File.ReadAllText(_saveFilePath);
				EraRpgSaveData? loaded = JsonSerializer.Deserialize<EraRpgSaveData>(json, s_jsonOptions);
				if (loaded is not null && loaded.Npcs.Count > 0 && _roomsById.ContainsKey(loaded.CurrentRoomId))
				{
					_state = loaded;
					_state.VisitedRoomIds ??= [];
					MarkRoomVisitedInternal(_state.CurrentRoomId);
					EnsureDefaultCardSpiritsPresent();
					_feedSeq = _state.RecentFeed.Count > 0 ? _state.RecentFeed.Max(static e => e.Seq) : 0;
					EnsureValidTargetInCurrentRoom();
					_loadedFromExistingSaveFile = true;
					return;
				}
			}
		}
		catch
		{
			// Fall through to fresh initialization cleanly
		}

		_state = CreateFreshInitialState(EraWorldGameMode.Story, autoGenericKojo: true, activeSlotId: 1);
		EnsureDefaultCardSpiritsPresent();

		// Atmospheric Starlight City opening scene (zero external game names, zero 4th-wall engine text)
		AppendNarrationEntry(
			"清晨的日光穿透【星辉城区 · 星辉决斗大厅】的弧形玻璃穹顶，大厅中央的全息决斗屏缓缓亮起。在这座以卡牌决斗裁决一切纷争与机遇的星辉城，你新开张的星辉卡店与全新「Ego（自我）」卡组正迎来崭新的一天。",
			"“以卡牌决斗裁决一切的星辉城”");
		AppendNpcSpeechEntry(_state.Npcs[0],
			$"早安，{CurrentPlayerProfile.Name}！听说你刚组好一套全新的「Ego·自我共鸣」卡组？雷欧和莲刚好也在大厅里——不管是来一场 1v1 切磋、组队打 2v2 双打，还是先去卡店开门赚 DP，我都随时奉陪！");
		AppendThoughtEntry("今天大厅里格外热闹，艾莉亚、雷欧和莲都在场。先和大家打声招呼，顺便留意星辉电报的新动向吧。");
		AppendPlayerSpeechEntry("没问题，先热热身——今天也好好经营卡店、逛逛星辉城各个街区。");

		SaveStateSafe();
	}

	private static EraRpgSaveData CreateFreshInitialState(EraWorldGameMode gameMode, bool autoGenericKojo, int activeSlotId) => new()
	{
		SchemaVersion = 3,
		GameMode = gameMode,
		AutoGenericKojo = autoGenericKojo,
		ActiveSaveSlotId = Math.Clamp(activeSlotId, 1, 99),
		Day = 1,
		MinuteOfDay = 8 * 60 + 30,
		WeatherIndex = 0,
		CurrentRoomId = "city_hall",
		SelectedTargetNpcId = "aria",
		IsGroupInteractionMode = false,
		Stamina = 100,
		MaxStamina = 100,
		Spirit = 100,
		MaxSpirit = 100,
		Mood = 88,
		VisitedRoomIds = ["city_hall"],
		Npcs =
		[
			new() { Id = "aria", Name = "星辉导师 · 艾莉亚", Title = "星辉决斗馆首席导师", Gender = EraGender.Female, AvatarKey = "duelist_aria", AccentHex = "#38E1FF", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_starlight_city", CurrentRoomId = "city_hall", Favorability = 240, DuelDrive = 72f, ThoughtTag = "在决斗大厅等待切磋", LinkedCardCode = OriginalStarlightPack.AriaAceCode, PersonalityArchetype = "elegant" },
			new() { Id = "challenger_leo", Name = "学院王牌 · 雷欧", Title = "红宿实战特训代表", Gender = EraGender.Male, AvatarKey = "challenger_leo", AccentHex = "#E68BB8", PreferredDeckId = "builtin:vanguard_leon", HomeDistrictId = "dist_academy", CurrentRoomId = "city_hall", Favorability = 140, DuelDrive = 84f, ThoughtTag = "寻找势均力敌的强敌", LinkedCardCode = OriginalStarlightPack.LeonAceCode, PersonalityArchetype = "knight" },
			new() { Id = "craft_ren", Name = "工坊牌匠 · 莲", Title = "星辉卡牌精品店主", Gender = EraGender.Male, AvatarKey = "duelist_ren", AccentHex = "#E6C682", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_starlight_city", CurrentRoomId = "city_hall", Favorability = 180, ShopCuriosity = 66f, ThoughtTag = "打听最新 Ego 单卡行情", PersonalityArchetype = "cool" },
			new() { Id = "architect_milo", Name = "空间设计师 · 米洛", Title = "星辉卡店设计顾问", Gender = EraGender.Male, AvatarKey = "architect_milo", AccentHex = "#4ADEB8", PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_home_shop", CurrentRoomId = "home_shop_floor", Favorability = 160, ThoughtTag = "规划卡店展柜陈列", PersonalityArchetype = "scholar" },
			new() { Id = "shion", Name = "滨水歌者 · 汐音", Title = "清溪玻璃天桥决斗者", Gender = EraGender.Female, AvatarKey = "duelist_sakura", AccentHex = "#68D3E8", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_waterfront", CurrentRoomId = "water_glass_bridge", Favorability = 195, ThoughtTag = "溪畔调试水韵卡组", PersonalityArchetype = "elegant" },
			new() { Id = "poet_lin", Name = "观景亭词人 · 凛", Title = "东岸亲水亭常客", Gender = EraGender.Female, AvatarKey = "poet_lin", AccentHex = "#D89CE6", PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_waterfront", CurrentRoomId = "water_pavilion", Favorability = 130, ThoughtTag = "赏樱构思卡组连锁", PersonalityArchetype = "scholar" },
			new() { Id = "scout_kairo", Name = "星轨学者 · 凯洛", Title = "南区古符文柱考据者", Gender = EraGender.Genderless, AvatarKey = "duelist_kairo", AccentHex = "#9EA8FF", PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_amphitheater", CurrentRoomId = "amph_center_stage", Favorability = 150, ThoughtTag = "研究星轨符文共鸣", PersonalityArchetype = "scholar" },
		],
	};

	private void EnsureDefaultCardSpiritsPresent()
	{
		// 100% original Starlight / Ego Card Spirits (obeys AGENTS.md §3 & §3.5: monsters default to Genderless!)
		RpgNpcState[] defaultSpirits =
		[
			new()
			{
				Id = "spirit_amber", Name = "卡灵 · 星光见习生 琥珀", Title = "星光咖啡馆投影卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_amber", AccentHex = "#FBBF24",
				PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_home_shop", CurrentRoomId = "",
				Favorability = 120, Mood = 88f, ThoughtTag = "已唤醒 · 可在 [卡灵] 随时具现",
				IsCardSpirit = true, IsUnlocked = true, IsFavorite = true, LinkedCardCode = 90000103, PersonalityArchetype = "energetic",
			},
			new()
			{
				Id = "spirit_iris", Name = "卡灵 · 星光司书 鸢尾", Title = "星象古籍守护卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_iris", AccentHex = "#A78BFA",
				PreferredDeckId = "builtin:starlight_aria", HomeDistrictId = "dist_academy", CurrentRoomId = "",
				Favorability = 80, Mood = 82f, ThoughtTag = "拆包或共鸣赌约唤醒",
				IsCardSpirit = true, IsUnlocked = false, LinkedCardCode = 90000104, PersonalityArchetype = "scholar",
			},
			new()
			{
				Id = "spirit_ego_observer", Name = "卡灵 · Ego 初醒观测者", Title = "自我共鸣观测卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_ego_observer", AccentHex = "#38BDF8",
				PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_starlight_city", CurrentRoomId = "",
				Favorability = 90, Mood = 80f, ThoughtTag = "拆开 Ego 补充包唤醒",
				IsCardSpirit = true, IsUnlocked = false, LinkedCardCode = 90000201, PersonalityArchetype = "scholar",
			},
			new()
			{
				Id = "spirit_ego_dragon", Name = "卡灵 · Ego 终焉箱庭龙", Title = "箱庭王牌龙魂卡灵",
				Gender = EraGender.Genderless, AvatarKey = "spirit_ego_dragon", AccentHex = "#E6C682",
				PreferredDeckId = "builtin:ego_resonance", HomeDistrictId = "dist_amphitheater", CurrentRoomId = "",
				Favorability = 100, Mood = 85f, ThoughtTag = "UR/SER 抽卡或迷宫塔唤醒",
				IsCardSpirit = true, IsUnlocked = false, LinkedCardCode = OriginalEgoArchetypePack.EgoAceDragonCode, PersonalityArchetype = "sovereign",
			},
		];

		foreach (RpgNpcState sp in defaultSpirits)
		{
			if (!_state.Npcs.Any(n => string.Equals(n.Id, sp.Id, StringComparison.Ordinal)))
				_state.Npcs.Add(sp);
		}
	}

	private void MarkRoomVisitedInternal(string roomId)
	{
		if (string.IsNullOrWhiteSpace(roomId))
			return;
		if (!_state.VisitedRoomIds.Contains(roomId, StringComparer.Ordinal))
			_state.VisitedRoomIds.Add(roomId);
	}

	private void SaveStateSafe()
	{
		try
		{
			string? dir = Path.GetDirectoryName(_saveFilePath);
			if (!string.IsNullOrEmpty(dir))
				Directory.CreateDirectory(dir);
			File.WriteAllText(_saveFilePath, JsonSerializer.Serialize(_state, s_jsonOptions));
		}
		catch
		{
			// Keep simulation resilient if disk is temporarily locked
		}
	}

	private RpgRoomDef GetCurrentRoomInternal() =>
		_roomsById.TryGetValue(_state.CurrentRoomId, out var r) ? r : (_dynamicRooms.Count > 0 ? _dynamicRooms[0] : s_rooms[0]);

	private RpgDistrictDef GetDistrictInternal(string districtId) =>
		_districtsById.TryGetValue(districtId, out var d) ? d : (_dynamicDistricts.Count > 0 ? _dynamicDistricts[0] : s_districts[0]);

	private RpgNpcState? ResolveTargetInternal(string? explicitNpcId)
	{
		string id = !string.IsNullOrWhiteSpace(explicitNpcId) ? explicitNpcId! : _state.SelectedTargetNpcId;
		RpgNpcState? found = _state.Npcs.FirstOrDefault(n =>
			string.Equals(n.Id, id, StringComparison.Ordinal) &&
			string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
		return found ?? _state.Npcs.FirstOrDefault(n => string.Equals(n.CurrentRoomId, _state.CurrentRoomId, StringComparison.Ordinal));
	}

	private void EnsureValidTargetInCurrentRoom()
	{
		RpgNpcState? inRoom = ResolveTargetInternal(_state.SelectedTargetNpcId);
		_state.SelectedTargetNpcId = inRoom?.Id ?? "";
	}

	private string FormatClock()
	{
		int h = (_state.MinuteOfDay / 60) % 24;
		int m = _state.MinuteOfDay % 60;
		return $"{h:D2}:{m:D2}";
	}

	private string GetTimeSlotLabel()
	{
		int h = (_state.MinuteOfDay / 60) % 24;
		return h switch
		{
			< 6 => "深夜",
			< 9 => "清晨",
			< 12 => "上午",
			< 14 => "正午",
			< 18 => "午后",
			< 21 => "傍晚",
			_ => "夜晚",
		};
	}

	private string GetWeekdayLabel() => s_weekdays[Math.Max(0, _state.Day - 1) % s_weekdays.Length];
	private string GetWeatherLabel() => s_weathers[Math.Clamp(_state.WeatherIndex, 0, s_weathers.Length - 1)];

	private static string FormatFavorRank(int fav) => fav switch
	{
		>= 600 => "S · 灵魂共鸣",
		>= 400 => "A · 挚友羁绊",
		>= 240 => "B · 默契牌友",
		>= 120 => "C · 熟络常客",
		>= 40 => "D · 初识牌手",
		_ => "E · 萍水相逢",
	};

	private static string FormatGenderLabel(EraGender g) => g switch
	{
		EraGender.Male => "男性",
		EraGender.Female => "女性",
		EraGender.Futanari => "扶她",
		_ => "无性别",
	};

	private Dictionary<string, object?> BuildResult(bool success, string message) => new()
	{
		["success"] = success,
		["message"] = message,
		["snapshot"] = BuildSnapshotInternal(),
	};

	private Dictionary<string, object?> BuildSnapshotInternal()
	{
		RpgRoomDef curRoom = GetCurrentRoomInternal();
		RpgDistrictDef curDist = GetDistrictInternal(curRoom.DistrictId);
		RpgNpcState? selectedTarget = ResolveTargetInternal(_state.SelectedTargetNpcId);
		(int coins, int rep, bool isShopOpen) = _cardShop.GetEconomySummary();

		// Map active Storyteller incidents onto concrete 2D rooms & districts!
		var stSnap = _storyteller.GetSnapshot();
		var incidentsByRoom = new Dictionary<string, List<IReadOnlyDictionary<string, object?>>>(StringComparer.Ordinal);
		var incidentsByDistrict = new Dictionary<string, int>(StringComparer.Ordinal);
		var mappedIncidents = new List<object?>();
		if (stSnap.TryGetValue("incidents", out var rawInc) && rawInc is List<object?> rawList)
		{
			foreach (object? obj in rawList)
			{
				if (obj is not IReadOnlyDictionary<string, object?> inc) continue;
				string roomId = ResolveRoomForIncident(inc);
				RpgRoomDef? rdef = _roomsById.GetValueOrDefault(roomId);
				string distId = rdef?.DistrictId ?? "dist_starlight_city";

				if (!incidentsByRoom.TryGetValue(roomId, out var rlist))
				{
					rlist = [];
					incidentsByRoom[roomId] = rlist;
				}
				rlist.Add(inc);
				incidentsByDistrict[distId] = incidentsByDistrict.GetValueOrDefault(distId) + 1;

				var enriched = new Dictionary<string, object?>(inc)
				{
					["room_id"] = roomId,
					["room_name"] = rdef?.Name ?? "星辉大厅",
					["district_id"] = distId,
					["district_name"] = GetDistrictInternal(distId).Name,
					["is_in_current_room"] = string.Equals(roomId, curRoom.Id, StringComparison.Ordinal),
				};
				mappedIncidents.Add(enriched);
			}
		}

		// Build 3x3 District Tile Grid for current District
		var gridCells = new List<object?>(9);
		for (int gy = 0; gy < 3; gy++)
		{
			for (int gx = 0; gx < 3; gx++)
			{
				RpgRoomDef? cellRoom = _dynamicRooms.FirstOrDefault(r =>
					r.DistrictId == curDist.Id && r.GridX == gx && r.GridY == gy);
				if (cellRoom is null)
				{
					gridCells.Add(new Dictionary<string, object?>
					{
						["gx"] = gx,
						["gy"] = gy,
						["exists"] = false,
					});
					continue;
				}

				var npcsHere = _state.Npcs.Where(n => n.CurrentRoomId == cellRoom.Id).ToList();
				bool hasInc = incidentsByRoom.TryGetValue(cellRoom.Id, out var incList) && incList.Count > 0;
				string incUrgency = hasInc ? (incList![0].TryGetValue("urgency", out var u) ? u?.ToString() ?? "" : "") : "";
				string incShort = hasInc ? (incList![0].TryGetValue("short_label", out var sl) ? sl?.ToString() ?? "" : "") : "";
				int distSteps = Math.Abs(cellRoom.GridX - curRoom.GridX) + Math.Abs(cellRoom.GridY - curRoom.GridY);

				gridCells.Add(new Dictionary<string, object?>
				{
					["gx"] = gx,
					["gy"] = gy,
					["exists"] = true,
					["room_id"] = cellRoom.Id,
					["name"] = cellRoom.Name,
					["icon"] = cellRoom.Icon,
					["poi_kind"] = cellRoom.PoiKind.ToString(),
					["is_current"] = string.Equals(cellRoom.Id, curRoom.Id, StringComparison.Ordinal),
					["is_adjacent"] = distSteps == 1,
					["npc_count"] = npcsHere.Count,
					["npc_names"] = npcsHere.Select(static n => (object?)n.Name.Split('·')[^1].Trim()).ToList(),
					["has_incident"] = hasInc,
					["incident_urgency"] = incUrgency,
					["incident_short"] = incShort,
					["can_sleep"] = cellRoom.CanSleepHere,
					["has_shop"] = cellRoom.HasCardShopCounter,
					["is_station"] = cellRoom.IsTransitStation,
				});
			}
		}

		// Build Cross-District Transit Node Graph for current city
		var curCityDistricts = _dynamicDistricts
			.Where(d => string.Equals(d.CityId, curDist.CityId, StringComparison.OrdinalIgnoreCase))
			.ToList();
		var transitNodes = new List<object?>(curCityDistricts.Count);
		foreach (RpgDistrictDef d in curCityDistricts)
		{
			int npcCountInDist = _state.Npcs.Count(n => _roomsById.TryGetValue(n.CurrentRoomId, out var nr) && nr.DistrictId == d.Id);
			transitNodes.Add(new Dictionary<string, object?>
			{
				["district_id"] = d.Id,
				["name"] = d.Name,
				["subtitle"] = d.Subtitle,
				["icon"] = d.Icon,
				["accent_hex"] = d.AccentHex,
				["node_x"] = d.NodeX,
				["node_y"] = d.NodeY,
				["entry_room_id"] = d.EntryRoomId,
				["is_current"] = string.Equals(d.Id, curDist.Id, StringComparison.Ordinal),
				["is_connected"] = curDist.ConnectedDistrictIds.Contains(d.Id),
				["connected_ids"] = d.ConnectedDistrictIds.Cast<object?>().ToList(),
				["npc_count"] = npcCountInDist,
				["incident_count"] = incidentsByDistrict.GetValueOrDefault(d.Id),
			});
		}

		var partyList = _state.Npcs
			.Where(static n => n.IsFollowingPlayer)
			.OrderBy(static n => n.CompanionOrder)
			.ToList();

		var presentNpcs = _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, curRoom.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.Select(n => (object?)SerializeNpc(n, selectedTarget?.Id == n.Id))
			.ToList();

		var partyCompanions = partyList
			.Select(n => (object?)SerializeNpc(n, selectedTarget?.Id == n.Id))
			.ToList();

		var nearbyNpcHints = _dynamicRooms
			.Where(r => r.DistrictId == curDist.Id && r.Id != curRoom.Id)
			.Select(r => new
			{
				Room = r,
				Npcs = _state.Npcs.Where(n => n.CurrentRoomId == r.Id).ToList(),
			})
			.Where(static x => x.Npcs.Count > 0)
			.Take(4)
			.Select(static x => (object?)new Dictionary<string, object?>
			{
				["room_id"] = x.Room.Id,
				["room_name"] = x.Room.Name,
				["icon"] = x.Room.Icon,
				["npc_names"] = string.Join("、", x.Npcs.Select(static n => n.Name.Split('·')[^1].Trim())),
			})
			.ToList();

		var roomIncidents = incidentsByRoom.TryGetValue(curRoom.Id, out var hereIncs)
			? hereIncs.Select(inc => (object?)new Dictionary<string, object?>(inc)).ToList()
			: [];

		return new Dictionary<string, object?>
		{
			["day"] = _state.Day,
			["weekday"] = GetWeekdayLabel(),
			["clock"] = FormatClock(),
			["time_slot"] = GetTimeSlotLabel(),
			["weather"] = GetWeatherLabel(),
			["is_night"] = _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60,
			["player_name"] = CurrentPlayerProfile.Name,
			["player_gender"] = FormatGenderLabel(CurrentPlayerProfile.Gender),
			["stamina"] = _state.Stamina,
			["max_stamina"] = _state.MaxStamina,
			["spirit"] = _state.Spirit,
			["max_spirit"] = _state.MaxSpirit,
			["mood"] = _state.Mood,
			["coins"] = coins,
			["reputation"] = rep,
			["shop_is_open"] = isShopOpen,
			["duels_played"] = _state.TotalDuelsPlayed,
			["duels_won"] = _state.TotalDuelsWon,
			["current_district_id"] = curDist.Id,
			["current_district_name"] = curDist.Name,
			["current_district_icon"] = curDist.Icon,
			["current_district_accent"] = curDist.AccentHex,
			["current_room_id"] = curRoom.Id,
			["current_room_name"] = curRoom.Name,
			["current_room_icon"] = curRoom.Icon,
			["current_room_desc"] = curRoom.Description,
			["can_sleep_here"] = curRoom.CanSleepHere,
			["has_shop_here"] = curRoom.HasCardShopCounter,
			["grid_cells"] = gridCells,
			["transit_nodes"] = transitNodes,
			["present_npcs"] = presentNpcs,
			["present_npc_count"] = presentNpcs.Count,
			["party_companions"] = partyCompanions,
			["party_count"] = partyList.Count,
			["max_party_size"] = MaxPartySize,
			["can_group_chat"] = presentNpcs.Count >= 2,
			["can_tag_duel"] = partyList.Count >= 1,
			["lead_companion"] = partyList.Count > 0 ? SerializeNpc(partyList[0], selectedTarget?.Id == partyList[0].Id) : null,
			["nearby_npc_hints"] = nearbyNpcHints,
			["selected_target"] = selectedTarget is not null ? SerializeNpc(selectedTarget, true) : null,
			["room_incidents"] = roomIncidents,
			["all_incidents"] = mappedIncidents,
			["feed"] = _state.RecentFeed.Select(static f => (object?)new Dictionary<string, object?>
			{
				["seq"] = f.Seq,
				["kind"] = f.Kind,
				["timestamp"] = f.Timestamp,
				["speaker_id"] = f.SpeakerId,
				["speaker_name"] = f.SpeakerName,
				["avatar_key"] = f.AvatarKey,
				["accent_hex"] = f.AccentHex,
				["favorability"] = f.Favorability,
				["mood_glyph"] = f.MoodGlyph,
				["text"] = f.Text,
				["highlight_quote"] = f.HighlightQuote,
				["tag_label"] = f.TagLabel,
			}).ToList(),
		};
	}

	private Dictionary<string, object?> SerializeNpc(RpgNpcState n, bool isSelected)
	{
		RpgRoomDef? rm = _roomsById.GetValueOrDefault(n.CurrentRoomId);
		return new Dictionary<string, object?>
		{
			["id"] = n.Id,
			["name"] = n.Name,
			["short_name"] = n.Name.Split('·')[^1].Trim(),
			["title"] = n.Title,
			["gender"] = FormatGenderLabel(n.Gender),
			["avatar_key"] = n.AvatarKey,
			["accent_hex"] = n.AccentHex,
			["preferred_deck_id"] = n.PreferredDeckId,
			["room_id"] = n.CurrentRoomId,
			["room_name"] = rm?.Name ?? "",
			["favorability"] = n.Favorability,
			["favor_rank"] = FormatFavorRank(n.Favorability),
			["mood"] = (int)MathF.Round(n.Mood),
			["duel_drive"] = (int)MathF.Round(n.DuelDrive),
			["job"] = n.CurrentJob.ToString(),
			["thought_tag"] = n.ThoughtTag,
			["duels_fought"] = n.DuelsFought,
			["is_following"] = n.IsFollowingPlayer,
			["companion_order"] = n.CompanionOrder,
			["is_selected"] = isSelected,
		};
	}

	// -------------------------------------------------------------------------
	// Strongly-Typed Immutable ExplorationUiSnapshot Builder (0 Godot Refs)
	// -------------------------------------------------------------------------

	private List<ExplorationIncidentSnapshot> BuildMappedIncidentsInternal(string curRoomId)
	{
		var stSnap = _storyteller.GetSnapshot();
		var result = new List<ExplorationIncidentSnapshot>();
		if (stSnap.TryGetValue("incidents", out var rawInc) && rawInc is List<object?> rawList)
		{
			foreach (object? obj in rawList)
			{
				if (obj is not IReadOnlyDictionary<string, object?> inc) continue;
				string roomId = ResolveRoomForIncident(inc);
				RpgRoomDef? rdef = _roomsById.GetValueOrDefault(roomId);
				string distId = rdef?.DistrictId ?? "dist_starlight_city";
				result.Add(new ExplorationIncidentSnapshot(
					IncidentId: inc.TryGetValue("incident_id", out var iid) ? iid?.ToString() ?? "" : "",
					Title: inc.TryGetValue("title", out var t) ? t?.ToString() ?? "街区电报" : "街区电报",
					ShortLabel: inc.TryGetValue("short_label", out var sl) ? sl?.ToString() ?? "事件" : "事件",
					Body: inc.TryGetValue("body", out var b) ? b?.ToString() ?? "" : "",
					Urgency: inc.TryGetValue("urgency", out var u) ? u?.ToString() ?? "positive_cyan" : "positive_cyan",
					AccentHex: inc.TryGetValue("accent_hex", out var ah) ? ah?.ToString() ?? "#38E1FF" : "#38E1FF",
					RoomId: roomId,
					RoomName: rdef?.Name ?? "星辉决斗大厅",
					DistrictId: distId,
					DistrictName: GetDistrictInternal(distId).Name,
					IsInCurrentRoom: string.Equals(roomId, curRoomId, StringComparison.Ordinal),
					RequiresDuel: inc.TryGetValue("requires_duel", out var rd) && rd is bool bRd && bRd,
					OpponentName: inc.TryGetValue("opponent_name", out var on) ? on?.ToString() ?? "" : "",
					BotDeckId: inc.TryGetValue("bot_deck_id", out var bd) ? bd?.ToString() ?? "builtin:ego_resonance" : "builtin:ego_resonance",
					RewardDp: inc.TryGetValue("reward_coins", out var rc) && rc is int rci ? rci : 0,
					RewardReputation: inc.TryGetValue("reward_reputation", out var rr) && rr is int rri ? rri : 0,
					RewardCardName: inc.TryGetValue("reward_card_name", out var cn) ? cn?.ToString() ?? "" : "",
					RewardCardRarity: inc.TryGetValue("reward_card_rarity", out var cr) ? cr?.ToString() ?? "SR" : "SR",
					ActionLabel: inc.TryGetValue("action_label", out var al) ? al?.ToString() ?? "应对事件" : "应对事件"));
			}
		}
		return result;
	}

	private List<ExplorationIncidentSnapshot> GetMappedIncidentsForRoomInternal(string roomId) =>
		BuildMappedIncidentsInternal(roomId).Where(i => string.Equals(i.RoomId, roomId, StringComparison.Ordinal)).ToList();

	private ExplorationUiSnapshot BuildExplorationSnapshotInternal()
	{
		RpgRoomDef curRoom = GetCurrentRoomInternal();
		RpgDistrictDef curDist = GetDistrictInternal(curRoom.DistrictId);
		RpgNpcState? selectedTarget = ResolveTargetInternal(_state.SelectedTargetNpcId);
		(int coins, int rep, bool isShopOpen) = _cardShop.GetEconomySummary();
		var shopSnap = _cardShop.GetSnapshot();
		int shopCustomerCount = shopSnap.TryGetValue("customers", out var cObj) && cObj is List<object?> clist ? clist.Count : 0;

		var stSnap = _storyteller.GetSnapshot();
		string stId = stSnap.TryGetValue("storyteller_id", out var stid) ? stid?.ToString() ?? "order_cass" : "order_cass";
		string stName = stSnap.TryGetValue("storyteller_name", out var stnm) ? stnm?.ToString() ?? "星轨司书 · 维拉" : "星轨司书 · 维拉";
		string stShort = stSnap.TryGetValue("storyteller_short", out var stsh) ? stsh?.ToString() ?? "司书 · 维拉" : "司书 · 维拉";
		int resSec = stSnap.TryGetValue("resonance_buff_seconds", out var rb) && rb is int rbi ? rbi : 0;

		var incidents = BuildMappedIncidentsInternal(curRoom.Id);
		var visitedSet = new HashSet<string>(_state.VisitedRoomIds ?? [], StringComparer.Ordinal) { curRoom.Id };

		// 1. Free District Room Node-Graph Minimap (arbitrary N room nodes, explicit links + Fog of War, ZERO 3×3 cap!)
		var distRooms = _dynamicRooms
			.Where(r => string.Equals(r.DistrictId, curDist.Id, StringComparison.OrdinalIgnoreCase))
			.ToList();
		Dictionary<string, List<string>> roomAdj = _openWorld.BuildRoomAdjacency(curDist.Id);
		HashSet<string> curNeighbors = roomAdj.TryGetValue(curRoom.Id, out List<string>? curAdjList)
			? new HashSet<string>(curAdjList, StringComparer.OrdinalIgnoreCase)
			: [];

		var cells = new List<MinimapCellSnapshot>(distRooms.Count);
		foreach (RpgRoomDef cellRoom in distRooms)
		{
			List<string> connectedIds = roomAdj.TryGetValue(cellRoom.Id, out List<string>? adjList) ? adjList : [];
			bool isCurrent = string.Equals(cellRoom.Id, curRoom.Id, StringComparison.OrdinalIgnoreCase);
			bool isAdjacent = curNeighbors.Contains(cellRoom.Id);
			bool isVisited = visitedSet.Contains(cellRoom.Id);
			bool hasInc = incidents.Any(inc => string.Equals(inc.RoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase));
			var firstInc = hasInc ? incidents.First(inc => string.Equals(inc.RoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase)) : null;
			bool isUrgent = firstInc is not null && string.Equals(firstInc.Urgency, "urgent_red", StringComparison.Ordinal);
			bool adjacentToVisited = connectedIds.Any(visitedSet.Contains);
			bool isRevealed = isVisited || isAdjacent || adjacentToVisited || hasInc;

			int npcCount = _state.Npcs.Count(n => string.Equals(n.CurrentRoomId, cellRoom.Id, StringComparison.OrdinalIgnoreCase));

			string marker;
			if (isCurrent)
				marker = "@";
			else if (!isVisited)
				marker = "?";
			else if (isUrgent)
				marker = "B";
			else if (cellRoom.HasCardShopCounter)
				marker = "$";
			else if (cellRoom.PoiKind == RpgRoomPoiKind.ArenaCourt)
				marker = "D";
			else if (cellRoom.CanSleepHere)
				marker = "H";
			else if (cellRoom.IsTransitStation)
				marker = "T";
			else
				marker = "·";

			cells.Add(new MinimapCellSnapshot(
				GridX: cellRoom.GridX,
				GridY: cellRoom.GridY,
				Exists: true,
				RoomId: cellRoom.Id,
				RoomName: isVisited || isCurrent ? cellRoom.Name : "未探明节点",
				MarkerGlyph: marker,
				IsVisited: isVisited,
				IsRevealed: isRevealed,
				IsCurrent: isCurrent,
				IsAdjacent: isAdjacent,
				NpcCount: isRevealed ? npcCount : 0,
				HasIncident: hasInc,
				IsUrgentIncident: isUrgent,
				IncidentShortLabel: firstInc?.ShortLabel ?? "",
				AccentHex: isCurrent ? "#E6C682" : (isUrgent ? "#F26D7D" : curDist.AccentHex),
				NodeX: cellRoom.NodeX,
				NodeY: cellRoom.NodeY,
				ConnectedRoomIds: connectedIds));
		}

		// 2. Multi-City Open-World + GoRogue 3×3 Nine-Grid Overworld Sectors per City
		string curCityId = _openWorld.ResolveCityIdForRoom(curRoom.Id);
		EraCityDef? curCityDef = _openWorld.FindCity(curCityId);
		string curCityName = curCityDef?.Name ?? "星辉主城";
		string curCityRegion = curCityDef?.RegionTag ?? "中央星轨环带";
		_overworldLayout = _openWorld.GetCityOverworldLayout(curCityId);

		var (citySnaps, transitList, allCityTransitList) = BuildMultiCityOverworldSnapshotsLocked(
			curDist, curCityId, visitedSet, incidents);

		// 3. Present NPCs & Traveling Companions
		var partyStates = _state.Npcs
			.Where(static n => n.IsFollowingPlayer)
			.OrderBy(static n => n.CompanionOrder)
			.ToList();
		string? leadId = partyStates.Count > 0 ? partyStates[0].Id : null;

		TargetNpcSnapshot ToTargetSnap(RpgNpcState n)
		{
			int npcIdx = _state.Npcs.IndexOf(n);
			int numericId = n.LinkedCardCode > 0 ? n.LinkedCardCode : (1001 + Math.Max(0, npcIdx));
			string shortName = n.Name.Split('·')[^1].Trim();
			string mono = shortName.Length > 0 ? shortName[..1] : "星";
			float favRatio = Math.Clamp(n.Favorability / 600f, 0f, 1f);
			int favPct = Math.Clamp((int)MathF.Round(favRatio * 100f), 0, 100);
			string moodIcon = n.Mood >= 78f ? "sparkles" : (n.Mood >= 48f ? "heart" : "clock");
			RpgRoomDef? rm = _roomsById.GetValueOrDefault(n.CurrentRoomId);
			RpgDistrictDef? nDist = rm is not null ? _districtsById.GetValueOrDefault(rm.DistrictId) : null;
			string nCityId = nDist?.CityId ?? "city_starlight";
			string nCityName = _openWorld.FindCity(nCityId)?.Name ?? "星辉主城";
			EraCharaDef? eraCh = _openWorld.FindCharacter(n.Id);
			string effectiveAccent = !string.IsNullOrWhiteSpace(n.CustomDialogColorHex) ? n.CustomDialogColorHex : n.AccentHex;
			string speechStyle = !string.IsNullOrWhiteSpace(n.SpeechStyleKey)
				? n.SpeechStyleKey
				: ResolveDefaultSpeechStyleLabel(n.PersonalityArchetype);
			IReadOnlyList<string> rawTalents = eraCh?.Talents is { Count: > 0 }
				? eraCh.Talents
				: [n.IsCardSpirit ? "卡灵具现" : "星辉决斗者", FormatFavorRank(n.Favorability)];
			string deckDisp = eraCh is { PreferredDeckName.Length: > 0 } ? eraCh.PreferredDeckName : FormatDeckDisplayName(n.PreferredDeckId);
			string outfitDisp = eraCh?.OutfitLabel ?? "日常常服";
			int duelRating = 2800 + Math.Min(3200, n.DuelsFought * 140 + (n.Favorability / 2) + (n.IsCardSpirit ? 600 : 200));
			double heightCm = ComputeDeterministicHeightCm(n.Id, n.Gender, n.IsCardSpirit);
			int maxSta = n.IsCardSpirit ? 1800 : 2000;
			int curSta = Math.Clamp((int)MathF.Round(maxSta * Math.Clamp(n.Rest / 100f, 0.25f, 1f)), 200, maxSta);
			int maxEne = n.IsCardSpirit ? 1600 : 1800;
			int curEne = Math.Clamp((int)MathF.Round(maxEne * Math.Clamp((n.Mood * 0.65f + n.Rest * 0.35f) / 100f, 0.25f, 1f)), 200, maxEne);
			int storyDone = ComputeStoryStageCompleted(n);

			return new TargetNpcSnapshot(
				Id: n.Id,
				Name: n.Name,
				ShortName: shortName,
				Monogram: mono,
				Title: n.Title,
				GenderLabel: FormatGenderLabel(n.Gender),
				AvatarKey: n.AvatarKey,
				AccentHex: effectiveAccent,
				PreferredDeckId: n.PreferredDeckId,
				PreferredDeckName: deckDisp,
				RoomId: n.CurrentRoomId,
				RoomName: rm?.Name ?? "",
				Favorability: n.Favorability,
				FavorabilityRatio: favRatio,
				FavorabilityPercent: favPct,
				FavorRank: FormatFavorRank(n.Favorability),
				Mood: (int)MathF.Round(n.Mood),
				MoodIconKey: moodIcon,
				StatusText: n.ThoughtTag,
				DuelsFought: n.DuelsFought,
				IsSelected: !_state.IsGroupInteractionMode && selectedTarget?.Id == n.Id,
				IsFollowing: n.IsFollowingPlayer,
				CompanionOrder: n.CompanionOrder,
				IsLeadPartner: leadId == n.Id,
				IsCardSpirit: n.IsCardSpirit,
				IsUnlocked: n.IsUnlocked,
				IsFavorite: n.IsFavorite,
				AssignedToShop: n.AssignedToShop,
				OutfitTag: string.IsNullOrWhiteSpace(n.OutfitTag) ? "BODY" : n.OutfitTag,
				LinkedCardCode: n.LinkedCardCode,
				CityId: nCityId,
				CityName: nCityName,
				DistrictName: nDist?.Name ?? "",
				Personality: eraCh?.Personality ?? n.PersonalityArchetype,
				Bio: eraCh?.Bio ?? $"{n.Title}，常活动于{nCityName}的决斗者。",
				Talents: rawTalents,
				OutfitLabel: outfitDisp,
				KojoScript: eraCh?.KojoScript ?? "",
				UnlockHint: eraCh?.UnlockHint ?? n.ThoughtTag,
				NumericId: numericId,
				FavoriteSlot: n.FavoriteSlot,
				DuelRating: duelRating,
				HeightCm: heightCm,
				Origin: n.IsCardSpirit ? $"{nCityName} · 原创星辉卡灵" : $"{nCityName} · {nDist?.Name ?? "决斗街区"}",
				Stamina: curSta,
				MaxStamina: maxSta,
				Energy: curEne,
				MaxEnergy: maxEne,
				SpeechStyleKey: speechStyle,
				CustomDialogColorHex: n.CustomDialogColorHex ?? "",
				StoryStageCompleted: storyDone,
				StoryStageTotal: 4,
				OutfitTags: BuildOutfitTags(n, outfitDisp),
				TraitGroups: BuildTraitGroups(n, rawTalents, speechStyle, nCityName),
				Abilities: BuildAbilityMatrix(n),
				Specialties: BuildSpecialties(n),
				SecretNotes: BuildSecretNotes(n, deckDisp, nCityName));
		}

		var presentSnaps = _state.Npcs
			.Where(n => n.IsUnlocked && string.Equals(n.CurrentRoomId, curRoom.Id, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.Select(ToTargetSnap)
			.ToList();
		var partySnaps = partyStates.Select(ToTargetSnap).ToList();
		var spiritSnaps = _state.Npcs
			.Where(static n => n.IsCardSpirit)
			.OrderByDescending(static n => n.IsUnlocked)
			.ThenByDescending(static n => n.IsFavorite)
			.Select(ToTargetSnap)
			.ToList();
		var allRosterSnaps = _state.Npcs
			.Where(static n => n.IsUnlocked)
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenByDescending(static n => n.AssignedToShop)
			.ThenByDescending(static n => n.Favorability)
			.Select(ToTargetSnap)
			.ToList();
		int unlockedSpirits = spiritSnaps.Count(static s => s.IsUnlocked);
		int shopStaffCnt = _cardShop.AssignedStaffCount;
		TargetNpcSnapshot? focusedSnap = selectedTarget is not null ? ToTargetSnap(selectedTarget) : null;
		TargetNpcSnapshot? leadSnap = partySnaps.Count > 0 ? partySnaps[0] : null;

		// 4. Era Categorized 12-Button Command Matrix (5 Tabs × 12 Real Commands) + Radial Quick Wheel
		bool hasTarget = focusedSnap is not null;
		bool hasRoomDuelInc = incidents.Any(i => i.IsInCurrentRoom && i.RequiresDuel);
		bool hasAnyInc = incidents.Count > 0;
		bool canTalk = _state.IsGroupInteractionMode ? presentSnaps.Count >= 2 : hasTarget;
		bool can2v2 = partySnaps.Count > 0 || hasTarget;
		bool targetFollowing = focusedSnap is { IsFollowing: true };
		bool hasRoomSpirit = presentSnaps.Any(static n => n.IsCardSpirit);

		var c100 = new CommandButtonSnapshot(100, "100", "talk",
			_state.IsGroupInteractionMode ? "全员畅谈" : "日常对话",
			_state.IsGroupInteractionMode ? $"同室 {presentSnaps.Count} 人" : (hasTarget ? $"与 {focusedSnap!.ShortName} 聊" : "同室无人"),
			_state.IsGroupInteractionMode ? "users" : "scroll-text",
			canTalk, false, "#38E1FF", true);
		var c101 = new CommandButtonSnapshot(101, "101", "duel_1v1",
			"1v1 决斗",
			hasTarget ? $"挑战 {focusedSnap!.ShortName}" : (hasRoomDuelInc ? "迎战事件" : "需决斗对手"),
			"swords", hasTarget || hasRoomDuelInc, true, "#E6C682", true);
		var c102 = new CommandButtonSnapshot(102, "102", "duel_2v2",
			"2v2 双打",
			leadSnap is not null ? $"搭档 {leadSnap.ShortName}" : (hasTarget ? $"邀 {focusedSnap!.ShortName}" : "需同行搭档"),
			"shield", can2v2, true, "#E6C682", true);
		var c103 = new CommandButtonSnapshot(103, "103", "companion",
			targetFollowing ? "暂别同行" : "邀请同行",
			hasTarget ? $"队伍 {partySnaps.Count}/{MaxPartySize}" : "同室无人",
			"user-round", hasTarget, false, "#4ADEB8", true);
		var c104 = new CommandButtonSnapshot(104, "104", "gift",
			"赠送卡包",
			_state.IsGroupInteractionMode ? $"全员 {60 * Math.Max(1, presentSnaps.Count)}DP" : "60 DP · 好感++",
			"gem", _state.IsGroupInteractionMode ? presentSnaps.Count > 0 : hasTarget, false, "#E68BB8", false);
		var c200 = new CommandButtonSnapshot(200, "200", "transit",
			"肉鸽大地图", $"{curCityName} · {curDist.Name}", "compass", true, false, "#38E1FF", true);
		var c201 = new CommandButtonSnapshot(201, "201", "explore",
			"搜寻探索", "-12 体力 · 奇遇", "search", _state.Stamina >= 12, false, "#4ADEB8", true);
		var c202 = new CommandButtonSnapshot(202, "202", "rest",
			"休整调牌", "恢复体力/气力", "sparkles", true, false, "#38E1FF", true);
		var c203 = new CommandButtonSnapshot(203, "203", "card_shop",
			"经营卡店", shopCustomerCount > 0 ? $"待客 {shopCustomerCount} 人" : "旗舰卡店柜台", "crown", true, false, "#E6C682", true);
		var c204 = new CommandButtonSnapshot(204, "204", "sleep",
			"就寝次日", "体力全满 · 存档", "home", true, false, "#E68BB8", true);
		var c300 = new CommandButtonSnapshot(300, "300", "deck_editor",
			"卡组构筑", "编辑主战卡组", "layers", true, false, "#7BE8FF", false);
		var c400 = new CommandButtonSnapshot(400, "400", "character_info",
			"角色情报", $"档案 · 同行 {partySnaps.Count}", "book-open", true, false, "#C4B5FD", true);
		var c450 = new CommandButtonSnapshot(450, "450", "spirit_chamber",
			"卡灵召唤", $"已唤醒 {unlockedSpirits}/{spiritSnaps.Count}", "sparkles", true, false, "#FBBF24", false);
		var c500 = new CommandButtonSnapshot(500, "500", "dungeon_tower",
			"迷宫高塔", "10层肉鸽爬塔", "swords", true, true, "#FB7185", false);

		// Tab 0: 常用 (3×5 = 15 actions: core 13 + 2 EraScript commands merged below!)
		var catAll = new List<CommandButtonSnapshot>(15)
		{
			c100, c101, c102, c103, c104, c200,
			c201, c202, c203, c204, c300, c400, c450, c500,
		};

		// Tab 1: 日常互动
		var catSocial = new List<CommandButtonSnapshot>(15)
		{
			c100,
			c103,
			c104,
			new(105, "105", "cafe_chat", "咖啡闲聊", hasTarget ? "+14好感 · +16气" : "需同室角色", "heart", hasTarget, false, "#F472B6", false),
			new(106, "106", "exchange_notes", "交换卡谱", hasTarget ? "-6体 · +16好感" : "需同室角色", "book-open", hasTarget && _state.Stamina >= 6, false, "#38E1FF", false),
			new(107, "107", "deck_talk", "构筑探讨", hasTarget ? "+12好感 · +10气" : "需同室角色", "layers", hasTarget, false, "#60A5FA", false),
			new(108, "108", "luxury_gift", "星辉礼盒", hasTarget ? "180DP · +42好感" : "需同室角色", "gem", hasTarget && coins >= 180, false, "#FBBF24", false),
			new(109, "109", "cycle_outfit", "切换服装", hasTarget ? "更换立绘差分" : "需同室角色", "sparkles", hasTarget, false, "#C084FC", false),
			new(110, "110", "set_lead", "设为主搭档", hasTarget ? "2v2 首选搭档" : "需同室角色", "star", hasTarget, false, "#E6C682", false),
			new(111, "111", "dismiss_party", "解散队伍", partySnaps.Count > 0 ? $"暂别 {partySnaps.Count} 人" : "当前无同行", "users", partySnaps.Count > 0, false, "#94A3B8", false),
			new(112, "112", "toggle_group", _state.IsGroupInteractionMode ? "全员 · 开" : "全员互动", "切换群聊模式", "users", true, false, "#4ADEB8", false),
			c400,
			c450,
		};

		// Tab 2: 决斗竞技
		var catDuel = new List<CommandButtonSnapshot>(15)
		{
			c101,
			c102,
			new(120, "120", "duel_friendly", "切磋约战", hasTarget ? "零风险 · 好感+" : "需同室对手", "swords", hasTarget, true, "#38E1FF", false),
			new(121, "121", "duel_dp_wager", "筹码赌斗", hasTarget ? "2x DP 高额赏金" : "需同室对手", "gem", hasTarget, true, "#FBBF24", false),
			new(122, "122", "duel_card_ante", "卡牌赌约", hasTarget ? "胜夺 UR 闪卡" : "需同室对手", "sparkles", hasTarget, true, "#C084FC", false),
			new(123, "123", "duel_honor", "荣耀赌斗", hasTarget ? "口碑与战意飙升" : "需同室对手", "crown", hasTarget, true, "#FB7185", false),
			c500,
			c300,
			new(124, "124", "solo_drill", "牌技特训", "-14体 · +5口碑", "zap", _state.Stamina >= 14, false, "#4ADEB8", false),
			new(125, "125", "watch_duel", "观摩牌局", "+18气力 · +30DP", "search", true, false, "#60A5FA", false),
			new(126, "126", "tune_hand", "整理卡盒", "+14气力 · +10心", "layers", true, false, "#7BE8FF", false),
			new(127, "127", "tackle_incident", "迎战电报", hasAnyInc ? $"直奔处理 ({incidents.Count})" : "暂无活跃电报", "triangle-alert", hasAnyInc, true, "#F26D7D", false),
			c202,
		};

		// Tab 3: 探索移动
		var catExplore = new List<CommandButtonSnapshot>(15)
		{
			c200,
			c201,
			c202,
			c204,
			new(210, "210", "go_city", "星辉城区", curDist.Id == "dist_starlight_city" ? "当前所在" : "直达决斗大厅", "compass", curDist.Id != "dist_starlight_city", false, "#38BDF8", false),
			new(211, "211", "go_shop", "自家卡店", curDist.Id == "dist_home_shop" ? "当前所在" : "旗舰店/卧室", "home", curDist.Id != "dist_home_shop", false, "#FBBF24", false),
			new(212, "212", "go_academy", "决斗学院", curDist.Id == "dist_academy" ? "当前所在" : "露天球场切磋", "star", curDist.Id != "dist_academy", false, "#60A5FA", false),
			new(213, "213", "go_commercial", "商业大道", curDist.Id == "dist_commercial" ? "当前所在" : "精品馆/咖啡厅", "gem", curDist.Id != "dist_commercial", false, "#C084FC", false),
			new(214, "214", "go_waterfront", "樱溪公园", curDist.Id == "dist_waterfront" ? "当前所在" : "玻璃天桥漫步", "heart", curDist.Id != "dist_waterfront", false, "#34D399", false),
			new(215, "215", "go_amphitheater", "星轨剧场", curDist.Id == "dist_amphitheater" ? "当前所在" : "锦标赛主舞台", "crown", curDist.Id != "dist_amphitheater", false, "#FB7185", false),
			new(216, "216", "hunt_pack", "寻隐藏卡包", "-16体 · 必获DP", "search", _state.Stamina >= 16, false, "#2DD4BF", false),
			new(217, "217", "gather_intel", "打听情报", "探明本区全图", "scroll-text", true, false, "#818CF8", false),
			c203,
		};

		// Tab 4: 卡店与卡灵
		var catManage = new List<CommandButtonSnapshot>(15)
		{
			c203,
			c450,
			new(451, "451", "batch_spirits", "一键召收藏", $"召唤收藏卡灵 ({unlockedSpirits})", "sparkles", unlockedSpirits > 0, false, "#38E1FF", false),
			new(452, "452", "toggle_staff", focusedSnap is { AssignedToShop: true } ? "撤回店员" : "派驻店员", hasTarget ? $"在岗 {shopStaffCnt} 人" : "需选中角色", "crown", hasTarget, false, "#FBBF24", false),
			new(453, "453", "dismiss_spirits", "收回同室灵", hasRoomSpirit ? "归还卡片之中" : "同室无卡灵", "x", hasRoomSpirit, false, "#94A3B8", false),
			new(454, "454", "inspect_shop", "货架巡检", $"+{55 + shopStaffCnt * 35}DP · +4口碑", "gem", true, false, "#E6C682", false),
			new(455, "455", "promote_shop", "街头宣传", "-12体 · +9口碑", "zap", _state.Stamina >= 12, false, "#4ADEB8", false),
			new(456, "456", "foil_showcase", "闪卡布展", "+60DP · +6口碑", "star", true, false, "#C084FC", false),
			new(457, "457", "cycle_storyteller", "切换司书", stShort, "book-open", true, false, "#60A5FA", false),
			new(458, "458", "push_incident", "接收电报", "触发新街区事件", "triangle-alert", true, false, "#FB7185", false),
			new(459, "459", "save_load", "多槽存档", "一般/自动区域", "save", true, false, "#38E1FF", false),
			new(460, "460", "toggle_mode", "切换模式", "剧场 / 书卷 / 经典", "layers", true, false, "#F472B6", false),
			c300,
		};

		var commandCategories = new List<CommandCategorySnapshot>(6)
		{
			new("all", "常用行动", "star", "#FBBF24", catAll),
			new("social", "日常互动", "heart", "#F472B6", catSocial),
			new("duel", "决斗竞技", "swords", "#E6C682", catDuel),
			new("explore", "探索移动", "compass", "#38E1FF", catExplore),
			new("manage", "卡店与卡灵", "crown", "#C084FC", catManage),
		};

		// Merge external EraScript data/actions/*.erc & dynamic World.register_command(...) buttons (up to 15 per tab = 3×5 grid!)
		MergeEraScriptCommandCategoriesLocked(commandCategories, hasTarget, curRoom.HasCardShopCounter, curRoom.CanSleepHere, coins);
		catAll = commandCategories[0].Commands.ToList();

		var radialCommands = new List<CommandButtonSnapshot>(8)
		{
			c100, c101, c102, c201, c202, c203, c204, c400,
		};

		var logs = _state.RecentFeed
			.Select(static f => new ExplorationLogEntrySnapshot(
				f.Seq, f.Kind, f.Timestamp, f.SpeakerId, f.SpeakerName, f.AccentHex, f.Favorability, f.Text, f.HighlightQuote, f.TagLabel))
			.ToList();

		int weatherIdx = Math.Clamp(_state.WeatherIndex, 0, s_weathers.Length - 1);
		float dayRatio = Math.Clamp((_state.MinuteOfDay % (24 * 60)) / (24f * 60f), 0f, 1f);

		return new ExplorationUiSnapshot(
			Revision: _snapshotRevision,
			Day: _state.Day,
			Weekday: GetWeekdayLabel(),
			ClockText: FormatClock(),
			TimeSlotLabel: GetTimeSlotLabel(),
			DayCycleRatio: dayRatio,
			WeatherLabel: s_weathers[weatherIdx],
			WeatherIconKey: s_weatherIconKeys[weatherIdx],
			IsNight: _state.MinuteOfDay >= 21 * 60 || _state.MinuteOfDay < 6 * 60,
			PlayerName: CurrentPlayerProfile.Name,
			PlayerGenderLabel: FormatGenderLabel(CurrentPlayerProfile.Gender),
			Stamina: _state.Stamina,
			MaxStamina: _state.MaxStamina,
			Spirit: _state.Spirit,
			MaxSpirit: _state.MaxSpirit,
			Mood: _state.Mood,
			DpCoins: coins,
			Reputation: rep,
			ShopIsOpen: isShopOpen,
			ShopCustomerCount: shopCustomerCount,
			DuelsWon: _state.TotalDuelsWon,
			DuelsPlayed: _state.TotalDuelsPlayed,
			DistrictId: curDist.Id,
			DistrictName: curDist.Name,
			DistrictSubtitle: curDist.Subtitle,
			DistrictAccentHex: curDist.AccentHex,
			RoomId: curRoom.Id,
			RoomName: curRoom.Name,
			RoomDescription: curRoom.Description,
			GridX: curRoom.GridX,
			GridY: curRoom.GridY,
			CanSleepHere: curRoom.CanSleepHere,
			HasShopHere: curRoom.HasCardShopCounter,
			IsGroupInteractionMode: _state.IsGroupInteractionMode,
			SelectedTargetId: selectedTarget?.Id ?? "",
			PartyCount: partySnaps.Count,
			MaxPartySize: MaxPartySize,
			StorytellerId: stId,
			StorytellerName: stName,
			StorytellerShortLabel: stShort,
			ResonanceBuffSeconds: resSec,
			FocusedTarget: focusedSnap,
			LeadCompanion: leadSnap,
			PresentNpcs: presentSnaps,
			PartyCompanions: partySnaps,
			Commands: catAll,
			RadialCommands: radialCommands,
			MinimapCells: cells,
			TransitDistricts: transitList,
			NarrativeLogs: logs,
			Incidents: incidents,
			LastStatusMessage: _lastStatusMessage,
			SpiritRoster: spiritSnaps,
			AllRosterNpcs: allRosterSnaps,
			UnlockedSpiritCount: unlockedSpirits,
			TotalSpiritCount: spiritSnaps.Count,
			ShopStaffCount: shopStaffCnt,
			CommandCategories: commandCategories,
			OverworldSeed: _overworldLayout.Seed,
			CurrentCityId: curCityId,
			CurrentCityName: curCityName,
			CurrentCityRegion: curCityRegion,
			Cities: citySnaps,
			AllCityTransitDistricts: allCityTransitList,
			ActiveDeckName: _activeDeckNameProvider?.Invoke() ?? "Ego · 自我共鸣构筑",
			DuelistRankTitle: ComputeDuelistRankTitleLocked(rep),
			PlayerTalents: BuildPlayerTalentsLocked(unlockedSpirits, rep),
			VisitedRoomCount: visitedSet.Count,
			TotalRoomCount: Math.Max(1, _dynamicRooms.Count),
			PlayerKeyItems: BuildPlayerKeyItemsLocked(unlockedSpirits, _cardShop.GetSnapshot()),
			PlayerOutfitTags: BuildPlayerOutfitTagsLocked(curRoom.Id, _state.Day));
	}

	private static IReadOnlyList<string> BuildPlayerKeyItemsLocked(int unlockedSpirits, IReadOnlyDictionary<string, object?> shopSnap)
	{
		var items = new List<string>(6)
		{
			"星辉决斗盘（原创）",
			"星轨个人终端",
			"卡店特许经营证",
		};
		if (unlockedSpirits > 0)
			items.Add($"卡灵共鸣晶石 ×{unlockedSpirits}");
		if (shopSnap.TryGetValue("shop_level", out object? lvlObj) && Convert.ToInt32(lvlObj) >= 2)
			items.Add("星辉旗舰商徽");
		items.Add("跨城磁浮通票");
		return items;
	}

	private static IReadOnlyList<string> BuildPlayerOutfitTagsLocked(string roomId, int day)
	{
		if (roomId.Contains("bedroom", StringComparison.OrdinalIgnoreCase))
			return ["星辉居家服", "休闲拖鞋", "腕式卡组盒"];
		return day % 2 == 0
			? ["星辉决斗风衣", "战术手套", "卡盒腰包", "星轨护目镜"]
			: ["都市休闲夹克", "决斗者衬衫", "星辉长裤", "卡组收纳扣"];
	}

	private static string ResolveDefaultSpeechStyleLabel(string archetype) => (archetype ?? "").Trim().ToLowerInvariant() switch
	{
		"energetic" => "元气轻盈",
		"calm" or "mentor" => "沉稳知性",
		"cool" or "rival" => "冷酷犀利",
		"shy" or "gentle" => "温柔内敛",
		"playful" or "teasing" => "俏皮灵动",
		"noble" or "proud" => "端庄高傲",
		_ => "坦率自然",
	};

	private static double ComputeDeterministicHeightCm(string id, EraGender gender, bool isSpirit)
	{
		int h = 0;
		foreach (char ch in id ?? "")
			h = unchecked(h * 31 + ch);
		int span = Math.Abs(h) % 18;
		double baseH = gender switch
		{
			EraGender.Male => 170.0,
			EraGender.Female => 155.0,
			EraGender.Futanari => 162.0,
			_ => isSpirit ? 156.0 : 164.0,
		};
		return Math.Round(baseH + span + (Math.Abs(h / 19) % 10) * 0.1, 1);
	}

	private static int ComputeStoryStageCompleted(RpgNpcState n)
	{
		int stages = 0;
		if (n.Favorability >= 40 || n.TalkStage >= 1) stages++;
		if (n.Favorability >= 160 || n.DuelsFought >= 1) stages++;
		if (n.Favorability >= 320 || n.IsFollowingPlayer) stages++;
		if (n.Favorability >= 520) stages++;
		return stages;
	}

	private static IReadOnlyList<string> BuildOutfitTags(RpgNpcState n, string outfitLabel)
	{
		if (n.AssignedToShop)
			return [outfitLabel, "星辉店员围裙", "店务胸牌", "随身卡盒"];
		if (n.IsCardSpirit)
			return [outfitLabel, "卡灵辉光披肩", "星光丝带", "投影腕环"];
		return [outfitLabel, "决斗者披风", "战术卡组盒", "星辉鞋靴"];
	}

	private static IReadOnlyList<NpcTraitGroupSnapshot> BuildTraitGroups(
		RpgNpcState n,
		IReadOnlyList<string> rawTalents,
		string speechStyle,
		string cityName)
	{
		var identityTags = new List<string>(4)
		{
			n.IsCardSpirit ? "卡片精灵" : "决斗者",
			FormatGenderLabel(n.Gender),
			cityName,
		};
		if (n.LinkedCardCode > 0)
			identityTags.Add($"王牌 #{n.LinkedCardCode}");

		var mindTags = new List<string>(5) { speechStyle };
		if (n.Mood >= 75) mindTags.Add("阳光开朗");
		else if (n.Mood >= 50) mindTags.Add("沉稳冷静");
		else mindTags.Add("若有所思");
		if (n.DuelDrive >= 60) mindTags.Add("决斗热忱");
		if (n.ShopCuriosity >= 50) mindTags.Add("好奇心旺");

		var bondTags = new List<string>(4) { FormatFavorRank(n.Favorability) };
		if (n.IsFollowingPlayer) bondTags.Add("同行搭档");
		if (n.AssignedToShop) bondTags.Add("卡店驻守");
		if (n.FavoriteSlot > 0) bondTags.Add($"喜爱{n.FavoriteSlot}号");
		else if (n.IsFavorite) bondTags.Add("特别收藏");

		var skillTags = new List<string>(rawTalents.Take(6));
		if (n.DuelsFought >= 3) skillTags.Add("身经百战");

		return
		[
			new("属性与身份", "#38E1FF", identityTags),
			new("精神与性格", "#C084FC", mindTags),
			new("羁绊与定位", "#F472B6", bondTags),
			new("专长与素質", "#FBBF24", skillTags),
		];
	}

	private static NpcAbilityRatingSnapshot MakeAbility(string key, string label, int level)
	{
		int lv = Math.Clamp(level, 0, 9);
		var grade = ErcCharacterSchemaCatalog.EvaluateAbilityGrade(lv);
		return new NpcAbilityRatingSnapshot(key, label, lv, grade.Rank, grade.ColorHex);
	}

	private static IReadOnlyList<NpcAbilityRatingSnapshot> BuildAbilityMatrix(RpgNpcState n)
	{
		int favTier = Math.Clamp(n.Favorability / 80, 0, 7);
		int duelTier = Math.Clamp(1 + n.DuelsFought + (int)(n.DuelDrive / 25f), 0, 9);
		int shopTier = Math.Clamp((n.AssignedToShop ? 3 : 1) + (int)(n.ShopCuriosity / 28f), 0, 9);
		int moodBonus = n.Mood >= 80 ? 1 : 0;
		int spiritBonus = n.IsCardSpirit ? 2 : 0;

		return
		[
			MakeAbility("duel_skill", "决斗技巧", duelTier),
			MakeAbility("chain_read", "连锁洞察", Math.Min(9, duelTier + (n.DuelsFought > 0 ? 1 : 0))),
			MakeAbility("deck_craft", "构筑素养", Math.Min(9, 2 + favTier / 2 + (n.IsCardSpirit ? 1 : 0))),
			MakeAbility("intimacy", "亲密信赖", Math.Min(9, favTier + moodBonus)),
			MakeAbility("synergy", "双打默契", Math.Min(9, favTier + (n.IsFollowingPlayer ? 2 : 0))),
			MakeAbility("speech", "表达话术", Math.Min(9, 1 + (n.TalkStage / 2) + favTier / 2)),
			MakeAbility("knowledge", "教养学识", Math.Min(9, 2 + spiritBonus + favTier / 3)),
			MakeAbility("shop_ops", "店务经营", shopTier),
			MakeAbility("explore", "街区洞察", Math.Min(9, 1 + (int)(n.Rest / 25f) + favTier / 3)),
			MakeAbility("endurance", "体能耐力", Math.Min(9, 2 + (int)(n.Rest / 22f))),
			MakeAbility("hospitality", "茶艺招待", Math.Min(9, 1 + shopTier / 2 + moodBonus)),
			MakeAbility("resonance", "灵魂共鸣", Math.Min(9, spiritBonus + favTier + (n.IsFavorite ? 1 : 0))),
		];
	}

	private static IReadOnlyList<NpcAbilityRatingSnapshot> BuildSpecialties(RpgNpcState n)
	{
		int favTier = Math.Clamp(n.Favorability / 100, 0, 6);
		return
		[
			MakeAbility("sp_deck", "构筑", Math.Min(9, 2 + n.DuelsFought / 2 + favTier / 2)),
			MakeAbility("sp_tag", "双打", Math.Min(9, 1 + favTier + (n.IsFollowingPlayer ? 2 : 0))),
			MakeAbility("sp_shop", "迎客", Math.Min(9, (n.AssignedToShop ? 4 : 1) + favTier / 2)),
			MakeAbility("sp_intel", "情报", Math.Min(9, 1 + n.TalkStage / 2 + favTier / 2)),
			MakeAbility("sp_scout", "探索", Math.Min(9, 2 + (int)(n.Rest / 30f))),
			MakeAbility("sp_bond", "共鸣", Math.Min(9, (n.IsCardSpirit ? 3 : 1) + favTier)),
		];
	}

	private static IReadOnlyList<NpcSecretNoteSnapshot> BuildSecretNotes(RpgNpcState n, string deckName, string cityName)
	{
		return
		[
			new(
				Title: "初阶档案 · 日常习惯与偏好",
				RequiredFavor: 80,
				Unlocked: n.Favorability >= 80,
				Text: $"偏爱使用「{deckName}」，空闲时常在{cityName}的决斗角复盘起手概率与连锁时点。"),
			new(
				Title: "深阶档案 · 羁绊心声",
				RequiredFavor: 240,
				Unlocked: n.Favorability >= 240,
				Text: $"对你已产生深度信赖；在 2v2 双打中会主动为你保留关键手坑与反击资源，并愿意常驻你的卡店帮忙。"),
			new(
				Title: "终阶档案 · 灵魂共鸣誓约",
				RequiredFavor: 480,
				Unlocked: n.Favorability >= 480,
				Text: $"与你的决斗频率完全同步——无论前往哪座都市，都会第一时间响应你的召唤与切磋邀约。"),
		];
	}

	private static string FormatDeckDisplayName(string deckId) => deckId switch
	{
		"builtin:ego_resonance" => "Ego · 自我共鸣",
		"builtin:vanguard_leon" => "星辉先锋快攻",
		"builtin:starlight_aria" => "星光魔导均衡",
		_ => string.IsNullOrWhiteSpace(deckId) ? "自由构筑" : deckId,
	};
}
