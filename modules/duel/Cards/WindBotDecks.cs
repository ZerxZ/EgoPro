using EgoPro.Domain;

namespace EgoPro.Duel;

/// <summary>仅解析公共 bot.conf 中的展示名称及 Deck 字段，不解释或执行命令行。</summary>
internal static class WindBotDecks
{
    internal static Dictionary<string, string> Labels(string client, string root, string locale)
    {
        var labels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            string folder = client switch
            {
                "mdpro" => locale,
                "ygopro2" => LocalClientFiles.Subfolder(root, "config"),
                _ => root
            };
            var text = LocalDeckLibrary.ReadText(Path.Combine(folder, "bot.conf"), 256 << 10);
            using var reader = new StringReader(text);
            while (reader.ReadLine() is { } line)
            {
                if (!line.StartsWith('!') || reader.ReadLine() is not { } command) continue;
                string title = line[1..].Trim();
                if (title.Length is 0 or > 90 || title.Any(char.IsControl)) continue;
                string key = DeckKey(command);
                if (key.Length > 0) labels.TryAdd(key, title);
            }
        }
        catch (Exception ex) when (LocalClientFiles.Unreadable(ex)) { /* 无名称表时使用原文件名。 */ }
        return labels;
    }

    private static string DeckKey(string command)
    {
        int start = command.IndexOf("Deck=", StringComparison.OrdinalIgnoreCase);
        if (start < 0 || (start > 0 && !char.IsWhiteSpace(command[start - 1]))) return "";
        var value = command.AsSpan(start + 5).Trim();
        if (value.IsEmpty) return "";
        if (value[0] is '"' or '\'')
        {
            int length = value[1..].IndexOf(value[0]);
            return length > 0 ? value.Slice(1, length).ToString() : "";
        }
        int end = value.IndexOfAny(' ', '\t');
        return (end < 0 ? value : value[..end]).ToString();
    }

    internal static string Title(Dictionary<string, string> labels, string stem)
    {
        string key = stem.StartsWith("AI_", StringComparison.OrdinalIgnoreCase) ? stem[3..] : stem;
        return labels.TryGetValue(key, out string? title) ? $"{title} ({key})" : stem;
    }

    internal static LocalRecipe Read(string text)
    {
        if (YdkText.Read(text, out var main, out var extra, out var side, out var pickups, out _) != null || main.Length == 0)
            throw new InvalidDataException();
        return new(main, extra, side) { Pickups = pickups };
    }
}
