using EgoPro.Backend.Content;

namespace EgoPro.Backend;

/// <summary>存档只绑定角色、约定的步骤和报酬，位置和译名随当前世界更新。领取日为 0 表示尚未结算。</summary>
public sealed record WorldCommissionProgress(string NpcId, string Plan, int Step, int Reward, int ClaimedDay = 0);

public sealed partial class EraRpgWorldService
{
    private const int MaxCommissionPayout = 1_000_000;

    private static bool ValidCommissionPlan(string? plan) =>
        plan is { Length: > 0 and <= 80 } && plan.Split('+').All(x => x is "talk" or "duel");

    private static bool CanClaimCommission(WorldCommissionProgress? entry) =>
        entry is { ClaimedDay: 0, Reward: > 0 and <= MaxCommissionPayout } &&
        ValidCommissionPlan(entry.Plan) && entry.Step == entry.Plan.Split('+').Length;

    private IEnumerable<EraUiEntryDef> CommissionOffers() => _worldContent.UiEntries
        .Where(x => x.Kind == "commission" && ValidCommissionPlan(x.Action));

    private int CommissionPayout(string id) =>
        _worldScriptEngine is not null &&
        _worldScriptEngine.TryInvokeInt("world_commission_dp", out int dp, id) &&
        dp is > 0 and <= MaxCommissionPayout ? dp : 0;

    private WorldCommissionProgress? CurrentCommission(string id)
    {
        WorldCommissionProgress? entry = _state.Commissions?.GetValueOrDefault(id);
        if (entry is null || entry.ClaimedDay > 0 && entry.ClaimedDay < _state.Day) return null;
        return entry;
    }

    private RpgNpcState? CommissionContact(WorldCommissionProgress? entry)
    {
        bool Available(RpgNpcState npc) => npc.IsUnlocked && _roomsById.ContainsKey(npc.CurrentRoomId);
        if (entry is not null)
            return _state.Npcs.Find(n => n.Id == entry.NpcId && Available(n));
        return _state.Npcs.Find(n => n.Id == _state.SelectedTargetNpcId && n.CurrentRoomId == _state.CurrentRoomId && Available(n))
            ?? _state.Npcs.Find(n => n.CurrentRoomId == _state.CurrentRoomId && Available(n))
            ?? _state.Npcs.Find(Available);
    }

    private string CommissionTitle(EraUiEntryDef offer) => _worldContent.UiText($"ui.entry.{offer.Id}.label", offer.Label);

    // 仅由已成功的世界行动调用。每个委托在一次动作内最多推进一步，群聊只统计实际参加者。
    private void AdvanceCommissions(string action, string[] participants)
    {
        if (_state.Commissions is not { Count: > 0 }) return;
        foreach (var offer in CommissionOffers())
        {
            var entry = CurrentCommission(offer.Id);
            if (entry is not { ClaimedDay: 0, Step: >= 0 } || !participants.Contains(entry.NpcId)
                || !ValidCommissionPlan(entry.Plan)) continue;
            string[] steps = entry.Plan.Split('+');
            if (entry.Step >= steps.Length || steps[entry.Step] != action) continue;

            int done = entry.Step + 1;
            _state.Commissions[offer.Id] = entry with { Step = done };
            string title = CommissionTitle(offer);
            AppendSystemEntry(done == steps.Length
                ? _worldContent.FormatText("rpg.commission.completed", ("title", title))
                : _worldContent.FormatText("rpg.commission.advanced", ("title", title), ("step", done), ("total", steps.Length)));
        }
    }

    public ExplorationActionOutcome ManageCommission(string action, string id)
    {
        lock (_sync)
        {
            var offer = CommissionOffers().FirstOrDefault(x => x.Id == id);
            if (offer is null) return FailCommand(_worldContent.UiText("rpg.commission.missing"));
            string title = CommissionTitle(offer);
            _state.Commissions ??= [];
            var entry = CurrentCommission(id);
            var npc = CommissionContact(entry);
            string message;
            switch (action)
            {
                case "accept" when entry is null && npc is not null:
                    int reward = CommissionPayout(id);
                    if (reward == 0) return FailCommand(_worldContent.UiText("rpg.commission.unavailable"));
                    _state.Commissions[id] = new(npc.Id, offer.Action, 0, reward);
                    message = _worldContent.FormatText("rpg.commission.accepted", ("title", title), ("name", CharacterName(npc)));
                    break;
                case "focus" when entry is { ClaimedDay: 0 } && !CanClaimCommission(entry) && npc is not null:
                    return MoveToRoomAndFocusTyped(npc.CurrentRoomId, npc.Id);
                case "abandon" when entry is { ClaimedDay: 0 } && !CanClaimCommission(entry):
                    _state.Commissions.Remove(id);
                    message = _worldContent.FormatText("rpg.commission.abandoned", ("title", title));
                    break;
                case "claim" when entry is not null && CanClaimCommission(entry):
                    if (_cardShop.GetEconomySummary().Coins > int.MaxValue - entry.Reward)
                        return FailCommand(_worldContent.UiText("rpg.commission.full"));
                    _state.Commissions[id] = entry with { ClaimedDay = _state.Day };
                    _cardShop.GrantStorytellerReward(entry.Reward, 0, reason: title);
                    message = _worldContent.FormatText("rpg.commission.paid", ("title", title), ("amount", entry.Reward));
                    break;
                default:
                    return FailCommand(_worldContent.UiText("rpg.commission.invalid"));
            }
            AppendSystemEntry(message);
            return CommitCommand(message);
        }
    }
}
