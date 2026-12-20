using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace EgoPro.Domain;

/// <summary>中心坐标相对于完整场景图，大小相对于图高，单位均为千分之一。先摆放的物品在后层。</summary>
public sealed record RoomItem(string Id, int X, int Y, int Size)
{
    public static string PrintId(int code) => "print." + code.ToString(CultureInfo.InvariantCulture);

    public static bool CanDisplay(string id, FamilyView? family) => id switch
    {
        "memory.postcard" => !string.IsNullOrEmpty(family?.Memory),
        "memory.card" => family?.FirstCard is { Day: > 0 },
        "memory.cover" or "memory.spread" => family?.Club is { Stage: "published" },
        _ => false
    };

    public bool IsValid(SavedDeck starter, FamilyView? family = null)
    {
        if (X is < 0 or > 1000 || Y is < 0 or > 1000 || Size is < 90 or > 400) return false;
        if (Id is "plant" or "lamp" or "clock" or "whale" or "trophy" or "boat") return true;
        if (Id != null && CanDisplay(Id, family)) return true;
        // 初始卡始终属于本档。装饰只引用卡号，不占库存，也不接受本地路径。
        return Id != null && Id.StartsWith("print.", StringComparison.Ordinal) &&
            int.TryParse(Id.AsSpan(6), NumberStyles.None, CultureInfo.InvariantCulture, out var code) &&
            Id == PrintId(code) && (starter.Main.Contains(code) || starter.Extra.Contains(code));
    }
}

public sealed record RoomDesign(string Title, string Layout, string Light, ImmutableArray<RoomItem> Items)
{
    public const int ItemLimit = 8;

    public bool IsDefault() => Title == "" && Layout == "" && Light == "natural" && Items.IsEmpty;

    // 房间 ID 决定用途和通行权。只有卧室之间可借用布景，空串始终使用本房原图。
    public RoomDesign? NormalizeFor(string room, SavedDeck starter, FamilyView? family = null)
    {
        if (!HomeDay.Positions.Contains(room) || Title == null ||
            Title.Any(char.IsControl) || Title.AsSpan().ContainsAny('\u2028', '\u2029') ||
            (Layout != "" && (!HomeDay.Bedrooms.Contains(room) || !HomeDay.Bedrooms.Contains(Layout))) ||
            Light is not ("natural" or "warm" or "cool" or "dusk") ||
            Items.IsDefault || Items.Length > ItemLimit || Items.Any(item => item == null || !item.IsValid(starter, family)))
            return null;

        var title = Title.Trim();
        if (!ValidTitle(title)) return null;
        var layout = Layout == room ? "" : Layout;
        return title == Title && layout == Layout ? this : this with { Title = title, Layout = layout };
    }

    private static bool ValidTitle(string title)
    {
        // 与界面一致按 Unicode 码点计数，不能用 UTF-16 长度截断补充平面的字符。
        int count = 0;
        bool visible = false;
        foreach (Rune rune in title.EnumerateRunes())
        {
            if (++count > 10 || rune == Rune.ReplacementChar) return false;
            var category = Rune.GetUnicodeCategory(rune);
            if (category == UnicodeCategory.Format && rune.Value is not (0x200C or 0x200D)) return false;
            if (!Rune.IsWhiteSpace(rune) && category is not (UnicodeCategory.Format or UnicodeCategory.NonSpacingMark))
                visible = true;
        }
        return count == 0 || visible;
    }
}
