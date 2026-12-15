using EgoPro.Domain;
using System.Text.RegularExpressions;

namespace EgoPro.Journey;

public sealed partial class Reading(StoryPack pack)
{
    public string Scene { get; private set; } = "";
    public int Index { get; private set; }
    public Activity? Activity { get; private set; }
    public int Count => pack.Scenes[Scene].Length;
    public StoryLine Current => pack.Scenes[Scene][Index];
    public string Portrait => pack.Rivals.FirstOrDefault(r => r.Id == Current.SpeakerId)?.Portrait ?? "";

    public Page Open(string scene, Activity? activity = null)
    {
        if (!pack.Scenes.TryGetValue(scene, out var lines) || lines.Length == 0) throw new InvalidDataException(scene);
        Scene = scene;
        Index = 0;
        Activity = activity;
        return Page.Dialogue;
    }

    public bool Next()
    {
        if (Index + 1 >= Count) return false;
        Index++;
        return true;
    }

    // 单遍替换，名字本身包含的花括号不能触发第二轮插值。
    public string Render(string name, Duelist? duelist) => RenderText(Current.Text, name, duelist);

    // 当前句可能还有尚未显示的片段，回看只收录本场景已完成的句子。
    public IEnumerable<(string Speaker, string Text)> History(string name, Duelist? duelist) =>
        pack.Scenes[Scene].Take(Index)
            .Where(line => line.IncludeInBacklog)
            .Select(line => (line.Speaker, RenderText(line.Text, name, duelist)));

    public StoryBeat[] RenderBeats(string name, Duelist? duelist)
    {
        var beats = Current.Beats.Select(beat => beat with { Text = RenderText(beat.Text, name, duelist) }).ToArray();
        if (beats.Length == 0) return [new StoryBeat(Render(name, duelist))];

        // 计时器可以推进剧情，最后一次活动结算必须由玩家主动确认。
        if (Activity is not null && Index + 1 == Count && beats[^1].DelaySeconds is not null)
            return [.. beats, new StoryBeat("")];
        return beats;
    }

    private string RenderText(string text, string name, Duelist? duelist) => Token().Replace(text, match =>
    {
        string key = match.Groups[1].Value;
        if (key == "name") return name;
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
