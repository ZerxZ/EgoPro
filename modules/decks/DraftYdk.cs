using System.Globalization;
using System.Buffers.Binary;
using System.Text;

namespace EgoPro.Decks;

/// <summary>YDK 保留封面展示卡，YDKE 只含三个卡组分区。</summary>
internal static class DraftYdk
{
    public static string Write(DraftRecipe recipe)
    {
        var text = new StringBuilder("#created by EgoPro\n");
        WriteZone("#main", recipe.Main);
        WriteZone("#extra", recipe.Extra);
        WriteZone("!side", recipe.Side);
        if (recipe.Pickups.Length > 0)
        {
            text.Append("#pickup\n");
            foreach (int id in recipe.Pickups) text.Append('#').Append(id.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
        return text.ToString();

        void WriteZone(string header, IEnumerable<int> cards)
        {
            text.Append(header).Append('\n');
            foreach (int id in cards) text.Append(id.ToString(CultureInfo.InvariantCulture)).Append('\n');
        }
    }

    public static string? Read(string text, out DraftRecipe recipe)
    {
        recipe = default;
        if (text.Length > 65536) return "error.draft_ydk";
        text = text.TrimStart('\uFEFF').Trim();
        if (text.StartsWith("ydke://", StringComparison.OrdinalIgnoreCase)) return Decode(text[7..], out recipe);
        var main = new List<int>();
        var extra = new List<int>();
        var side = new List<int>();
        var picks = new List<int>(3);
        List<int>? zone = null;
        foreach (var raw in text.AsSpan().TrimStart('\uFEFF').EnumerateLines())
        {
            var line = raw.Trim();
            if (line.IsEmpty || line.StartsWith("#created by ", StringComparison.OrdinalIgnoreCase)) continue;
            if (zone == null && line.Equals("#main", StringComparison.OrdinalIgnoreCase)) zone = main;
            else if (zone == main && line.Equals("#extra", StringComparison.OrdinalIgnoreCase)) zone = extra;
            else if ((zone == main || zone == extra) && line.Equals("!side", StringComparison.OrdinalIgnoreCase)) zone = side;
            else if (zone == side && line.Equals("#pickup", StringComparison.OrdinalIgnoreCase)) zone = picks;
            else if (zone == picks)
            {
                if (picks.Count == 3 || line[0] != '#' ||
                    !int.TryParse(line[1..], NumberStyles.None, CultureInfo.InvariantCulture, out int pick) ||
                    (!main.Contains(pick) && !extra.Contains(pick)) || picks.Contains(pick)) return "error.draft_ydk";
                picks.Add(pick);
            }
            else
            {
                if (zone == null || !int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out int id) ||
                    id <= 0) return "error.draft_ydk";
                zone.Add(id);
                if (main.Count > DraftRecipe.MainLimit || extra.Count > DraftRecipe.ExtraLimit ||
                    side.Count > DraftRecipe.SideLimit) return "error.draft_full";
            }
        }
        if (main.Count + extra.Count + side.Count == 0) return "error.draft_ydk";
        recipe = new([.. main], [.. extra], [.. side]) { Pickups = [.. picks] };
        return null;
    }

    public static string Encode(DraftRecipe recipe)
    {
        static string Zone(IReadOnlyList<int> cards)
        {
            byte[] data = new byte[cards.Count * 4];
            for (int i = 0; i < cards.Count; i++)
                BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(i * 4), cards[i]);
            return Convert.ToBase64String(data);
        }
        return $"ydke://{Zone(recipe.Main)}!{Zone(recipe.Extra)}!{Zone(recipe.Side)}!";
    }

    private static string? Decode(string body, out DraftRecipe recipe)
    {
        recipe = default;
        string[] fields = body.Split('!', 4);
        if (fields.Length != 4 || fields[3] != "") return "error.draft_ydk";
        var cards = new int[3][];
        Span<byte> data = stackalloc byte[DraftRecipe.MainLimit * 4];
        for (int i = 0; i < cards.Length; i++)
        {
            if (!Convert.TryFromBase64String(fields[i], data, out int size) || size % 4 != 0)
                return "error.draft_ydk";
            cards[i] = new int[size / 4];
            for (int j = 0; j < cards[i].Length; j++)
                cards[i][j] = BinaryPrimitives.ReadInt32LittleEndian(data[(4 * j)..]);
        }
        if (cards.All(c => c.Length == 0)) return "error.draft_ydk";
        recipe = new([.. cards[0]], [.. cards[1]], [.. cards[2]]);
        return null;
    }
}
