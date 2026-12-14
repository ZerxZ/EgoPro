using System.Collections.Concurrent;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public string ActiveStoryDeckId => _worldSaves.ActiveStoryDeckId;

	public void SetActiveStoryDeck(string storyDeckId, string? displayName = null) =>
		_worldSaves.SetActiveStoryDeck(storyDeckId, displayName);

	public IReadOnlyDictionary<int, int> GetOwnedCardPoolCounts() =>
		_cardShop.GetOwnedCardCountsByCode();

	private DeckWorkspaceService CreateStoryDeckWorkspace(string decksDir) =>
		new(
			decksDir,
			_mount,
			_namedCards,
			_baseAndOriginalCards,
			_banlists,
			idPrefix: DeckWorkspaceService.StoryIdPrefix,
			includeExternalAndBuiltInDecks: false,
			contentSource: () => _eraContent);

	private void RebindStoryDeckWorkspaceForCharacter(string characterId)
	{
		string dir = _worldSaves.GetCharacterDecksDir(characterId);
		_storyDeckWorkspace = CreateStoryDeckWorkspace(dir);
	}

	private (string StoryDeckId, string StoryDeckName) MaterializeStarterStoryDeckForCharacter(string characterId, string sourceDeckId)
	{
		string dir = _worldSaves.GetCharacterDecksDir(characterId);
		DeckWorkspaceService ws = CreateStoryDeckWorkspace(dir);
		_storyDeckWorkspace = ws;

		YdkDeckData sourceYdk = ResolveAnyDeckData(sourceDeckId);
		WorldStarterDeckPreset? preset = WorldSaveSlotService.StarterDeckPresets.FirstOrDefault(p =>
			string.Equals(p.Id, sourceDeckId, StringComparison.OrdinalIgnoreCase));
		string desiredName = preset?.Title ?? (!string.IsNullOrWhiteSpace(sourceYdk.Name) ? sourceYdk.Name : "故事初始卡组");
		DeckEditSession mat = ws.MaterializeDeckFromData(desiredName, sourceYdk, _banlists.DefaultBanlistId);
		return (mat.DeckId, mat.DeckName);
	}

	/// <summary>
	/// 新存档由开局流程发放卡片，只有尚未建立独立卡组的旧存档需要补发。
	/// 打开编辑器、预览对手及重新开战都不能补回已售出或赠送的卡片。
	/// </summary>
	public string EnsureStoryStarterDeckMaterialized(string? fallbackDeckId = null)
	{
		RebindStoryDeckWorkspaceForCharacter(_worldSaves.ActiveCharacterId);
		IReadOnlyList<DeckListItem> existing = _storyDeckWorkspace.ListAllDecks();
		string activeId = _worldSaves.ActiveStoryDeckId;
		if (!string.IsNullOrWhiteSpace(activeId) &&
			existing.Any(d => string.Equals(d.Id, activeId, StringComparison.OrdinalIgnoreCase)))
		{
			return activeId;
		}
		if (existing.Count > 0)
		{
			_worldSaves.SetActiveStoryDeck(existing[0].Id, existing[0].Name);
			return existing[0].Id;
		}

		string seedSource = !string.IsNullOrWhiteSpace(fallbackDeckId)
			? fallbackDeckId.Trim()
			: (!string.IsNullOrWhiteSpace(_selectedPlayerDeckId) ? _selectedPlayerDeckId : _eraContent.PlayerDeckId);
		(string matId, string matName) = MaterializeStarterStoryDeckForCharacter(_worldSaves.ActiveCharacterId, seedSource);
		_worldSaves.SetActiveStoryDeck(matId, matName);
		if (!activeId.StartsWith(DeckWorkspaceService.StoryIdPrefix, StringComparison.OrdinalIgnoreCase) &&
			ResolveDeckCardCodesForInventory(matId) is { Count: > 0 } codes)
			_cardShop.SeedDeckCardsIntoInventory(codes);
		return matId;
	}

	/// <summary>
	/// 在开局危机选卡事件中将玩家选定的原创多变形态三本家卡组（星钢机神 / 星咏契约 / 宙隙时龙）
	/// 正式适配到当前角色：故事模式复制到独立卡盒并全量写入持有卡池，自由模式直接切换主战卡组。
	/// </summary>
	public string AdoptCrisisStarterDeckForActiveSave(string deckId)
	{
		string resolvedId = string.IsNullOrWhiteSpace(deckId)
			? EgoOriginalTriadCatalog.DeckIdAstralMecha
			: deckId.Trim();

		IReadOnlyList<int>? codes = ResolveDeckCardCodesForInventory(resolvedId);
		if (codes is { Count: > 0 })
			_cardShop.SeedDeckCardsIntoInventory(codes);

		if (IsStoryModeOwnedCardPoolActive)
		{
			(string matId, string matName) = MaterializeStarterStoryDeckForCharacter(_worldSaves.ActiveCharacterId, resolvedId);
			_worldSaves.SetActiveStoryDeck(matId, matName);
			return matName;
		}

		SetSelectedPlayerDeckId(resolvedId);
		return WorldSaveSlotService.StarterDeckPresets.FirstOrDefault(d =>
			string.Equals(d.Id, resolvedId, StringComparison.OrdinalIgnoreCase))?.Title ?? resolvedId;
	}

	private string ResolveActiveWorldDeckDisplayName()
	{
		if (IsStoryModeOwnedCardPoolActive)
		{
			string sid = _worldSaves.ActiveStoryDeckId;
			if (!string.IsNullOrWhiteSpace(sid))
			{
				DeckListItem? match = _storyDeckWorkspace.ListAllDecks()
					.FirstOrDefault(d => string.Equals(d.Id, sid, StringComparison.OrdinalIgnoreCase));
				if (match is not null)
					return match.Name;
			}
		}
		return WorldSaveSlotService.StarterDeckPresets.FirstOrDefault(d =>
			string.Equals(d.Id, _selectedPlayerDeckId, StringComparison.OrdinalIgnoreCase))?.Title
			?? _selectedPlayerDeckId;
	}

	/// <summary>
	/// 筹备页与正式开战共用校验。异画按规则同名合计，主卡组、额外和副卡组共用持有量。
	/// </summary>
	public string GetWorldDuelDeckWarning() =>
		IsStoryModeOwnedCardPoolActive ? InspectStoryDuelDeck().Warning : "";

	private (DeckEditSession Deck, string Warning) InspectStoryDuelDeck()
	{
		string id = EnsureStoryStarterDeckMaterialized();
		DeckEditSession deck = _storyDeckWorkspace.OpenDeck(id);
		return (deck, StoryDeckWarning(deck));
	}

	private string StoryDeckWarning(DeckEditSession deck)
	{
		deck.OwnedCardLimits = GetOwnedCardPoolCounts();
		int missing = deck.Main.Concat(deck.Extra).Concat(deck.Side)
			.GroupBy(deck.GetCanonicalRuleCode)
			.Sum(group => Math.Max(0, group.Count() - deck.GetOwnedCopyCount(group.First())));
		if (missing > 0)
			return _eraContent.FormatText("duel.launch.world_missing_cards", ("count", missing));
		return deck.Validate().Messages.FirstOrDefault() ?? "";
	}

	public IReadOnlyList<DeckOptionInfo> GetNpcDeckOptions() =>
		_mount.BotDecks.Concat(_storyDeckWorkspace.GetLocalDeckOptions()).Concat(_deckWorkspace.GetLocalDeckOptions())
			.DistinctBy(d => d.Id, StringComparer.OrdinalIgnoreCase).ToArray();

	public ExplorationActionOutcome AssignNpcDeck(string npcId, string deckId)
	{
		var choice = GetNpcDeckOptions().FirstOrDefault(d => d.Id == deckId);
		if (choice is not null)
		{
			var deck = ResolveAnyDeckData(choice.Id, forBot: true);
			if (deck.Main.Count is < 40 or > 60 || deck.Extra.Count > 15 || deck.Side.Count > 15)
				return new(false, "卡组张数不符合要求，请在编辑器中调整。", _rpgWorld.GetExplorationSnapshot());
		}
		return _rpgWorld.SetNpcDeck(npcId, choice);
	}

	public YdkDeckData ResolveAnyDeckData(string? deckId, bool forBot = false)
	{
		if (!string.IsNullOrWhiteSpace(deckId))
		{
			if (_storyDeckWorkspace.TryLoadDeckDataById(deckId, out YdkDeckData? storyYdk) && storyYdk is not null)
				return storyYdk;
			if (_deckWorkspace.TryLoadDeckDataById(deckId, out YdkDeckData? localYdk) && localYdk is not null)
				return localYdk;
		}
		return _mount.LoadDeckData(deckId, forBot: forBot);
	}

	private IReadOnlyList<int>? ResolveDeckCardCodesForInventory(string deckId)
	{
		if (string.IsNullOrWhiteSpace(deckId))
			return null;
		try
		{
			YdkDeckData ydk = ResolveAnyDeckData(deckId, forBot: false);
			var all = new List<int>(ydk.Main.Count + ydk.Extra.Count + ydk.Side.Count);
			all.AddRange(ydk.Main);
			all.AddRange(ydk.Extra);
			all.AddRange(ydk.Side);
			return all.Count > 0 ? all : null;
		}
		catch
		{
			return null;
		}
	}
}
