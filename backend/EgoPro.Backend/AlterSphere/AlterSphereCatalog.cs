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
		MergeFromContent(content ?? EraGameContentRegistry.GetOrLoadDefault());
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
		MergeFromContent(content ?? EraGameContentRegistry.GetOrLoadDefault());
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
				Name: content.UiText($"field.tile.{ft.Id}.name", ft.Name),
				Subtitle: content.UiText($"field.tile.{ft.Id}.subtitle", ft.Subtitle),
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
				DuelFieldSummary: content.UiText($"field.tile.{ft.Id}.duel_field_summary", ft.DuelFieldSummary),
				AttractedCharacterIds: ft.AttractedCharacterIds.Where(static c => !string.IsNullOrWhiteSpace(c)).Distinct(StringComparer.OrdinalIgnoreCase).ToList(),
				PreferredTimeSlots: slots,
				Description: content.UiText($"field.tile.{ft.Id}.description", ft.Description),
				SourceFile: ft.SourceFile));
		}

		// 2. Merge external EraScript field_reaction definitions (.erc)
		foreach (EraFieldReactionDef fr in content.FieldReactions)
		{
			if (string.IsNullOrWhiteSpace(fr.Id))
				continue;

			RegisterReaction(new AlterSphereReactionDef(
				Id: fr.Id,
				Name: content.UiText($"field.reaction.{fr.Id}.name", fr.Name),
				Kind: AlterSphereFormatters.ParseReactionKind(fr.KindKey),
				Priority: fr.Priority,
				RequiredTagA: fr.RequiredTagA.Trim().ToLowerInvariant(),
				RequiredTagB: fr.RequiredTagB.Trim().ToLowerInvariant(),
				AccentHex: string.IsNullOrWhiteSpace(fr.AccentHex) ? "#FBBF24" : fr.AccentHex,
				Description: content.UiText($"field.reaction.{fr.Id}.description", fr.Description),
				DuelRuleId: fr.DuelRuleId,
				DuelRuleSummary: content.UiText($"field.reaction.{fr.Id}.duel_rule_summary", fr.DuelRuleSummary),
				ExplorationEffectSummary: content.UiText($"field.reaction.{fr.Id}.exploration_effect_summary", fr.ExplorationEffectSummary),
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

		foreach (var visitor in FieldVisitorResolver.Build(content))
			RegisterCharacterAttraction(visitor);
	}
}
