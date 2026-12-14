using EgoPro.Duel;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 玩家视图只用本席快照，和观众映射分开。位置与动作都使用协议标识。
internal sealed class PlayerPresenter(Prologue story)
{
    internal static Map Show(PlayerFeed.Update update, Prologue story)
    {
        if (update.Result is { } report) return ArenaPresenter.Result(report);
        if (update.Error is { } error) return new Map { ["error"] = error };
        var view = update.Frame is { } frame ? new PlayerPresenter(story).Project(frame) : new Map();
        if (update.Waiting is { } wait) view["waiting"] = wait;
        return view;
    }

    private readonly Dictionary<(int, string), Map> _known = [];

    private Map Card(int code, string side = "A")
    {
        if (!story.Cards.Contains(code)) return new();
        if (!_known.TryGetValue((code, side), out var item))
        {
            _known[(code, side)] = item = CardPreview.Show(story, code);
            item["effect_key"] = $"{side}:{code}";
            item["opponent"] = side == "B";
        }
        return item;
    }

    private Items Cards(IEnumerable<int> codes, string side = "A")
    {
        var items = new Items();
        foreach (var code in codes) items.Add(Card(code, side));
        return items;
    }

    private Map Project(PlayerFrame frame)
    {
        var board = frame.Board;
        var activations = new Map();
        var notes = new Items();
        foreach (var group in frame.Activations.GroupBy(e => (e.Side, e.Code)))
        {
            var (team, code) = group.Key;
            if (!story.Cards.Contains(code)) continue;
            var card = story.Cards[code];
            string key = $"{team}:{code}";
            int[] indices = [.. group.Select(e => e.Index).Where(index => index < card.Effects.Count + (card.PendulumEffect.Length == 0 ? 0 : 1))];
            if (indices.Length == 0) continue;
            activations[key] = indices;
            foreach (int index in indices)
                notes.Add(new Map { ["key"] = key, ["team"] = team, ["card"] = card.Name,
                    ["index"] = index, ["pendulum"] = index == card.Effects.Count });
        }
        return new Map
        {
            ["session"] = board.Session, ["turn"] = board.Turn, ["team"] = board.ActiveTeam,
            ["activated"] = activations, ["activation_notes"] = notes,
            ["phase"] = board.Phase, ["a"] = Side(board.TeamA, true), ["b"] = Side(board.TeamB, false),
            ["hand"] = Cards(frame.Hand), ["Grave"] = Cards(frame.Grave),
            ["Removed"] = Cards(frame.Banished), ["Extra"] = Cards(frame.Extra),
            ["OpponentGrave"] = Cards(frame.OpponentGrave, "B"),
            ["OpponentRemoved"] = Cards(frame.OpponentRemoved, "B"),
            ["prompt"] = Prompt(frame.Prompt), ["invalid"] = !string.IsNullOrEmpty(frame.Error)
        };
    }

    private Map Side(SpectatorSide side, bool owner)
    {
        Items Row(IEnumerable<SpectatorCard> cards)
        {
            var items = new Items();
            foreach (var card in cards)
                items.Add(new Map
                {
                    ["slot"] = card.Zone, ["hidden"] = card.FaceDown, ["defending"] = card.Defending,
                    ["atk"] = card.Attack, ["def"] = card.Defense,
                    ["card"] = owner || !card.FaceDown ? Card(card.Code, owner ? "A" : "B") : new Map()
                });
            return items;
        }
        return new Map
        {
            ["lp"] = side.Lp, ["hand"] = side.HandCount, ["Deck"] = side.DeckCount, ["Extra"] = side.ExtraCount,
            ["Grave"] = side.GraveCount, ["Removed"] = side.BanishedCount,
            ["MonsterZone"] = Row(side.Monsters), ["SpellZone"] = Row(side.Spells)
        };
    }

    private Map Prompt(PlayerPrompt? question)
    {
        if (question is null) return new();
        var rows = new Items();
        foreach (var item in question.Choices)
        {
            var key = item.Kind switch
            {
                "turn_order" or "rps" => $"{item.Kind}.{item.Index}",
                "position" => $"position.{item.Position}",
                _ => item.Kind
            };
            rows.Add(new Map
            {
                ["id"] = item.Index, ["kind"] = item.Kind, ["card"] = Card(item.Code, item.Side),
                ["zone"] = item.Zone, ["slot"] = item.Slot, ["side"] = item.Side,
                ["value"] = item.Value, ["alternative"] = item.Alternative,
                ["label"] = story.Pack.Texts.GetValueOrDefault("play." + key, item.Label),
                ["effect"] = item.Effect
            });
        }
        return new Map
        {
            ["id"] = question.Id, ["type"] = question.Type,
            ["min"] = question.Min, ["max"] = question.Max, ["multi"] = question.Multi,
            ["counter_type"] = question.CounterType,
            ["sum"] = question.Sum is { } sum ? new Map
            {
                ["exact"] = sum.Exact, ["target"] = sum.Target,
                ["fixed_min"] = sum.FixedMin, ["fixed_max"] = sum.FixedMax
            } : new Map(),
            ["cancel"] = question.CanCancel, ["choices"] = rows
        };
    }
}
