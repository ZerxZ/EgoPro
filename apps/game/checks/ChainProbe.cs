#if TOOLS
using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Duel;
using EgoPro.Journey;
using Godot;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game.Checks;

/// <summary>仅供编辑器隔离验收。借用正式文案和插画，演练牌库、应答队列与大厅互不共享。</summary>
public partial class ChainProbe : Node
{
    private PlayerFeed? _feed;
    private Prologue? _story;

    public void Begin(string exercise)
    {
        string? slots = System.Environment.GetEnvironmentVariable("EGOPRO_GAME_SLOTS");
        if (string.IsNullOrWhiteSpace(slots) || _feed != null)
            throw new InvalidOperationException("原生演练需要独立的验收目录与房间");
        var (files, decks) = exercise switch
        {
            "chain" => ChainExercise.Create(),
            "control" => ControlExercise.Create(),
            "battle" => BattleExercise.Create(),
            "guard" => GuardExercise.Create(),
            _ => throw new ArgumentOutOfRangeException(nameof(exercise))
        };
        var pack = PackReader.Load(new PackFiles().Sources);
        _story = new Prologue(pack, new CardBook(files, decks), slots);
        _feed = exercise == "guard"
            ? new PlayerFeed(files, decks, ["player", "ally", "passive", "passive"], PartnerMode.Guard)
            : new PlayerFeed(files, decks, "player", "passive");
    }

    public Map ReadPartner() => _story != null && _feed?.Recipe is { } recipe
        ? new ScoutPresenter(_story).Show(_feed.Partner ?? new SeatCards(1, [], -1, false), recipe) : new();

    public Map ReadSeat() => _story != null && _feed?.Read() is { } next
        ? PlayerPresenter.Show(next, _story) : new();

    public bool Respond(string session, long prompt, int[] choices) =>
        _feed?.Respond(new PlayerReply(session, prompt, choices)) == true;

    public void LeaveSeat()
    {
        _feed?.Dispose();
        _feed = null;
        _story = null;
    }

    public override void _ExitTree() => LeaveSeat();
}
#endif
