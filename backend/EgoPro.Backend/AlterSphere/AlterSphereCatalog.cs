using EgoPro.Backend.Content;

namespace EgoPro.Backend.AlterSphere;

/// <summary>
/// EgoAlterSphere 强类型场地地块、6+ 组跨场地相邻反应与角色地形吸引注册表（纯 C#，零 JSON 配置文件）。
/// <para>
/// 支持由外部 EraScript <c>data/altersphere/*.erc</c> 与启用 Mod 的 <c>mods/&lt;id&gt;/data/altersphere/*.erc</c>
/// 以及 <c>[EraModule("AlterSphere")]</c> 动态注册与热重载覆写；本体严格遵循 <c>AGENTS.md</c> §3 版权合规红线，
/// 以 100% 原创 EgoAlterSphere 命名与规范化语义标签表达 6 组核心场地反应法则。
/// </para>
/// </summary>
public sealed class AlterSphereCatalog
{
	// Canonical built-in tile IDs (original EgoAlterSphere domain archetypes)
	public const string TileGraveSealValley = "tile_grave_seal_valley";
	public const string TileUndeadDomain = "tile_undead_domain";
	public const string TileFusionGate = "tile_fusion_gate";
	public const string TileVerdantGrove = "tile_verdant_grove";
	public const string TileAzureOcean = "tile_azure_ocean";
	public const string TileSunkenMetropolis = "tile_sunken_metropolis";
	public const string TileLightSanctum = "tile_light_sanctum";
	public const string TileDarkCorridor = "tile_dark_corridor";
	public const string TileSkySanctuary = "tile_sky_sanctuary";
	public const string TileSolarForge = "tile_solar_forge";
	public const string TileAstralObservatory = "tile_astral_observatory";
	public const string TileStarlightPlaza = "tile_starlight_plaza";

	// Canonical built-in 6 cross-field reaction IDs
	public const string ReactionGraveyardCollapse = "rx_graveyard_collapse";
	public const string ReactionNetherCrucible = "rx_nether_crucible";
	public const string ReactionTwilightThreshold = "rx_twilight_threshold";
	public const string ReactionAbyssalTrench = "rx_abyssal_trench";
	public const string ReactionStormEye = "rx_storm_eye";
	public const string ReactionFusionSanctum = "rx_fusion_sanctum";

	private readonly Dictionary<string, AlterSphereTileDef> _tiles = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, AlterSphereReactionDef> _reactions = new(StringComparer.OrdinalIgnoreCase);
	private readonly Dictionary<string, AlterSphereCharacterAttractionDef> _attractions = new(StringComparer.OrdinalIgnoreCase);

	public IReadOnlyDictionary<string, AlterSphereTileDef> Tiles => _tiles;
	public IReadOnlyDictionary<string, AlterSphereReactionDef> Reactions => _reactions;
	public IReadOnlyDictionary<string, AlterSphereCharacterAttractionDef> Attractions => _attractions;

	public AlterSphereCatalog(EraGameContentSnapshot? content = null)
	{
		RegisterBuiltInDefaults();
		if (content is not null)
			MergeFromContent(content);
	}

	public bool TryGetTile(string tileDefId, out AlterSphereTileDef? def) =>
		_tiles.TryGetValue(tileDefId ?? "", out def);

	public IReadOnlyList<AlterSphereTileDef> GetOrderedTiles() =>
		_tiles.Values.OrderBy(static t => t.Attribute).ThenBy(static t => t.Id, StringComparer.Ordinal).ToList();

	public IReadOnlyList<AlterSphereReactionDef> GetOrderedReactions() =>
		_reactions.Values
			.OrderByDescending(static r => r.Priority)
			.ThenBy(static r => r.Id, StringComparer.Ordinal)
			.ToList();

	public IReadOnlyList<AlterSphereCharacterAttractionDef> GetAllAttractions() =>
		_attractions.Values
			.OrderBy(static a => a.IsGuestOrMod ? 1 : 0)
			.ThenBy(static a => a.CharacterId, StringComparer.Ordinal)
			.ToList();

	public void RegisterTile(AlterSphereTileDef def)
	{
		if (string.IsNullOrWhiteSpace(def.Id))
			return;
		_tiles[def.Id.Trim()] = def;
	}

	public void RegisterReaction(AlterSphereReactionDef def)
	{
		if (string.IsNullOrWhiteSpace(def.Id))
			return;
		_reactions[def.Id.Trim()] = def;
	}

	public void RegisterCharacterAttraction(AlterSphereCharacterAttractionDef def)
	{
		if (string.IsNullOrWhiteSpace(def.CharacterId))
			return;
		_attractions[def.CharacterId.Trim()] = def;
	}

	public void ResetAndMergeContent(EraGameContentSnapshot? content)
	{
		_tiles.Clear();
		_reactions.Clear();
		_attractions.Clear();
		RegisterBuiltInDefaults();
		if (content is not null)
			MergeFromContent(content);
	}

	public void MergeFromContent(EraGameContentSnapshot content)
	{
		// 1. Merge external EraScript field_tile definitions (.erc)
		foreach (EraFieldTileDef ft in content.FieldTiles)
		{
			if (string.IsNullOrWhiteSpace(ft.Id))
				continue;

			var slots = ft.PreferredTimeSlots.Count > 0
				? ft.PreferredTimeSlots.Select(AlterSphereFormatters.ParseTimeSlot).Distinct().ToList()
				: new List<AlterSphereTimeSlot> { AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon };

			RegisterTile(new AlterSphereTileDef(
				Id: ft.Id,
				Name: ft.Name,
				Subtitle: ft.Subtitle,
				Attribute: AlterSphereFormatters.ParseAttribute(ft.AttributeKey),
				FacilityKind: AlterSphereFormatters.ParseFacilityKind(ft.FacilityKindKey),
				AccentHex: string.IsNullOrWhiteSpace(ft.AccentHex) ? "#38E1FF" : ft.AccentHex,
				IconKey: string.IsNullOrWhiteSpace(ft.IconKey) ? "map" : ft.IconKey,
				Tags: ft.Tags.Where(static t => !string.IsNullOrWhiteSpace(t)).Select(static t => t.Trim().ToLowerInvariant()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
				BaseDpYield: Math.Max(0, ft.BaseDpYield),
				BaseRepYield: Math.Max(0, ft.BaseRepYield),
				BaseProsperity: Math.Max(1, ft.BaseProsperity),
				HazardLevel: Math.Clamp(ft.HazardLevel, 0, 5),
				DuelFieldHookId: ft.DuelFieldHookId,
				DuelFieldSummary: ft.DuelFieldSummary,
				AttractedCharacterIds: ft.AttractedCharacterIds.Where(static c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
				PreferredTimeSlots: slots,
				Description: ft.Description,
				SourceFile: ft.SourceFile));
		}

		// 2. Merge external EraScript field_reaction definitions (.erc)
		foreach (EraFieldReactionDef fr in content.FieldReactions)
		{
			if (string.IsNullOrWhiteSpace(fr.Id))
				continue;

			RegisterReaction(new AlterSphereReactionDef(
				Id: fr.Id,
				Name: fr.Name,
				Kind: AlterSphereFormatters.ParseReactionKind(fr.KindKey),
				Priority: fr.Priority,
				RequiredTagA: fr.RequiredTagA.Trim().ToLowerInvariant(),
				RequiredTagB: fr.RequiredTagB.Trim().ToLowerInvariant(),
				AccentHex: string.IsNullOrWhiteSpace(fr.AccentHex) ? "#FBBF24" : fr.AccentHex,
				Description: fr.Description,
				DuelRuleId: fr.DuelRuleId,
				DuelRuleSummary: fr.DuelRuleSummary,
				ExplorationEffectSummary: fr.ExplorationEffectSummary,
				DpBonusDelta: fr.DpBonusDelta,
				RepBonusDelta: fr.RepBonusDelta,
				ProsperityBonusDelta: fr.ProsperityBonusDelta,
				HazardDelta: fr.HazardDelta,
				AttractedCharacterTags: fr.AttractedCharacterTags.Where(static t => !string.IsNullOrWhiteSpace(t)).Select(static t => t.Trim().ToLowerInvariant()).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
				RestrictsGraveyard: fr.RestrictsGraveyard,
				AcceleratesFusion: fr.AcceleratesFusion,
				AppliesWaterPressure: fr.AppliesWaterPressure,
				FlipsPolarityCost: fr.FlipsPolarityCost,
				RotatesStormState: fr.RotatesStormState,
				EnablesMutantFusion: fr.EnablesMutantFusion,
				SourceFile: fr.SourceFile));
		}

		// 3. Auto-bind all external & Mod characters (e.g. ryugu_aori / ryugu_aone / ryugu_aoya or custom Mod guests!)
		//    so every installed character naturally appears on matching AlterSphere terrain tiles!
		foreach (EraCharaDef ch in content.Characters)
		{
			if (string.IsNullOrWhiteSpace(ch.Id) || _attractions.ContainsKey(ch.Id))
				continue;

			var inferredTags = InferTagsForCharacter(ch);
			var inferredAttrs = InferAttributesForCharacter(ch);
			var slots = InferTimeSlotsForCharacter(ch);
			bool isGuestOrMod = !string.IsNullOrWhiteSpace(ch.SourceFile) &&
				ch.SourceFile.Replace('\\', '/').Contains("/mods/", StringComparison.OrdinalIgnoreCase);

			RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
				CharacterId: ch.Id,
				DisplayName: ch.Name,
				Title: string.IsNullOrWhiteSpace(ch.Title) ? "异域客串决斗者" : ch.Title,
				AccentHex: string.IsNullOrWhiteSpace(ch.AccentHex) ? "#38E1FF" : ch.AccentHex,
				IsGuestOrMod: isGuestOrMod,
				PreferredTags: inferredTags,
				PreferredAttributes: inferredAttrs,
				ActiveTimeSlots: slots,
				SynergyNote: string.IsNullOrWhiteSpace(ch.Bio) ? "受星域场地共鸣吸引而现身。" : ch.Bio,
				PreferredDeckId: ch.PreferredDeckId));
		}
	}

	private void RegisterBuiltInDefaults()
	{
		// ---------------------------------------------------------------------
		// 12 Strongly-Typed EgoAlterSphere Field Tiles (covering all 6 attributes + all 6 reaction pairs)
		// ---------------------------------------------------------------------
		RegisterTile(new AlterSphereTileDef(
			Id: TileGraveSealValley,
			Name: "王陵寂眠之谷",
			Subtitle: "墓域封印 · 静谧禁地",
			Attribute: AlterSphereAttribute.Dark,
			FacilityKind: AlterSphereFacilityKind.Archive,
			AccentHex: "#A78BFA",
			IconKey: "shield",
			Tags: [AlterSphereTags.GraveSeal, AlterSphereTags.AncientRuins],
			BaseDpYield: 70,
			BaseRepYield: 8,
			BaseProsperity: 14,
			HazardLevel: 2,
			DuelFieldHookId: "field_grave_seal_valley",
			DuelFieldSummary: "封印墓地干涉，守墓系与高星决斗者获得防御加成",
			AttractedCharacterIds: ["mira", "serena"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Dusk, AlterSphereTimeSlot.Night],
			Description: "古王陵封印结界笼罩的峡谷，镇压一切越界墓地苏生；与冥骸永夜界相邻将引爆墓地法则崩坏。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileUndeadDomain,
			Name: "冥骸永夜界",
			Subtitle: "不死灵域 · 亡魂回响",
			Attribute: AlterSphereAttribute.Dark,
			FacilityKind: AlterSphereFacilityKind.Hazard,
			AccentHex: "#9333EA",
			IconKey: "skull",
			Tags: [AlterSphereTags.UndeadRealm, AlterSphereTags.AncientRuins],
			BaseDpYield: 85,
			BaseRepYield: 6,
			BaseProsperity: 12,
			HazardLevel: 3,
			DuelFieldHookId: "field_undead_domain",
			DuelFieldSummary: "全场灵体化同化，不死/暗属性攻守波动并触发墓地异变",
			AttractedCharacterIds: ["serena", "scout_kairo"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Night, AlterSphereTimeSlot.Dusk],
			Description: "亡灵气息弥漫的永夜荒域；毗邻封印谷会引发法则崩坏，毗邻融合门则铸就冥界炼成炉。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileFusionGate,
			Name: "次元融合之门",
			Subtitle: "异界合成 · 构筑奇点",
			Attribute: AlterSphereAttribute.Fire,
			FacilityKind: AlterSphereFacilityKind.Synthesis,
			AccentHex: "#FB7185",
			IconKey: "sparkles",
			Tags: [AlterSphereTags.FusionGate, AlterSphereTags.StarlightHub],
			BaseDpYield: 75,
			BaseRepYield: 9,
			BaseProsperity: 16,
			HazardLevel: 2,
			DuelFieldHookId: "field_fusion_gate",
			DuelFieldSummary: "免消耗融合通道开启，双方额外卡组爆发率提高",
			AttractedCharacterIds: ["ren", "architect_milo"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			Description: "连接异质次元的能量门扉；接触生态/水域化为融合神殿，接触不死灵域则燃起冥界炼成炉。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileVerdantGrove,
			Name: "翠生生态林",
			Subtitle: "自然生态 · 生命脉动",
			Attribute: AlterSphereAttribute.Earth,
			FacilityKind: AlterSphereFacilityKind.Sanctuary,
			AccentHex: "#34D399",
			IconKey: "leaf",
			Tags: [AlterSphereTags.NatureBio],
			BaseDpYield: 65,
			BaseRepYield: 10,
			BaseProsperity: 18,
			HazardLevel: 1,
			DuelFieldHookId: "field_verdant_grove",
			DuelFieldSummary: "生态滋养令持续资源回复提升，地/自然系抗性增强",
			AttractedCharacterIds: ["kohaku", "poet_lin"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon],
			Description: "生机盎然的星辉林地，稳定提升区域繁荣与伙伴体力回复；毗邻融合门可显化融合神殿。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileAzureOcean,
			Name: "苍蓝之海",
			Subtitle: "广袤水域 · 潮汐动脉",
			Attribute: AlterSphereAttribute.Water,
			FacilityKind: AlterSphereFacilityKind.Abyssal,
			AccentHex: "#38BDF8",
			IconKey: "waves",
			Tags: [AlterSphereTags.OceanExpanse, AlterSphereTags.WaterDomain],
			BaseDpYield: 70,
			BaseRepYield: 9,
			BaseProsperity: 16,
			HazardLevel: 1,
			DuelFieldHookId: "field_azure_ocean",
			DuelFieldSummary: "水域潮汐增强水属性怪兽与手牌运转效率",
			AttractedCharacterIds: ["shion", "marina"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Dusk],
			Description: "蔚蓝无垠的星海潮汐带；与沉没之都相邻升格为深海海渊，与苍穹圣域相邻卷起风暴海眼。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileSunkenMetropolis,
			Name: "沉没之都 · 亚特兰蒂亚",
			Subtitle: "传说古都 · 深渊遗构",
			Attribute: AlterSphereAttribute.Water,
			FacilityKind: AlterSphereFacilityKind.Abyssal,
			AccentHex: "#0EA5E9",
			IconKey: "compass",
			Tags: [AlterSphereTags.SunkenMetropolis, AlterSphereTags.WaterDomain, AlterSphereTags.AncientRuins],
			BaseDpYield: 85,
			BaseRepYield: 11,
			BaseProsperity: 19,
			HazardLevel: 2,
			DuelFieldHookId: "field_sunken_metropolis",
			DuelFieldSummary: "深海古都令水属性高星怪兽召唤负担减轻并强化攻防",
			AttractedCharacterIds: ["marina", "kai"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Night],
			Description: "沉睡于海床之下的传说古都遗址；与苍蓝之海相邻即刻升格为深海海渊。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileLightSanctum,
			Name: "辉光神殿",
			Subtitle: "圣光秩序 · 祈愿中枢",
			Attribute: AlterSphereAttribute.Light,
			FacilityKind: AlterSphereFacilityKind.Sanctuary,
			AccentHex: "#FDE68A",
			IconKey: "sun",
			Tags: [AlterSphereTags.LightSanctum, AlterSphereTags.DragonAerie],
			BaseDpYield: 75,
			BaseRepYield: 12,
			BaseProsperity: 20,
			HazardLevel: 1,
			DuelFieldHookId: "field_light_sanctum",
			DuelFieldSummary: "光辉祝福减免战损，光属性与天使/白龙系攻防提升",
			AttractedCharacterIds: ["aria", "celestia"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon],
			Description: "折射圣洁白光的云端神殿；与暗蚀大回廊正交相邻会撕裂出明暗交界阈限。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileDarkCorridor,
			Name: "暗蚀大回廊",
			Subtitle: "深影长廊 · 代价取引",
			Attribute: AlterSphereAttribute.Dark,
			FacilityKind: AlterSphereFacilityKind.Hazard,
			AccentHex: "#818CF8",
			IconKey: "moon",
			Tags: [AlterSphereTags.DarkCorridor],
			BaseDpYield: 90,
			BaseRepYield: 7,
			BaseProsperity: 14,
			HazardLevel: 3,
			DuelFieldHookId: "field_dark_corridor",
			DuelFieldSummary: "深影回廊开启高代价检索与手牌置换机制",
			AttractedCharacterIds: ["serena", "noah"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Night, AlterSphereTimeSlot.Dusk],
			Description: "通往暗界边缘的幽暗长廊；与辉光神殿相邻时触发正反极性反转的明暗交界阈限。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileSkySanctuary,
			Name: "苍穹圣域",
			Subtitle: "浮空云殿 · 翼风结界",
			Attribute: AlterSphereAttribute.Wind,
			FacilityKind: AlterSphereFacilityKind.Observatory,
			AccentHex: "#67E8F9",
			IconKey: "wind",
			Tags: [AlterSphereTags.SkySanctuary, AlterSphereTags.DragonAerie],
			BaseDpYield: 75,
			BaseRepYield: 11,
			BaseProsperity: 18,
			HazardLevel: 1,
			DuelFieldHookId: "field_sky_sanctuary",
			DuelFieldSummary: "云端护佑削减战斗反伤并提升风/光龙族机动",
			AttractedCharacterIds: ["celestia", "leon"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon],
			Description: "悬浮于平流层的纯白圣域；与苍蓝之海相邻时生成周期轮转的风暴海眼。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileSolarForge,
			Name: "炽焰熔炉工坊",
			Subtitle: "炎铸工坊 · 卡牌重铸",
			Attribute: AlterSphereAttribute.Fire,
			FacilityKind: AlterSphereFacilityKind.Market,
			AccentHex: "#FB923C",
			IconKey: "flame",
			Tags: [AlterSphereTags.FlameForge],
			BaseDpYield: 85,
			BaseRepYield: 8,
			BaseProsperity: 17,
			HazardLevel: 2,
			DuelFieldHookId: "field_solar_forge",
			DuelFieldSummary: "熔炉热浪提升炎属性爆发伤害与构筑产出",
			AttractedCharacterIds: ["ren", "leon"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			Description: "日夜不熄的全息卡牌锻造炉，擅长与融合之门形成炎属性共鸣链。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileAstralObservatory,
			Name: "星辉观测圣所",
			Subtitle: "星象中枢 · 异域信标",
			Attribute: AlterSphereAttribute.Light,
			FacilityKind: AlterSphereFacilityKind.Observatory,
			AccentHex: "#60A5FA",
			IconKey: "star",
			Tags: [AlterSphereTags.StarlightHub, AlterSphereTags.DragonAerie],
			BaseDpYield: 70,
			BaseRepYield: 12,
			BaseProsperity: 19,
			HazardLevel: 1,
			DuelFieldHookId: "field_astral_observatory",
			DuelFieldSummary: "星辉信标稳定起手与检索精度，吸引高阶与客串决斗者",
			AttractedCharacterIds: ["aria", "iris"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Night, AlterSphereTimeSlot.Morning],
			Description: "记录 EgoAlterSphere 轨道演化的星象台，为光属性领域共鸣与客串访客提供信标。"));

		RegisterTile(new AlterSphereTileDef(
			Id: TileStarlightPlaza,
			Name: "星轨商业广场",
			Subtitle: "经营枢纽 · 决斗集市",
			Attribute: AlterSphereAttribute.Earth,
			FacilityKind: AlterSphereFacilityKind.Market,
			AccentHex: "#FBBF24",
			IconKey: "coins",
			Tags: [AlterSphereTags.StarlightHub, AlterSphereTags.NatureBio],
			BaseDpYield: 95,
			BaseRepYield: 10,
			BaseProsperity: 22,
			HazardLevel: 0,
			DuelFieldHookId: "field_starlight_plaza",
			DuelFieldSummary: "友好切磋广场：决斗赏金与声望获取显著提升",
			AttractedCharacterIds: ["kai", "aria"],
			PreferredTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			Description: "汇聚星辉城决斗者与商队的繁荣广场，零风险高收益，亦带生态绿地标签可联动融合门。"));

		// ---------------------------------------------------------------------
		// 6 Mandatory Cross-Field Fusion / Conflict Reactions (explicit Priority order)
		// ---------------------------------------------------------------------

		// 1. 《王家长眠之谷》 + 《不死世界》 => 墓地法则崩坏 (Priority 100)
		RegisterReaction(new AlterSphereReactionDef(
			Id: ReactionGraveyardCollapse,
			Name: "墓地法则崩坏",
			Kind: AlterSphereReactionKind.Conflict,
			Priority: 100,
			RequiredTagA: AlterSphereTags.GraveSeal,
			RequiredTagB: AlterSphereTags.UndeadRealm,
			AccentHex: "#E879F9",
			Description: "封印谷的墓地封锁与不死灵域的苏生洪流剧烈对冲，令区域墓地法则彻底崩塌。",
			DuelRuleId: "rule_graveyard_collapse",
			DuelRuleSummary: "墓地发动/苏生效果受阻并转化为除外代偿，探索触发高阶裂隙事件",
			ExplorationEffectSummary: "险域等级+1、稀有探索掉落提升，吸引秘库/占星系角色调查",
			DpBonusDelta: 45,
			RepBonusDelta: 12,
			ProsperityBonusDelta: -4,
			HazardDelta: 1,
			AttractedCharacterTags: [AlterSphereTags.GraveSeal, AlterSphereTags.UndeadRealm],
			RestrictsGraveyard: true));

		// 2. 《不死世界》 + 《融合之门》 => 冥界炼成炉 (Priority 92)
		RegisterReaction(new AlterSphereReactionDef(
			Id: ReactionNetherCrucible,
			Name: "冥界炼成炉",
			Kind: AlterSphereReactionKind.Conflict,
			Priority: 92,
			RequiredTagA: AlterSphereTags.UndeadRealm,
			RequiredTagB: AlterSphereTags.FusionGate,
			AccentHex: "#F43F5E",
			Description: "不死灵能灌入融合奇点，锻造出高风险高回报的异变炼成炉。",
			DuelRuleId: "rule_nether_crucible",
			DuelRuleSummary: "异变融合开启：消耗生命换取融合终端爆发，决斗胜场赏金大幅上扬",
			ExplorationEffectSummary: "DP 产出大幅暴涨 (+65)，但险域等级+1 需携搭档护航",
			DpBonusDelta: 65,
			RepBonusDelta: 8,
			ProsperityBonusDelta: 6,
			HazardDelta: 1,
			AttractedCharacterTags: [AlterSphereTags.UndeadRealm, AlterSphereTags.FusionGate],
			AcceleratesFusion: true,
			EnablesMutantFusion: true));

		// 3. 《光之神殿》 + 《暗黑大回廊》 => 明暗交界阈限 (Priority 88)
		RegisterReaction(new AlterSphereReactionDef(
			Id: ReactionTwilightThreshold,
			Name: "明暗交界阈限",
			Kind: AlterSphereReactionKind.Threshold,
			Priority: 88,
			RequiredTagA: AlterSphereTags.LightSanctum,
			RequiredTagB: AlterSphereTags.DarkCorridor,
			AccentHex: "#C084FC",
			Description: "圣光秩序与深影回廊正面对峙，形成光暗双极反转与代价置换的阈限带。",
			DuelRuleId: "rule_twilight_threshold",
			DuelRuleSummary: "明暗阈限激活：正反属性/代价机制切换，光暗双轴获得额外连锁协同",
			ExplorationEffectSummary: "口碑与重构经验大幅提升，吸引光暗双极角色驻足交锋",
			DpBonusDelta: 40,
			RepBonusDelta: 16,
			ProsperityBonusDelta: 10,
			HazardDelta: 1,
			AttractedCharacterTags: [AlterSphereTags.LightSanctum, AlterSphereTags.DarkCorridor],
			FlipsPolarityCost: true));

		// 4. 《海》 + 《传说之都 亚特兰蒂斯》 => 深海海渊升格 (Priority 84)
		RegisterReaction(new AlterSphereReactionDef(
			Id: ReactionAbyssalTrench,
			Name: "深海海渊升格",
			Kind: AlterSphereReactionKind.Fusion,
			Priority: 84,
			RequiredTagA: AlterSphereTags.OceanExpanse,
			RequiredTagB: AlterSphereTags.SunkenMetropolis,
			AccentHex: "#0284C7",
			Description: "广袤星海淹没传说古都并共振下沉，升格为高压深海海渊领域。",
			DuelRuleId: "rule_abyssal_trench",
			DuelRuleSummary: "深海海渊水压生效：水属性高星召唤负担降低，海域压制力升格",
			ExplorationEffectSummary: "海域繁荣+18、周期 DP+50，稳定吸引海域与商队决斗者",
			DpBonusDelta: 50,
			RepBonusDelta: 14,
			ProsperityBonusDelta: 18,
			HazardDelta: 0,
			AttractedCharacterTags: [AlterSphereTags.OceanExpanse, AlterSphereTags.SunkenMetropolis],
			AppliesWaterPressure: true));

		// 5. 《天空的圣域》 + 《海》 => 风暴海眼 (Priority 80)
		RegisterReaction(new AlterSphereReactionDef(
			Id: ReactionStormEye,
			Name: "风暴海眼",
			Kind: AlterSphereReactionKind.Threshold,
			Priority: 80,
			RequiredTagA: AlterSphereTags.SkySanctuary,
			RequiredTagB: AlterSphereTags.OceanExpanse,
			AccentHex: "#22D3EE",
			Description: "高空圣域气团与沧海暖流交汇，催生周期轮转的风暴海眼。",
			DuelRuleId: "rule_storm_eye",
			DuelRuleSummary: "风暴海眼轮转：每周期切换晴空/涡流状态，风/水属性行动与爆发交替增强",
			ExplorationEffectSummary: "周期演化触发额外探索奇遇与行动节奏加速",
			DpBonusDelta: 40,
			RepBonusDelta: 13,
			ProsperityBonusDelta: 14,
			HazardDelta: 1,
			AttractedCharacterTags: [AlterSphereTags.SkySanctuary, AlterSphereTags.OceanExpanse],
			RotatesStormState: true));

		// 6. 《融合之门》 + 生态/自然/水域领地 => 融合神殿显化 (Priority 75)
		//    Note: We register both NatureBio and WaterDomain match rules under canonical FusionSanctum semantics!
		RegisterReaction(new AlterSphereReactionDef(
			Id: ReactionFusionSanctum,
			Name: "融合神殿显化",
			Kind: AlterSphereReactionKind.Fusion,
			Priority: 75,
			RequiredTagA: AlterSphereTags.FusionGate,
			RequiredTagB: AlterSphereTags.NatureBio,
			AccentHex: "#4ADE80",
			Description: "自然生态能量稳定了融合之门的次元裂隙，显化出可进行特殊合成的融合神殿。",
			DuelRuleId: "rule_fusion_sanctum",
			DuelRuleSummary: "融合神殿生效：解锁特殊合成与额外融合召唤修正，降低融合消耗",
			ExplorationEffectSummary: "区域繁荣+16、解锁特殊卡灵/地块合成折扣，吸引工坊与生态角色",
			DpBonusDelta: 45,
			RepBonusDelta: 12,
			ProsperityBonusDelta: 16,
			HazardDelta: 0,
			AttractedCharacterTags: [AlterSphereTags.FusionGate, AlterSphereTags.NatureBio],
			AcceleratesFusion: true));

		// Companion reaction for FusionGate + WaterDomain (same Fusion Sanctum archetype for waters!)
		RegisterReaction(new AlterSphereReactionDef(
			Id: $"{ReactionFusionSanctum}_water",
			Name: "潮汐融合神殿",
			Kind: AlterSphereReactionKind.Fusion,
			Priority: 74,
			RequiredTagA: AlterSphereTags.FusionGate,
			RequiredTagB: AlterSphereTags.WaterDomain,
			AccentHex: "#2DD4BF",
			Description: "充沛水域能量导引融合之门，凝结出潮汐融合神殿与水系合成祭坛。",
			DuelRuleId: "rule_fusion_sanctum_water",
			DuelRuleSummary: "潮汐融合神殿生效：水/融合系召唤强化，手牌回流修正",
			ExplorationEffectSummary: "区域繁荣+15、水域合成产出提升",
			DpBonusDelta: 42,
			RepBonusDelta: 11,
			ProsperityBonusDelta: 15,
			HazardDelta: 0,
			AttractedCharacterTags: [AlterSphereTags.FusionGate, AlterSphereTags.WaterDomain],
			AcceleratesFusion: true));

		// ---------------------------------------------------------------------
		// Core Original Cast Character Attraction Bindings
		// ---------------------------------------------------------------------
		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "aria",
			DisplayName: "星辉导师 · 艾莉亚",
			Title: "星辉决斗馆首席导师",
			AccentHex: "#38E1FF",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.LightSanctum, AlterSphereTags.StarlightHub],
			PreferredAttributes: [AlterSphereAttribute.Light],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			SynergyNote: "光辉与星象地块上教学与共情加成提升。",
			PreferredDeckId: "builtin:starlight_aria"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "mira",
			DisplayName: "星轨司书 · 米拉",
			Title: "禁忌档案与封印记录者",
			AccentHex: "#A78BFA",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.GraveSeal, AlterSphereTags.AncientRuins],
			PreferredAttributes: [AlterSphereAttribute.Dark],
			ActiveTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk, AlterSphereTimeSlot.Night],
			SynergyNote: "驻留古陵与秘库地块时大幅提升情报与口碑收益。",
			PreferredDeckId: "builtin:astral_mira"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "serena",
			DisplayName: "夜幕占星师 · 塞蕾娜",
			Title: "暗界星象观测者",
			AccentHex: "#C084FC",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.DarkCorridor, AlterSphereTags.UndeadRealm, AlterSphereTags.GraveSeal],
			PreferredAttributes: [AlterSphereAttribute.Dark],
			ActiveTimeSlots: [AlterSphereTimeSlot.Dusk, AlterSphereTimeSlot.Night],
			SynergyNote: "在明暗阈限与不死灵域中可触发深层共情与特殊占星加成。",
			PreferredDeckId: "builtin:astral_mira"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "ren",
			DisplayName: "全息牌匠 · 莲",
			Title: "次元工坊首席牌匠",
			AccentHex: "#F472B6",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.FusionGate, AlterSphereTags.FlameForge],
			PreferredAttributes: [AlterSphereAttribute.Fire],
			ActiveTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			SynergyNote: "在融合神殿或熔炉工坊值班时提升合成与 DP 产出。",
			PreferredDeckId: "builtin:ego_resonance"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "shion",
			DisplayName: "滨水歌者 · 汐音",
			Title: "星海潮汐吟游者",
			AccentHex: "#38BDF8",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.OceanExpanse, AlterSphereTags.WaterDomain],
			PreferredAttributes: [AlterSphereAttribute.Water],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Dusk],
			SynergyNote: "在深海海渊或风暴海眼中带来高额共情与声望回复。",
			PreferredDeckId: "builtin:starlight_aria"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "marina",
			DisplayName: "极光领航员 · 玛丽娜",
			Title: "深海航道开拓者",
			AccentHex: "#22D3EE",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.SunkenMetropolis, AlterSphereTags.OceanExpanse],
			PreferredAttributes: [AlterSphereAttribute.Water, AlterSphereAttribute.Wind],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon],
			SynergyNote: "在沉没之都与风暴海眼带队探索额外获得重构经验。",
			PreferredDeckId: "builtin:vanguard_leon"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "celestia",
			DisplayName: "浮城首席 · 塞莱丝蒂雅",
			Title: "苍穹圣域守护者",
			AccentHex: "#E879F9",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.SkySanctuary, AlterSphereTags.LightSanctum, AlterSphereTags.DragonAerie],
			PreferredAttributes: [AlterSphereAttribute.Wind, AlterSphereAttribute.Light],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Night],
			SynergyNote: "在苍穹圣域与明暗阈限提供强力战术支援与高阶切磋。",
			PreferredDeckId: "builtin:starlight_aria"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "kohaku",
			DisplayName: "星光见习生 · 琥珀",
			Title: "翠林见习决斗者",
			AccentHex: "#FB923C",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.NatureBio, AlterSphereTags.StarlightHub],
			PreferredAttributes: [AlterSphereAttribute.Earth],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon],
			SynergyNote: "在翠生生态林与融合神殿中活跃，提升日常委托与生态产出。",
			PreferredDeckId: "builtin:ego_resonance"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "leon",
			DisplayName: "星辉前锋 · 雷欧",
			Title: "竞技场强攻决斗者",
			AccentHex: "#38BDF8",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.FlameForge, AlterSphereTags.SkySanctuary],
			PreferredAttributes: [AlterSphereAttribute.Fire, AlterSphereAttribute.Wind],
			ActiveTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			SynergyNote: "在险域或风暴海眼与主角组队时显著提升探索胜率。",
			PreferredDeckId: "builtin:vanguard_leon"));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "tushan_qingzhi",
			DisplayName: "契约掌柜 · 涂山清芷",
			Title: "账本核销与契约规则官",
			AccentHex: "#34D399",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.StarlightHub, AlterSphereTags.LightSanctum, AlterSphereTags.AncientRuins],
			PreferredAttributes: [AlterSphereAttribute.Light, AlterSphereAttribute.Earth],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			SynergyNote: "低马尾斜刘海的高挑账房大姐；在此触发委托可申请利息重组或杂务抵扣，偶发盖错章/拨飞算盘趣事。",
			PreferredDeckId: EgoOriginalTriadCatalog.DeckIdChronoDragon));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "tushan_feiying",
			DisplayName: "催收裁决 · 涂山绯樱",
			Title: "实战催收与危机评估官",
			AccentHex: "#FB7185",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.FlameForge, AlterSphereTags.SkySanctuary, AlterSphereTags.FusionGate],
			PreferredAttributes: [AlterSphereAttribute.Fire, AlterSphereAttribute.Wind],
			ActiveTimeSlots: [AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk, AlterSphereTimeSlot.Night],
			SynergyNote: "高马尾碎发的紧致健美催收官；说话带刺但极护短，实战胜场可直接抵息，被夸会炸毛红脸。",
			PreferredDeckId: EgoOriginalTriadCatalog.DeckIdAstralMecha));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "tushan_ruotao",
			DisplayName: "公寓掌柜 · 涂山若桃",
			Title: "公寓住宿与情报流转官",
			AccentHex: "#FBBF24",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.StarlightHub, AlterSphereTags.NatureBio, AlterSphereTags.OceanExpanse],
			PreferredAttributes: [AlterSphereAttribute.Earth, AlterSphereAttribute.Water],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Night],
			SynergyNote: "双马尾齐刘海的娇小玲珑房东；笑里藏刀实则暗中帮衬，可用委托与日常折算月度利息，遇直球会结巴。",
			PreferredDeckId: EgoOriginalTriadCatalog.DeckIdLyraMagica));

		RegisterCharacterAttraction(new AlterSphereCharacterAttractionDef(
			CharacterId: "kai",
			DisplayName: "海市商豪 · 凯恩",
			Title: "跨海卡商会长",
			AccentHex: "#FBBF24",
			IsGuestOrMod: false,
			PreferredTags: [AlterSphereTags.StarlightHub, AlterSphereTags.SunkenMetropolis],
			PreferredAttributes: [AlterSphereAttribute.Earth, AlterSphereAttribute.Water],
			ActiveTimeSlots: [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk],
			SynergyNote: "在商业广场或深海古都值班可提升周期 DP 收益。",
			PreferredDeckId: "builtin:vanguard_leon"));
	}

	private static List<string> InferTagsForCharacter(EraCharaDef ch)
	{
		string text = $"{ch.Id} {ch.Name} {ch.Title} {ch.Bio}".ToLowerInvariant();
		var tags = new List<string>(3);
		if (text.Contains("龙") || text.Contains("dragon") || text.Contains("ryugu") || text.Contains("青"))
		{
			tags.Add(AlterSphereTags.DragonAerie);
			tags.Add(AlterSphereTags.LightSanctum);
			tags.Add(AlterSphereTags.SkySanctuary);
		}
		if (text.Contains("海") || text.Contains("水") || text.Contains("ocean") || text.Contains("潮"))
			tags.Add(AlterSphereTags.OceanExpanse);
		if (text.Contains("暗") || text.Contains("夜") || text.Contains("shadow") || text.Contains("冥"))
			tags.Add(AlterSphereTags.DarkCorridor);
		if (text.Contains("融") || text.Contains("工坊") || text.Contains("锻"))
			tags.Add(AlterSphereTags.FusionGate);
		if (tags.Count == 0)
			tags.Add(AlterSphereTags.StarlightHub);
		return tags.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	private static List<AlterSphereAttribute> InferAttributesForCharacter(EraCharaDef ch)
	{
		string text = $"{ch.Id} {ch.Name} {ch.Title} {ch.Bio}".ToLowerInvariant();
		if (text.Contains("龙") || text.Contains("ryugu") || text.Contains("光") || text.Contains("圣"))
			return [AlterSphereAttribute.Light, AlterSphereAttribute.Wind];
		if (text.Contains("暗") || text.Contains("夜") || text.Contains("冥"))
			return [AlterSphereAttribute.Dark];
		if (text.Contains("海") || text.Contains("水"))
			return [AlterSphereAttribute.Water];
		if (text.Contains("炎") || text.Contains("火"))
			return [AlterSphereAttribute.Fire];
		return [AlterSphereAttribute.Light, AlterSphereAttribute.Earth];
	}

	private static List<AlterSphereTimeSlot> InferTimeSlotsForCharacter(EraCharaDef ch)
	{
		string text = $"{ch.Id} {ch.Name} {ch.Title} {ch.Bio}".ToLowerInvariant();
		if (text.Contains("夜") || text.Contains("主播") || text.Contains("aoya") || text.Contains("night"))
			return [AlterSphereTimeSlot.Dusk, AlterSphereTimeSlot.Night];
		if (text.Contains("职场") || text.Contains("高管") || text.Contains("aori"))
			return [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Dusk];
		return [AlterSphereTimeSlot.Morning, AlterSphereTimeSlot.Noon, AlterSphereTimeSlot.Dusk];
	}
}
