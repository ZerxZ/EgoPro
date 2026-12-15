using EgoPro.Cards;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

internal static class CardPreview
{
    internal const string Trim = PackFiles.Root + "art/scenes/astral_frame.png";

    internal static string FullPath(CardData card, string portrait) =>
        $"{PackFiles.Mods}{card.AddonId}/art/scenes/{portrait}.png";

    internal static Map Show(Prologue run, int id) => Show(run, run.Cards[id], false);

    internal static Map Show(Prologue run, CardData card, bool external)
    {
        int id = card.Id;
        var text = run.Pack.Texts;
        string description = external ? card.Effects.FirstOrDefault() ?? "" : card.Desc;
        string stats = text["card." + card.Format].Replace("{level}", card.Level.ToString())
            .Replace("{atk}", card.Atk < 0 ? "?" : card.Atk.ToString()).Replace("{def}", card.Def < 0 ? "?" : card.Def.ToString());
        string frame = card.Type switch
        {
            _ when card.Format is "spell" or "trap" => card.Format,
            var type when (type & 0x4000000) != 0 => "link",
            var type when (type & 0x800000) != 0 => "rank",
            var type when (type & 0x2000) != 0 => "synchro",
            var type when (type & 0x40) != 0 => "fusion",
            var type when (type & 0x80) != 0 => "ritual",
            var type when (type & 0x10) != 0 => "normal",
            _ => "monster"
        };
        string attr = card.Format is "spell" or "trap" ? card.Format : card.Attribute.ToString();
        string[] tags = Traits(card, frame, text);
        var preview = new Map
        {
            ["id"] = id, ["print"] = card.Print, ["credit"] = card.Credit,
            ["name"] = card.Name, ["description"] = description, ["stats"] = stats,
            ["link_directions"] = Directions(card.LinkMarkers, text),
            ["link_markers"] = card.LinkMarkers, ["left_scale"] = card.LeftScale, ["right_scale"] = card.RightScale,
            ["pendulum_effect"] = card.PendulumEffect, ["pendulum_index"] = card.Effects.Count,
            ["materials"] = card.Materials, ["restriction"] = card.Restriction,
            ["printed"] = external ? card.Effects.ToArray() : card.Effects.Select(rule => rule.Replace("{requirement}",
                    card.Requirement.Length == 0 ? "" : card.Requirement + "\n")
                .Replace("{resolution}", card.Resolution)).ToArray(),
            ["effects"] = external ? Array.Empty<string>() : Sections(card, text), ["quick"] = frame == "spell" && (card.Type & 0x10000) != 0,
            ["art"] = external ? "" : Presenter.CardArt(run.Cards, id), ["format"] = card.Format, ["type"] = card.Type,
            ["atk"] = card.Atk, ["def"] = card.Def, ["level"] = card.Level,
            ["frame"] = frame, ["pendulum"] = (card.Type & 0x1000000) != 0, ["trim"] = Trim, ["attribute"] = card.Attribute, ["race"] = card.Race,
            ["attribute_text"] = text.GetValueOrDefault("design.attr." + attr, ""),
            ["class_text"] = string.Join(text["design.sep"], tags), ["tags"] = tags,
            ["level_text"] = frame == "link" ? $"LINK-{card.Level}" : card.Level == 0 ? "" : text[frame == "rank" ? "design.rank" : "design.level"]
                .Replace("{n}", card.Level.ToString())
        };
        if (!external && run.Cards.FullArt(id) is { } art)
            preview["full_art"] = new Map
            {
                ["portrait"] = FullPath(card, art.FullPortrait), ["motif"] = art.Motif,
                ["aura"] = art.Aura, ["period"] = art.Period
            };
        return preview;
    }

    private static string Directions(int markers, IReadOnlyDictionary<string,string> text)
    {
        if (markers == 0) return "";
        return string.Join(text["design.sep"], Enumerable.Range(0, 9)
            .Where(i => i != 4 && (markers & (1 << i)) != 0).Select(i => text[$"design.arrow.{i}"]));
    }

    private static string[] Sections(CardData card, IReadOnlyDictionary<string,string> text)
    {
        string requirement = card.Requirement.Length == 0 ? "" :
            text["design.clause"].Replace("{text}", card.Requirement) + "\n";
        string outcome = text["design.outcome"].Replace("{text}", card.Resolution);
        return [.. card.Effects.Select(rule => rule.Replace("{requirement}", requirement)
            .Replace("{resolution}", outcome))];
    }

    private static string[] Traits(CardData card, string frame, IReadOnlyDictionary<string,string> text)
    {
        if (frame is "spell" or "trap")
        {
            string kind = (card.Type & 0x1f0080) switch
            {
                0x80 => "ritual_spell", 0x10000 => "quick", 0x20000 => "continuous_" + frame,
                0x40000 => "equip", 0x80000 => "field", 0x100000 => "counter", _ => frame
            };
            return [text["design." + kind]];
        }
        var parts = new List<string>();
        if (text.TryGetValue($"design.race.{card.Race}", out var race)) parts.Add(race);
        if (frame is not ("monster" or "normal")) parts.Add(text["design." + (frame == "rank" ? "rank_card" : frame)]);
        if ((card.Type & 0x1000000) != 0) parts.Add(text["design.pendulum"]);
        if ((card.Type & 0x1000) != 0) parts.Add(text["design.tuner"]);
        parts.Add(text[(card.Type & 0x20) != 0 ? "design.effect" : "design.normal"]);
        return [.. parts];
    }
}
