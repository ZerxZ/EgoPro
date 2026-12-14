namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
    public (string Ticket, CircuitBout Bout)? ReserveCircuitSeat(string stamp, string ownedId = "")
    {
        if (RpgWorld.PrepareCircuitBout(stamp) is not { } bout) return null;
        var player = CircuitRecipe(bout.PlayerDeckId);
        var opposing = CircuitRecipe(bout.BotDeckId);
        if (player is null || opposing is null) return null;
        if (ownedId.Length > 0)
        {
            if (EligibleCircuitDeck(out _) is not { } deck || deck.DeckId != ownedId) return null;
            bout = bout with { Owned = true, PlayerDeckId = deck.DeckId };
            player = deck.ToYdkDeckData();
        }
        bout = bout with { Player = player, Opposing = opposing };
        string ticket = WorldDuels.Prepare(new WorldDuelContext { Circuit = bout });
        return ticket.Length == 0 ? null : (ticket, bout);
    }

    public (WorldDuelReturn? Duel, ExplorationActionOutcome? Circuit) TakeWorldResult(string ticket)
    {
        var result = WorldDuels.Take(ticket);
        if (result?.Context.Circuit is null) return (result, null);
        _duelBridge.SetActiveAlterSphereModifiers(null);
        return (null, RpgWorld.ResolveCircuitBout(result));
    }
}
