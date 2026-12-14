using WindBot.Game.AI;

namespace EgoPro.Backend;

/// <summary>WindBot 遇到未知名称会挑选随机卡组的策略。选 YDK 与选策略分开，四席使用同一解析规则。</summary>
internal static class DuelBotStrategy
{
    internal const string General = "Lucky";

    internal static string Resolve(DeckOptionInfo? option, string? deckId, string? deckName)
    {
        if (option?.SourceKind == "builtin" || deckId?.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase) == true)
            return General;

        var registered = DecksManager.GetRegisteredDecks();
        string? key = deckId is null ? null : deckId[(deckId.IndexOf(':') + 1)..];
        foreach (var candidate in new[] { option?.WindBotExecutorHint, key, deckName })
        {
            if (string.IsNullOrWhiteSpace(candidate)) continue;
            var match = registered.FirstOrDefault(entry =>
                string.Equals(entry.Name, candidate, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(entry.File, candidate, StringComparison.OrdinalIgnoreCase));
            if (match is not null) return match.Name;
        }

        return General;
    }
}
