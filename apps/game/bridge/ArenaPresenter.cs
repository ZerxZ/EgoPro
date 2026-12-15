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

    public static Map Show(ArenaUpdate update, Prologue run, PackFiles files, LocalDuelSource? source = null, bool mixed = false)
    {
        bool PackCard(int code) => (source == null || mixed) && run.Cards.Contains(code);
        Map Project(SpectatorFrame value) => source == null ? Board(value, run) : Board(value, run, source.Card, !mixed);
        if (update.Frame is { } frame)
        {
            var view = Project(frame);
            Map Face(DuelCue cue)
            {
                if (PackCard(cue.Code)) return CardPreview.Show(run, cue.Code);
                return source?.Card(cue.Code) is { } card ? CardPreview.Show(run, card, true) : new();
            }
            view["cues"] = CuePresenter.Show(frame.Cues, Face,
                code => PackCard(code) ? run.Cards[code] : null,
                source == null ? null : source.Card);
            view["open_chain_id"] = frame.OpenChainId;
            return view;
        }
        if (update.Fault is { } fault)
        {
            var error = new Map
            {
                ["error"] = fault.Key, ["waiting"] = fault.Waiting.ToArray(), ["seconds"] = fault.Seconds
            };
            if (fault.Last is { } last) error["last"] = Project(last with { Voices = [] });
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

    internal static Map Board(SpectatorFrame frame, Prologue run, Func<int, EgoPro.Cards.CardData?>? local = null,
        bool localOnly = false) => new()
    {
        ["session"] = frame.Session, ["sequence"] = frame.Sequence,
        ["turn"] = frame.Turn, ["team"] = frame.ActiveTeam, ["phase"] = frame.Phase,
        ["seat"] = frame.ActiveSeat, ["first"] = frame.FirstTeam,
        ["voices"] = Voices(frame),
        ["a"] = Side(frame.TeamA, run, local, localOnly), ["b"] = Side(frame.TeamB, run, local, localOnly)
    };

    private static Items Voices(SpectatorFrame frame)
    {
        var result = new Items();
        foreach (var voice in frame.Voices)
            result.Add(new Map { ["seat"] = voice.Seat, ["turn"] = voice.Turn, ["kind"] = voice.Kind });
        return result;
    }

    private static Map Side(SpectatorSide side, Prologue run, Func<int, EgoPro.Cards.CardData?>? local, bool localOnly)
    {
        Items Row(IEnumerable<SpectatorCard> cards, bool monsters)
        {
            var result = new Items();
            foreach (var card in cards)
            {
                bool builtIn = !localOnly && run.Cards.Contains(card.Code);
                bool visible = !card.FaceDown && card.Code > 0 && (local != null || builtIn);
                var cell = new Map { ["slot"] = card.Zone, ["hidden"] = !visible, ["card"] = new Map(),
                    ["defending"] = card.Defending };
                if (visible)
                {
                    cell["card"] = builtIn ? CardPreview.Show(run, card.Code)
                        : local?.Invoke(card.Code) is { } external ? CardPreview.Show(run, external, true)
                        : CardPreview.PublicPlaceholder(run, card, monsters);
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
            ["monsters"] = Row(side.Monsters, true), ["spells"] = Row(side.Spells, false)
        };
    }
}
