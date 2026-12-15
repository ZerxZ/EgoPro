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
        if (update.Fault is { } fault)
        {
            var presenter = new PlayerPresenter(story);
            var last = fault.Last is { } board ? new Map
            {
                ["session"] = board.Session, ["turn"] = board.Turn, ["team"] = board.ActiveTeam,
                ["phase"] = board.Phase, ["local_seat"] = fault.LocalSeat, ["opponent_seat"] = fault.OpponentSeat,
                ["a"] = presenter.Side(board.TeamA, true, true), ["b"] = presenter.Side(board.TeamB, false, true)
            } : new Map();
            return new Map { ["error"] = fault.Key, ["last"] = last };
        }
        var view = update.Frame is { } frame ? new PlayerPresenter(story).Project(frame) : new Map();
        if (update.Waiting is { } wait) view["waiting"] = wait;
        return view;
    }

    private readonly Dictionary<(int Code, string Side, long Instance), Map> _known = [];
    private readonly Map _activated = new();
    private readonly Dictionary<(string Side, string Zone, int Slot, int Code), long> _display = [];
    private readonly Dictionary<(string Side, string Zone, int Slot, int Code), long> _protocol = [];

    private Map Card(int code, string side, long instance = 0)
    {
        if (!story.Cards.Contains(code)) return new();
        var key = (code, side, instance);
        if (_known.TryGetValue(key, out var item)) return item;
        _known[key] = item = CardPreview.Show(story, code);
        item["opponent"] = side == "B";
        if (instance > 0 && _activated.ContainsKey(instance)) item["effect_key"] = instance;
        return item;
    }

    private Items Cards(IEnumerable<int> codes, string zone, string side = "A")
    {
        var items = new Items();
        foreach (var code in codes)
            items.Add(Card(code, side, _display.GetValueOrDefault((side, zone, items.Count, code))));
        return items;
    }

    private void Effects(PlayerFrame frame)
    {
        foreach (var id in frame.Instances)
        {
            _display[(id.Side, id.Zone, id.DisplaySlot, id.Code)] = id.Instance;
            _protocol[(id.Side, id.Zone, id.Slot, id.Code)] = id.Instance;
        }
        var marks = new Dictionary<long, HashSet<int>>();
        foreach (var effect in frame.Activations)
        {
            if (!story.Cards.Contains(effect.Code)) continue;
            var card = story.Cards[effect.Code];
            int index = effect.Index;
            if (index < 0 || index >= card.Effects.Count + (card.PendulumEffect.Length == 0 ? 0 : 1)) continue;
            if (effect.Instance > 0)
            {
                if (!marks.TryGetValue(effect.Instance, out var used)) marks[effect.Instance] = used = [];
                used.Add(index);
            }
        }
        foreach (var (instance, indices) in marks) _activated[instance] = indices.Order().ToArray();
    }

    private Items Timeline(PlayerFrame frame)
    {
        var items = new Items();
        foreach (var cue in frame.Cues)
        {
            int index = cue.Activation?.Index ?? -1;
            bool pendulum = false;
            if (index >= 0)
            {
                if (!story.Cards.Contains(cue.Code)) continue;
                var data = story.Cards[cue.Code];
                pendulum = index == data.Effects.Count && data.PendulumEffect.Length > 0;
                if (!pendulum && index >= data.Effects.Count) continue;
            }
            items.Add(new Map
            {
                ["kind"] = cue.Kind, ["side"] = cue.Side, ["zone"] = cue.Zone, ["slot"] = cue.Slot,
                ["chain_id"] = cue.ChainId, ["destination_side"] = cue.DestinationSide,
                ["resolving"] = cue.ResolvingLink, ["finished"] = cue.FinishedLinks.ToArray(),
                ["destination"] = cue.Destination, ["link"] = cue.Link, ["amount"] = cue.Amount,
                ["target_slot"] = cue.TargetSlot, ["index"] = index, ["pendulum"] = pendulum,
                ["target_defending"] = cue.TargetDefending,
                ["defender"] = cue.TargetCode > 0 && story.Cards.Contains(cue.TargetCode)
                    ? story.Cards[cue.TargetCode].Name : "",
                ["card"] = Card(cue.Code, cue.Side, cue.Activation?.Instance ?? 0)
            });
        }
        return items;
    }

    private Map Project(PlayerFrame frame)
    {
        var board = frame.Board;
        Effects(frame);
        return new Map
        {
            ["session"] = board.Session, ["turn"] = board.Turn, ["team"] = board.ActiveTeam,
            ["local_seat"] = frame.LocalSeat, ["opponent_seat"] = frame.OpponentSeat,
            ["reviewing"] = frame.Reviewing, ["manual"] = frame.Manual, ["proposal"] = frame.Proposal.ToArray(),
            ["opening"] = frame.Opening is { } hands ? new Map
            {
                ["mine"] = hands.Mine, ["opponent"] = hands.Opponent, ["outcome"] = hands.Outcome
            } : new Map(),
            ["activated"] = _activated, ["cues"] = Timeline(frame), ["open_chain_id"] = frame.OpenChainId,
            ["phase"] = board.Phase, ["a"] = Side(board.TeamA, true), ["b"] = Side(board.TeamB, false),
            ["hand"] = Cards(frame.Hand, "Hand"), ["Grave"] = Cards(frame.Grave, "Grave"),
            ["Removed"] = Cards(frame.Banished, "Removed"), ["Extra"] = Cards(frame.Extra, "Extra"),
            ["OpponentGrave"] = Cards(frame.OpponentGrave, "Grave", "B"),
            ["OpponentRemoved"] = Cards(frame.OpponentRemoved, "Removed", "B"),
            ["prompt"] = Prompt(frame), ["invalid"] = !string.IsNullOrEmpty(frame.Error)
        };
    }

    private Map Side(SpectatorSide side, bool owner, bool publicOnly = false)
    {
        string team = owner ? "A" : "B";
        Items Row(string zone, IEnumerable<SpectatorCard> cards)
        {
            var items = new Items();
            foreach (var card in cards)
            {
                if (publicOnly && card.FaceDown)
                {
                    items.Add(new Map { ["slot"] = card.Zone, ["hidden"] = true,
                        ["defending"] = card.Defending, ["card"] = new Map() });
                    continue;
                }
                items.Add(new Map
                {
                    ["slot"] = card.Zone, ["hidden"] = card.FaceDown, ["defending"] = card.Defending,
                    ["atk"] = card.Attack, ["def"] = card.Defense,
                    ["card"] = owner || !card.FaceDown ? Card(card.Code, team,
                        _display.GetValueOrDefault((team, zone, card.Zone, card.Code))) : new Map()
                });
            }
            return items;
        }
        return new Map
        {
            ["lp"] = side.Lp, ["hand"] = side.HandCount, ["Deck"] = side.DeckCount, ["Extra"] = side.ExtraCount,
            ["Grave"] = side.GraveCount, ["Removed"] = side.BanishedCount,
            ["MonsterZone"] = Row("MonsterZone", side.Monsters), ["SpellZone"] = Row("SpellZone", side.Spells)
        };
    }

    private Map Prompt(PlayerFrame frame)
    {
        if (frame.Prompt is not { } question) return new();
        var rows = new Items();
        foreach (var item in question.Choices)
        {
            var key = item.Kind switch
            {
                "turn_order" or "rps" => $"{item.Kind}.{item.Index}",
                "position" => $"position.{item.Position}",
                _ => item.Kind
            };
            var card = Card(item.Code, item.Side, _protocol.GetValueOrDefault((item.Side, item.Zone, item.Slot, item.Code)));
            int index = item.EffectIndex;
            string effect = item.Effect;
            if (index >= 0 && card.Count > 0)
            {
                string[] rules = card["effects"].AsStringArray();
                if (index < rules.Length) effect = rules[index];
                else if (index == rules.Length && card["pendulum_effect"].AsString().Length > 0)
                    effect = card["pendulum_effect"].AsString();
                else index = -1;
            }
            else index = -1;
            string label = item.Kind switch
            {
                "number" => item.Label,
                "option" => !string.IsNullOrWhiteSpace(effect) ? effect :
                    story.Pack.Texts["duel.option"].Replace("{n}", (item.Index + 1).ToString()),
                _ => story.Pack.Texts.GetValueOrDefault("play." + key, item.Label)
            };
            var row = new Map
            {
                ["id"] = item.Index, ["kind"] = item.Kind, ["card"] = card,
                ["zone"] = item.Zone, ["slot"] = item.Slot, ["side"] = item.Side,
                ["position"] = item.Position,
                ["value"] = item.Value, ["alternative"] = item.Alternative,
                ["label"] = label, ["effect"] = effect, ["effect_index"] = index
            };
            if (item.Index == frame.Suggested && frame.SharedCost is { } cost)
                row["lp_preview"] = new Map
                {
                    ["kind"] = cost.Half ? "half" : "fixed", ["before"] = cost.Before,
                    ["amount"] = cost.Amount, ["after"] = cost.After
                };
            rows.Add(row);
        }
        return new Map
        {
            ["id"] = question.Id, ["type"] = question.Type,
            ["resolving_card"] = question.ResolvingEffect is { } source ? Card(source.Code, source.Side, source.Instance) : new Map(),
            ["resolving_index"] = question.ResolvingEffect?.Index ?? -1,
            ["free_chain"] = question.FreeChainWindow == true,
            ["purpose"] = question.Purpose,
            ["min"] = question.Min, ["max"] = question.Max, ["multi"] = question.Multi,
            ["counter_type"] = question.CounterType,
            ["sum"] = question.Sum is { } sum ? new Map
            {
                ["exact"] = sum.Exact, ["target"] = sum.Target,
                ["locked"] = sum.Fixed.Length
            } : new Map(),
            ["cancel"] = question.CanCancel, ["choices"] = rows
        };
    }
}
