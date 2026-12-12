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
	public DungeonActionOutcome StartDungeonRunWithDeck(string? playerDeckId = null, int? explicitSeed = null)
	{
		string reqDeckId = !string.IsNullOrWhiteSpace(playerDeckId)
			? playerDeckId.Trim()
			: (IsStoryModeOwnedCardPoolActive && !string.IsNullOrWhiteSpace(_worldSaves.ActiveStoryDeckId)
				? _worldSaves.ActiveStoryDeckId
				: _eraContent.PlayerDeckId);
		YdkDeckData sourceDeck = ResolveAnyDeckData(reqDeckId, forBot: false);
		return _dungeon.StartNewRun(reqDeckId, sourceDeck, explicitSeed);
	}

	public Task StartDungeonNodeDuelAsync(string nodeId, string? chainMode = null, CancellationToken ct = default, string worldDuelTicket = "")
	{
		DungeonLaunchDuelDescriptor? launch = _dungeon.GetPendingLaunchForNode(nodeId);
		if (launch is null)
		{
			EnqueueSystem("duel_start_failed", new Dictionary<string, object?>
			{
				["message"] = _eraContent.UiText("duel.launch.node_unavailable"),
				["world_duel_ticket"] = worldDuelTicket,
			});
			return Task.CompletedTask;
		}

		var req = new StartDuelRequest(
			PlayerName: _playerProfile.Name,
			PlayerDeckId: null,
			BotDeckId: launch.BotDeckId,
			OpponentName: launch.OpponentName,
			ChainMode: string.IsNullOrWhiteSpace(chainMode) ? "auto" : chainMode,
			AiVsAiSpectate: false,
			EnableInteractiveVn: false,
			PlayerGender: _playerProfile.Gender,
			TurnTimerSeconds: _turnTimerSeconds,
			IsTag: false,
			OcgEngine: OcgEngine,
			StartHand: launch.StartHand,
			StartLp: launch.StartLp,
			InlinePlayerDeck: launch.InlineDeck,
			IsMatch: false,
			WorldDuelTicket: worldDuelTicket);
		return StartDuelAsync(req, ct);
	}
}
