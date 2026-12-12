using EgoPro.Backend.Scripting;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend;

public sealed record DuelMonsterTarget(string Zone, int Code, string Name, int Attack, bool Defending);
public sealed record DuelMonsterAction(string Id, string Label);
public sealed record DuelMonsterMenu(IReadOnlyList<DuelMonsterTarget> Targets, IReadOnlyList<DuelMonsterAction> Actions);

public sealed partial class DuelBackendService
{
	// Read only the monitor's already filtered snapshot. Never consume events with GetObservation here.
	private AgentObservation? MonsterTalkObservation(string sessionId, long promptId, out ActiveDuelInstance? duel)
	{
		duel = Volatile.Read(ref _activeDuel);
		if (promptId <= 0 || duel?.LatestObservation is not
		    { State: AgentSessionState.InDuel, IsObserver: false, HasPendingAction: true,
		      PendingPrompt: { PromptType: "select_idle_cmd" or "select_battle_cmd" } pending } obs ||
		    obs.SessionId != sessionId || pending.PromptId != promptId ||
		    duel.Session.GetPendingPrompt()?.PromptId != promptId)
			return null;
		return obs;
	}

	public static bool CanTalkToMonster(AgentCardView card) =>
		card is { IsHidden: false, Code: > 0, Location: "MonsterZone", Index: >= 0 and <= 6,
			Position: "FaceUpAttack" or "FaceUpDefence" or "FaceUpDefense" };

	private DuelMonsterMenu BuildMonsterMenu(AgentObservation obs, ActiveDuelInstance duel)
	{
		var targets = new List<DuelMonsterTarget>();
		foreach (var card in obs.SelfSide.MonsterZone)
		{
			if (!CanTalkToMonster(card)) continue;
			string zone = ResolveMonsterZoneKey("self", card.Index);
			var runtime = duel.PacketTracker.GetZoneRuntimeState(zone);
			_namedCards.TryGetCard(card.Code, out var named);
			int type = runtime?.RuntimeType is > 0 ? runtime.RuntimeType.Value : named?.Type ?? 0;
			if ((type & (int)CardType.Monster) == 0) continue;

			_duelBridge.TryGetCardSpirit(card.Code, out var spirit);
			string name = !string.IsNullOrWhiteSpace(spirit?.DisplayName) ? spirit.DisplayName
				: card.Name ?? named?.Name ?? card.Code.ToString();
			targets.Add(new(zone, card.Code, name, card.Attack ?? named?.Attack ?? 0, card.Position != "FaceUpAttack"));
		}

		var content = _eraContent;
		var actions = content.UiEntries
			.Where(e => e.Kind == "duel_spirit_action" && EraScriptCatalogRegistrar.IsValidEraIdentifier(e.Action))
			.OrderBy(e => e.SortOrder).DistinctBy(e => e.Action, StringComparer.OrdinalIgnoreCase)
			.Select(e => new DuelMonsterAction(e.Action, content.UiText($"ui.entry.{e.Id}.label", e.Label)))
			.ToArray();
		return new(targets, actions);
	}

	public DuelMonsterMenu? GetMonsterMenu(string sessionId, long promptId) =>
		MonsterTalkObservation(sessionId, promptId, out var duel) is { } obs ? BuildMonsterMenu(obs, duel!) : null;

	public string? TalkToMonster(string sessionId, long promptId, string zone, int code, string action)
	{
		if (MonsterTalkObservation(sessionId, promptId, out var duel) is not { } obs) return null;
		var menu = BuildMonsterMenu(obs, duel!);
		var target = menu.Targets.FirstOrDefault(t => t.Zone == zone && t.Code == code);
		if (target is null || !menu.Actions.Any(a => a.Id == action)) return null;
		return _duelBridge.MonsterReply(target, action, _playerProfile.Name, CaptureDuelEraContext(obs))
		       ?? _eraContent.FormatText("duel.spirit.fallback", ("name", target.Name));
	}
}
