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
    public string Render(string name, Duelist? duelist) => Token().Replace(Current.Text, match =>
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
