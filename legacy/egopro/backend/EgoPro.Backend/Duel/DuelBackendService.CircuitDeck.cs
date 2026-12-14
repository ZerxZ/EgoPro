using YGOProSharp.Core;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
    // 预览不创建卡组。预约和开局各自核实一次所属档案、实际持有量和禁限。
    private DeckEditSession? EligibleCircuitDeck(out string reason)
    {
        reason = "";
        if (!IsStoryModeOwnedCardPoolActive || string.IsNullOrEmpty(ActiveStoryDeckId) ||
            !_storyDeckWorkspace.ListAllDecks().Any(d => d.Id == ActiveStoryDeckId)) return null;
        var deck = _storyDeckWorkspace.OpenDeck(ActiveStoryDeckId);
        reason = StoryDeckWarning(deck);
        return reason.Length == 0 ? deck : null;
    }

    public (string Id, string Summary) CircuitDeckOffer()
    {
        var owned = EligibleCircuitDeck(out string warning);
        if (owned is not null)
            return (owned.DeckId, _eraContent.FormatText("circuit.own", ("name", owned.DeckName)));
        return ("", warning);
    }

    private YdkDeckData? InspectCupDeck(CircuitBout bout)
    {
        if (!RpgWorld.IsCurrentCircuitSeat(bout.Stamp) || bout.Player is null || bout.Opposing is null) return null;
        if (!bout.Owned) return bout.Player;
        var deck = EligibleCircuitDeck(out _);
        if (deck is null || deck.DeckId != bout.PlayerDeckId ||
            !deck.Main.SequenceEqual(bout.Player.Main) || !deck.Extra.SequenceEqual(bout.Player.Extra) ||
            !deck.Side.SequenceEqual(bout.Player.Side)) return null;
        return bout.Player;
    }

    // 此处只采纳当前 EraScript 快照。外部挂载缺牌时不能静默换成第一副本地牌。
    private YdkDeckData? CircuitRecipe(string id)
    {
        var deck = _eraContent.StarterDecks.FirstOrDefault(d => d.Id == id);
        if (deck is null) return null;
        try { return Content.StarterDeckBuilder.Build(deck, _eraContent.UiText($"deck.{id}.title", deck.Title), _eraContent); }
        catch (InvalidDataException) { return null; }
    }
}
