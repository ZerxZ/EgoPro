using EgoPro.Content.Schema;
using EgoPro.Domain;

namespace EgoPro.Content;

internal static class StarterRules
{
    public static void Validate(string path, DeckConfig deck)
    {
        if (string.IsNullOrWhiteSpace(deck.Title) || string.IsNullOrWhiteSpace(deck.ShortTag)
            || string.IsNullOrWhiteSpace(deck.Desc))
            throw new InvalidDataException($"{path} 卡组须提供标题、标签和描述");
        if (deck.Accent.Length != 7 || deck.Accent[0] != '#' || !deck.Accent.Skip(1).All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"{path} 强调色须使用 #RRGGBB");
        if (!Deck.ValidSize(deck.Main, deck.Extra))
            throw new InvalidDataException($"{path} 预组主卡组须有 40 张，额外最多 15 张");
        int[] cards = [.. deck.Main, .. deck.Extra];
        if (!cards.Contains(deck.Cover))
            throw new InvalidDataException($"{path} 封面卡 {deck.Cover} 未加入构筑");
        if (!Deck.ValidCopies(deck.Main, deck.Extra))
            throw new InvalidDataException($"{path} 主卡和额外不能含相同卡号，且同号合计不超过三张");
    }
}
