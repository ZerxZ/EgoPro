namespace EgoPro.Backend.Content;

public sealed partial class EraGameContentSnapshot
{
    // 只解析缺省选择，不改变玩家在存档中指定的本地卡组。
    public string PlayerDeckId => Project?.DefaultPlayerDeckId is { Length: > 0 } id
        ? id : StarterDecks.FirstOrDefault()?.Id ?? "";
    public string BotDeckId => Project?.DefaultBotDeckId is { Length: > 0 } id ? id : PlayerDeckId;
    public string StoryStarterDeckId => Project?.StoryStarterDeckId is { Length: > 0 } id ? id : PlayerDeckId;

    public int SignatureCard(string actor, string deck)
    {
        var ch = Characters.FirstOrDefault(c => c.Id.Equals(actor, StringComparison.OrdinalIgnoreCase));
        var preset = StarterDecks.FirstOrDefault(d => d.Id.Equals(deck, StringComparison.OrdinalIgnoreCase));
        // 换用其他预组时，档案预览随实际卡组切换。卡灵仍展示自身的关联卡。
        if (ch is { IsCardSpirit: false, PreferredDeckId.Length: > 0 } && preset is { MainCardCodes.Count: > 0 }
            && !ch.PreferredDeckId.Equals(deck, StringComparison.OrdinalIgnoreCase))
            return preset.ExtraCardCodes.FirstOrDefault(preset.MainCardCodes[0]);
        if (ch?.SignatureCard > 0) return ch.SignatureCard;
        if (ch?.LinkedCardCode > 0) return ch.LinkedCardCode;
        return preset?.MainCardCodes.FirstOrDefault() ?? 0;
    }
}
