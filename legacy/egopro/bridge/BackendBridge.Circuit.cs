using GDict = Godot.Collections.Dictionary;
using GArray = Godot.Collections.Array;

public partial class BackendBridge
{
    public GDict circuit_view(string page)
    {
        EnsureBackendInitialized();
        var v = _service!.RpgWorld.GetCircuitView(page);
        GArray tabs = [], actions = [];
        foreach (var t in v.Tabs)
            tabs.Add(new GDict { ["id"] = t.Id, ["title"] = t.Title, ["detail"] = t.Detail, ["pending"] = t.Pending });
        foreach (var a in v.Options)
            actions.Add(new GDict { ["id"] = a.Id, ["text"] = a.Text, ["to"] = a.Destination });
        return new()
        {
            ["id"] = v.Id, ["tabs"] = tabs, ["options"] = actions, ["stamp"] = v.Stamp,
            ["date"] = v.Date, ["title"] = v.Title, ["art"] = v.Art, ["caption"] = v.Caption,
            ["speaker"] = v.Speaker, ["body"] = v.Body, ["note"] = v.Note,
            ["meter"] = v.Meter, ["value"] = v.Value, ["maximum"] = v.Maximum,
        };
    }

    public GArray circuit_history()
    {
        EnsureBackendInitialized();
        GArray rows = [];
        foreach (var row in _service!.RpgWorld.GetCircuitHistory())
            rows.Add(new GDict { ["name"] = row.Name, ["body"] = row.Message, ["date"] = row.Date, ["sent"] = row.Sent });
        return rows;
    }

    public string circuit_action(string page, string action, string stamp)
    {
        EnsureBackendInitialized();
        var result = DispatchExplorationOutcome(_service!.RpgWorld.PerformCircuitAction(page, action, stamp));
        return result.Success ? "" : result.Message;
    }

    public GDict circuit_deck_offer()
    {
        EnsureBackendInitialized();
        var offer = _service!.CircuitDeckOffer();
        return new() { ["id"] = offer.Id, ["summary"] = offer.Summary };
    }

    public GDict prepare_circuit_duel(string stamp, string ownedId = "")
    {
        EnsureBackendInitialized();
        if (_service!.ReserveCircuitSeat(stamp, ownedId) is not { } seat) return new();
        return new()
        {
            ["world_duel_ticket"] = seat.Ticket, ["player_deck_id"] = seat.Bout.PlayerDeckId,
            ["bot_deck_id"] = seat.Bout.BotDeckId, ["opponent_name"] = seat.Bout.Opponent,
            ["return_to_world"] = true, ["mode_key"] = "single_1v1", ["start_vn"] = false
        };
    }
}
