using YGOProSharp.Core;

namespace EgoPro.Backend.Content;

/// <summary>工程预组在导出为 YDK 之前检查三个区域。已有外部卡组仍由对应赛制校验。</summary>
internal static class StarterDeckBuilder
{
    internal static YdkDeckData Build(EraStarterDeckDef preset, string name, EraGameContentSnapshot content)
    {
        var names = content.Cards.ToDictionary(c => c.Id, c => c.Name.Trim());
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (int code in preset.MainCardCodes.Concat(preset.ExtraCardCodes).Concat(preset.SideCardCodes))
        {
            string key = names.TryGetValue(code, out var title) && title.Length > 0 ? title : $"#{code}";
            int count = counts.GetValueOrDefault(key) + 1;
            if (count > 3) throw new InvalidDataException($"{preset.Id} 的「{key}」在主、额外和副卡组合计超过 3 张");
            counts[key] = count;
        }
        return new YdkDeckData(name, [..preset.MainCardCodes], [..preset.ExtraCardCodes], [..preset.SideCardCodes], []);
    }
}
