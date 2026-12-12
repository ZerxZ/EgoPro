using YGOProSharp.Core;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	private sealed record BotSeat(string Name, YdkDeckData Deck, string Executor, string File);
	private sealed record DuelLineup(BotSeat Opponent, BotSeat Partner, BotSeat Opponent2);

	private DuelLineup ResolveLineup(StartDuelRequest request, YdkDeckData playerYdk, bool isTag, bool isSolitaire)
	{
		var npcOptions = GetNpcDeckOptions();
		string defaultBot = string.IsNullOrWhiteSpace(request.BotDeckId) ? _eraContent.BotDeckId : request.BotDeckId;
		DeckOptionInfo? botOption = isSolitaire
			? null
			: (npcOptions.FirstOrDefault(d =>
				string.Equals(d.Id, defaultBot, StringComparison.OrdinalIgnoreCase)) ?? _mount.BotDecks.FirstOrDefault());
		YdkDeckData botYdk = isSolitaire
			? new YdkDeckData(_eraContent.UiText("duel.players.practice_target"), Enumerable.Repeat(OriginalStarlightPack.AriaAceCode, 40).ToList(), [], [], [])
			: ResolveAnyDeckData(botOption?.Id ?? defaultBot, forBot: true);
		string botYdkPath = isSolitaire
			? ""
			: (botOption?.FilePath is { Length: > 0 } existingPath && File.Exists(existingPath)
				? existingPath
				: _mount.MaterializeTempYdk(botYdk, "ActiveBotDeck"));

		// 2v2 Tag extra seats: Seat 1 Partner + Seat 3 Opponent 2
		string partnerDeckReqId = string.IsNullOrWhiteSpace(request.PartnerDeckId) ? (request.PlayerDeckId ?? "") : request.PartnerDeckId;
		DeckOptionInfo? partnerOption = npcOptions.FirstOrDefault(d =>
			string.Equals(d.Id, partnerDeckReqId, StringComparison.OrdinalIgnoreCase))
			?? _deckWorkspace.GetLocalDeckOptions().FirstOrDefault(d => string.Equals(d.Id, partnerDeckReqId, StringComparison.OrdinalIgnoreCase))
			?? _mount.PlayerDecks.FirstOrDefault(d => string.Equals(d.Id, partnerDeckReqId, StringComparison.OrdinalIgnoreCase));
		YdkDeckData partnerYdk = isTag
			? ResolveAnyDeckData(partnerDeckReqId, forBot: false)
			: playerYdk;
		string partnerYdkPath = isTag
			? (partnerOption?.FilePath is { Length: > 0 } pPath && File.Exists(pPath) ? pPath : _mount.MaterializeTempYdk(partnerYdk, "ActivePartnerDeck"))
			: "";

		string opp2DeckReqId = string.IsNullOrWhiteSpace(request.Opponent2DeckId) ? (botOption?.Id ?? request.BotDeckId ?? "") : request.Opponent2DeckId;
		DeckOptionInfo? opp2Option = npcOptions.FirstOrDefault(d =>
			string.Equals(d.Id, opp2DeckReqId, StringComparison.OrdinalIgnoreCase)) ?? botOption;
		YdkDeckData opp2Ydk = isTag ? ResolveAnyDeckData(opp2Option?.Id ?? opp2DeckReqId, forBot: true) : botYdk;
		string opp2YdkPath = isTag
			? (opp2Option?.FilePath is { Length: > 0 } o2Path && File.Exists(o2Path) ? o2Path : _mount.MaterializeTempYdk(opp2Ydk, "ActiveOpp2Deck"))
			: "";

		string resolvedPartnerName = string.IsNullOrWhiteSpace(request.PartnerName) ? _eraContent.UiText("duel.players.partner") : request.PartnerName.Trim();
		string resolvedOpponentName = isSolitaire
			? _eraContent.UiText("duel.players.practice_target")
			: (string.IsNullOrWhiteSpace(request.OpponentName) ? _eraContent.UiText("duel.players.opponent") : request.OpponentName.Trim());
		string resolvedOpponent2Name = string.IsNullOrWhiteSpace(request.Opponent2Name) ? _eraContent.UiText("duel.players.opponent_partner") : request.Opponent2Name.Trim();

		return new DuelLineup(
			new BotSeat(resolvedOpponentName, botYdk,
				botOption?.WindBotExecutorHint ?? GuessExecutorHint(request.BotDeckId, botYdk.Name), botYdkPath),
			new BotSeat(resolvedPartnerName, partnerYdk,
				partnerOption?.WindBotExecutorHint ?? GuessExecutorHint(partnerDeckReqId, partnerYdk.Name), partnerYdkPath),
			new BotSeat(resolvedOpponent2Name, opp2Ydk,
				opp2Option?.WindBotExecutorHint ?? GuessExecutorHint(opp2DeckReqId, opp2Ydk.Name), opp2YdkPath));
	}
}
