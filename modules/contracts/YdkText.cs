using System.Globalization;

namespace EgoPro.Domain;

/// <summary>统一解析标准 YDK 三区、封面空位与常见客户端外观扩展，不放宽卡号及分区顺序校验。</summary>
public static class YdkText
{
    public const int MainLimit = 60;
    public const int ExtraLimit = 15;
    public const int SideLimit = 15;
    public const int PickupLimit = 3;

    public static string? Read(string text, out int[] main, out int[] extra, out int[] side, out int[] pickups,
        out int errorLine)
    {
        errorLine = 0;
        main = [];
        extra = [];
        side = [];
        pickups = [];
        if (text == null || text.Length > 65536) return "error.draft_ydk";

        var mainCards = new List<int>();
        var extraCards = new List<int>();
        var sideCards = new List<int>();
        var picks = new List<int>(PickupLimit);
        List<int>? zone = null;
        string? extension = null;
        int slots = 0;
        int slotLimit = 0;
        HashSet<string>? seenExtensions = null;

        foreach (var raw in text.AsSpan().TrimStart('\uFEFF').EnumerateLines())
        {
            errorLine++;
            var line = raw.Trim();
            if (line.IsEmpty) continue;

            if (zone == null)
            {
                if (IsCreatorHeader(line)) continue;
                if (line.Equals("#main", StringComparison.OrdinalIgnoreCase))
                {
                    zone = mainCards;
                    continue;
                }
                return "error.draft_ydk";
            }

            if (extension == null)
            {
                if (zone == mainCards && line.Equals("#extra", StringComparison.OrdinalIgnoreCase))
                {
                    zone = extraCards;
                    continue;
                }
                if ((zone == mainCards || zone == extraCards) && line.Equals("!side", StringComparison.OrdinalIgnoreCase))
                {
                    zone = sideCards;
                    continue;
                }
            }

            if (TryReadExtensionHeader(line, out string? tag, out int maxSlots))
            {
                if (!(seenExtensions ??= new(StringComparer.Ordinal)).Add(tag!))
                    return "error.draft_ydk";
                extension = tag;
                slots = 0;
                slotLimit = maxSlots;
                continue;
            }

            if (extension != null)
            {
                if (slots >= slotLimit || line[0] != '#' || (line.Length > 1 && line[1] == '#'))
                    return "error.draft_ydk";
                slots++;
                if (line.Length == 1) continue;
                if (!int.TryParse(line[1..], NumberStyles.None, CultureInfo.InvariantCulture, out int value) ||
                    (value == 0 && line.Length != 2))
                    return "error.draft_ydk";
                if (extension == "pickup" && value > 0)
                {
                    if ((!mainCards.Contains(value) && !extraCards.Contains(value)) || picks.Contains(value))
                        return "error.draft_ydk";
                    picks.Add(value);
                }
                continue;
            }

            if (!int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id <= 0)
                return "error.draft_ydk";
            zone.Add(id);
            if (mainCards.Count > MainLimit || extraCards.Count > ExtraLimit || sideCards.Count > SideLimit)
                return "error.draft_full";
        }

        errorLine = 0;
        if (mainCards.Count + extraCards.Count + sideCards.Count == 0) return "error.draft_ydk";
        main = [.. mainCards];
        extra = [.. extraCards];
        side = [.. sideCards];
        pickups = [.. picks];
        return null;
    }

    private static bool IsCreatorHeader(ReadOnlySpan<char> line) =>
        line.Equals("#created by", StringComparison.OrdinalIgnoreCase) ||
        line.StartsWith("#created by ", StringComparison.OrdinalIgnoreCase);

    private static bool TryReadExtensionHeader(ReadOnlySpan<char> line, out string? tag, out int maxSlots)
    {
        tag = null;
        maxSlots = 0;
        if (line.IsEmpty || line[0] != '#') return false;
        if (line.Equals("#pickup", StringComparison.OrdinalIgnoreCase))
        {
            tag = "pickup";
            maxSlots = PickupLimit;
            return true;
        }
        if (line.Equals("#case", StringComparison.OrdinalIgnoreCase) ||
            line.Equals("#protector", StringComparison.OrdinalIgnoreCase) ||
            line.Equals("#field", StringComparison.OrdinalIgnoreCase) ||
            line.Equals("#grave", StringComparison.OrdinalIgnoreCase) ||
            line.Equals("#stand", StringComparison.OrdinalIgnoreCase) ||
            line.Equals("#mate", StringComparison.OrdinalIgnoreCase))
        {
            tag = line[1..].ToString().ToLowerInvariant();
            maxSlots = 1;
            return true;
        }
        if (line.StartsWith("###", StringComparison.Ordinal))
        {
            if (line.StartsWith("####", StringComparison.Ordinal) || !ValidFooterToken(line[3..]))
                return false;
            tag = "###";
            return true;
        }
        if (line.StartsWith("##", StringComparison.Ordinal))
        {
            if (!ValidFooterToken(line[2..])) return false;
            tag = "##";
            return true;
        }
        return false;
    }

    private static bool ValidFooterToken(ReadOnlySpan<char> value)
    {
        if (value.Length > 64) return false;
        foreach (char c in value)
            if (char.IsControl(c) || char.IsWhiteSpace(c)) return false;
        return true;
    }
}
