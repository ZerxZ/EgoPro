using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Server;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private sealed record DuelStartPlan(
		StartDuelRequest Request, string SessionId, string Engine, ServerOptions Options,
		YdkDeckData PlayerDeck, DuelLineup Lineup, int StartLp, int StartHand, bool IsTag, bool IsMatch);

	// 世界约战优先使用当前档案的持有卡组。装备、限制和模式在开房前解析一次。
	private DuelStartPlan? PrepareDuel(StartDuelRequest request, bool worldDuel)
	{
		bool isSolitaire = request.SolitaireHandTest;
		bool isTag = !isSolitaire && request.IsTag;
		bool isMatch = !isSolitaire && !isTag && request.IsMatch;
		AlterSphereDuelModifierBundle? alterMods = request.AlterSphereModifiers ?? _duelBridge.ActiveAlterSphereModifiers;
		_duelBridge.SetActiveAlterSphereModifiers(alterMods);
		var (startLp, startHand) = _eraContent.DuelDefaults.Resolve(isTag, isSolitaire, request.StartLp,
			request.StartHand, alterMods?.BonusStartLp ?? 0, alterMods?.BonusStartHand ?? 0);
		if (alterMods is not null) PublishDuelModifiers(alterMods);

		YdkDeckData? preparedDeck = request.InlinePlayerDeck;
		if (!worldDuel)
		{
			_isTagMode = isTag;
			_isMatchMode = isMatch;
		}
		else if (preparedDeck is null && IsStoryModeOwnedCardPoolActive)
		{
			var (deck, warning) = InspectStoryDuelDeck();
			if (warning.Length != 0)
			{
				EnqueueSystem("duel_start_failed", new Dictionary<string, object?>
				{
					["message"] = warning, ["world_duel_ticket"] = request.WorldDuelTicket,
				});
				return null;
			}
			request = request with { PlayerDeckId = deck.DeckId };
			preparedDeck = deck.ToYdkDeckData();
		}
		else if (preparedDeck is null)
			request = request with { PlayerDeckId = SelectedPlayerDeckId };

		YdkDeckData playerYdk = preparedDeck ?? ResolveAnyDeckData(
			string.IsNullOrWhiteSpace(request.PlayerDeckId) ? _selectedPlayerDeckId : request.PlayerDeckId, forBot: false);
		var lineup = ResolveLineup(request, playerYdk, isTag, isSolitaire);
		string sessionId = Guid.NewGuid().ToString("N");
		var serverOptions = CreateRoomOptions(sessionId, request, isTag, isMatch, isSolitaire, startLp, startHand);
		string resolvedEngine = ResolveOcgEngine(
			string.IsNullOrWhiteSpace(request.OcgEngine) ? OcgEngine : request.OcgEngine, DeveloperMode);
		return new DuelStartPlan(request, sessionId, resolvedEngine, serverOptions, playerYdk, lineup,
			startLp, startHand, isTag, isMatch);
	}

	private void PublishDuelModifiers(AlterSphereDuelModifierBundle alterMods)
	{
		EnqueueSystem("altersphere_duel_modifiers_applied", new Dictionary<string, object?>
		{
			["x"] = alterMods.X,
			["y"] = alterMods.Y,
			["tile_id"] = alterMods.TileDefId,
			["tile_name"] = alterMods.TileName,
			["resonance_tier"] = alterMods.ResonanceTier.ToString(),
			["attribute_atk_bonus"] = alterMods.AttributeAtkBonus,
			["reaction_count"] = alterMods.ActiveReactions.Count,
			["rule_hooks"] = alterMods.RuleHookIds.Cast<object?>().ToList(),
			["summary"] = alterMods.BuildCompactSummary(),
			["bonus_start_lp"] = alterMods.BonusStartLp,
			["bonus_start_hand"] = alterMods.BonusStartHand,
		});
	}
}
