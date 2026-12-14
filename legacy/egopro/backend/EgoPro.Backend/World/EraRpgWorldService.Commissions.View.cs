using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    public Dictionary<string, object?> GetCommissionView()
    {
        lock (_sync)
        {
            return new()
            {
                ["day"] = _state.Day,
                ["coins"] = _cardShop.GetEconomySummary().Coins,
                ["entries"] = CommissionOffers().OrderBy(x => x.SortOrder).Select(CommissionRow).ToArray()
            };
        }
    }

    private Dictionary<string, object?> CommissionRow(EraUiEntryDef offer)
    {
        var entry = CurrentCommission(offer.Id);
        var npc = CommissionContact(entry);
        string[] steps = (entry?.Plan ?? offer.Action).Split('+');
        int step = entry?.Step ?? 0;
        int reward = entry?.Reward ?? CommissionPayout(offer.Id);
        string state = entry switch
        {
            { ClaimedDay: > 0 } => "claimed",
            _ when reward is <= 0 or > MaxCommissionPayout || step < 0 || step > steps.Length ||
                entry is not null && !ValidCommissionPlan(entry.Plan) => "blocked",
            _ when CanClaimCommission(entry) => "ready",
            _ when npc is null => "blocked",
            null => "open",
            _ => "active",
        };
        RpgRoomDef? room = npc is null ? null : _roomsById[npc.CurrentRoomId];
        return new()
        {
            ["id"] = offer.Id,
            ["title"] = CommissionTitle(offer),
            ["detail"] = _worldContent.UiText($"ui.entry.{offer.Id}.detail", offer.Detail),
            ["npc"] = entry?.NpcId ?? npc?.Id ?? "",
            ["name"] = npc is null ? _worldContent.UiText("rpg.commission.away") : CharacterName(npc),
            ["location"] = room is null ? "" : _worldContent.FormatText("rpg.commission.place",
                ("district", GetDistrictInternal(room.DistrictId).Name), ("room", room.Name)),
            ["here"] = room?.Id == _state.CurrentRoomId,
            ["status"] = state,
            ["can_abandon"] = entry?.ClaimedDay == 0 && state != "ready",
            ["step"] = Math.Clamp(step, 0, steps.Length),
            ["total"] = steps.Length,
            ["objectives"] = steps.Select(x => x == "talk" ? _worldContent.UiText("rpg.commission.talk")
                : _worldContent.UiText("rpg.commission.duel")).ToArray(),
            ["reward"] = reward is > 0 and <= MaxCommissionPayout ? reward : 0
        };
    }
}
