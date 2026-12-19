using System.Globalization;
using System.Buffers.Binary;
using System.Text;
using EgoPro.Domain;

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

    public static string? Read(string text, out DraftRecipe recipe, out int errorLine)
    {
        recipe = default;
        errorLine = 0;
        if (text.Length > 65536) return "error.draft_ydk";
        var trimmed = text.TrimStart('\uFEFF').Trim();
        if (trimmed.StartsWith("ydke://", StringComparison.OrdinalIgnoreCase)) return Decode(trimmed[7..], out recipe);
        if (YdkText.Read(text, out var main, out var extra, out var side, out var pickups, out errorLine) is { } error)
            return error;
        recipe = new([.. main], [.. extra], [.. side]) { Pickups = [.. pickups] };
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
