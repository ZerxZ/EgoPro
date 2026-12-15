using EgoPro.Duel;
using EgoPro.Journey;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class ArenaPresenter
{
    public static Items Duelists(ArenaRoster roster, PackFiles files)
    {
        var choices = new Items();
        foreach (var duelist in roster.Duelists) choices.Add(Person(duelist, files));
        return choices;
    }

    private static Map Person(ArenaDuelist duelist, PackFiles files) => new()
    {
        ["id"] = duelist.Id, ["name"] = duelist.Name, ["portrait"] = files.SceneArt(duelist.Portrait) ?? ""
    };

    public static Map Status(ArenaStatus status) => new()
    {
        ["state"] = status.State, ["waiting"] = status.Waiting.ToArray(),
        ["seconds"] = status.Seconds, ["buffered"] = status.Buffered
    };

    public static Map Show(ArenaUpdate update, Prologue run, PackFiles files)
    {
        if (update.Frame is { } frame) return Board(frame, run);
        if (update.Fault is { } fault)
        {
            var error = new Map
            {
                ["error"] = fault.Key, ["waiting"] = fault.Waiting.ToArray(), ["seconds"] = fault.Seconds
            };
            if (fault.Last is { } last) error["last"] = Board(last with { Voices = [] }, run);
            return error;
        }
        var summary = Result(update.Report!);
        var seats = new Items();
        foreach (var seat in update.Seats)
        {
            var person = Person(seat.Duelist, files);
            person["seat"] = seat.Index;
            person["deck_id"] = seat.DeckId;
            person["deck"] = seat.DeckName;
            seats.Add(person);
        }
        summary["seats"] = seats;
        return summary;
    }

    public static Map Result(DuelReport report) => new()
    {
        ["session"] = report.Session, ["first"] = report.FirstTeam,
        ["winner"] = report.Winner.ToString(), ["turn"] = report.Turns,
        ["win_type"] = report.Winner == Outcome.Draw ? "draw" :
            report.Reason switch { 1 => "lp", 2 => "draw_out", _ => "special" },
        ["summons"] = report.Summons, ["attacks"] = report.Attacks, ["chains"] = report.Chains,
        ["a_lp"] = report.TeamALp, ["b_lp"] = report.TeamBLp
    };

    private static Map Board(SpectatorFrame frame, Prologue run) => new()
    {
        ["session"] = frame.Session, ["sequence"] = frame.Sequence,
        ["turn"] = frame.Turn, ["team"] = frame.ActiveTeam, ["phase"] = frame.Phase,
        ["seat"] = frame.ActiveSeat, ["first"] = frame.FirstTeam,
        ["voices"] = Voices(frame),
        ["a"] = Side(frame.TeamA, run), ["b"] = Side(frame.TeamB, run)
    };

    private static Items Voices(SpectatorFrame frame)
    {
        var result = new Items();
        foreach (var voice in frame.Voices)
            result.Add(new Map { ["seat"] = voice.Seat, ["turn"] = voice.Turn, ["kind"] = voice.Kind });
        return result;
    }

    private static Map Side(SpectatorSide side, Prologue run)
    {
        Items Row(IEnumerable<SpectatorCard> cards)
        {
            var result = new Items();
            foreach (var card in cards)
            {
                bool visible = !card.FaceDown && card.Code > 0 && run.Cards.Contains(card.Code);
                var cell = new Map { ["slot"] = card.Zone, ["hidden"] = !visible, ["card"] = new Map(),
                    ["defending"] = card.Defending };
                if (visible)
                {
                    cell["card"] = CardPreview.Show(run, card.Code);
                    cell["atk"] = card.Attack;
                    cell["def"] = card.Defense;
                }
                result.Add(cell);
            }
            return result;
        }
        return new Map
        {
            ["lp"] = side.Lp, ["hand"] = side.HandCount, ["deck"] = side.DeckCount, ["grave"] = side.GraveCount,
            ["extra"] = side.ExtraCount, ["banished"] = side.BanishedCount,
            ["monsters"] = Row(side.Monsters), ["spells"] = Row(side.Spells)
        };
    }
}
