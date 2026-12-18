using EgoPro.Domain;
using System.Text.RegularExpressions;

namespace EgoPro.Journey;

public sealed partial class Reading(StoryPack pack, string? directory = null, bool lobby = false)
{
    public string Scene { get; private set; } = "";
    public string? OutingPlace => pack.Outings.FirstOrDefault(e => e.Scene == Scene)?.Place;
    public int Index { get; private set; }
    public Activity? Activity { get; private set; }
    public int Count => pack.Scenes[Scene].Length;
    public StoryLine Current => pack.Scenes[Scene][Index];
    public string Portrait => RolePortrait(Current.SpeakerId);

    // 单遍替换，名字本身包含的花括号不能触发第二轮插值。
    public string Render(string name, Duelist? duelist) => RenderText(Current.Text, name, duelist);

    public StoryBeat[] RenderBeats(string name, Duelist? duelist)
    {
        var beats = Current.Beats.Select(beat => beat with { Text = RenderText(beat.Text, name, duelist) }).ToArray();
        if (beats.Length == 0) return [new StoryBeat(Render(name, duelist))];

        // 计时器可以推进剧情，最后一次活动结算必须由玩家主动确认。
        if (NeedsFinalPrompt(Current, RequiresSettlement))
            return [.. beats, new StoryBeat("")];
        return beats;
    }

    private static bool NeedsFinalPrompt(StoryLine line, bool settlement) =>
        settlement && line.Beats.Length > 0 && line.Beats[^1].DelaySeconds is not null;

    private static int BeatCount(StoryLine line, bool settlement) =>
        Math.Max(1, line.Beats.Length) + (NeedsFinalPrompt(line, settlement) ? 1 : 0);

    private string RenderText(string text, string name, Duelist? duelist) => Token().Replace(text, match =>
    {
        string key = match.Groups[1].Value;
        if (key == "name") return name;
        if (key == "cocoa" && duelist != null && Activity is { Accepts: "cocoa" } drink)
            return pack.Texts[duelist.Home.CanShare(drink) ? "flat.gift_line" : "flat.cafe_line"];
        if (key == "postmatch" && pack.Challenge is { ClueActivity.Length: > 0 } table && Activity?.Id == table.ClueActivity)
        {
            string tag = duelist?.Challenge is { } last && last.ChallengeId == table.Id &&
                (last.RivalId == "" || last.RivalId == table.RivalId)
                ? last.Outcome.ToString().ToLowerInvariant() : "first";
            return pack.Texts[$"note.{table.Id}.chat_{tag}"];
        }
        if (key is "honorific" or "sibling")
        {
            var gender = (duelist?.Gender ?? EraGender.Genderless).ToString().ToLowerInvariant();
            return pack.Texts.GetValueOrDefault($"address.{key}.{gender}", name);
        }
        string? deck = key == "deck" ? duelist?.DeckId : duelist?.RivalDecks.GetValueOrDefault(key);
        return pack.Decks.FirstOrDefault(d => d.Id == deck)?.Name ?? match.Value;
    });

    [GeneratedRegex(@"\{([a-z0-9_]+)\}")]
    private static partial Regex Token();
}
