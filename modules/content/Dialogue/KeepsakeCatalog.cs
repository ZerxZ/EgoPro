using EgoPro.Content.Schema;
using EgoPro.Domain;
using EraScript.Ast;

namespace EgoPro.Content;

/// <summary>只接收内建动效参数。每次重读都在新的目录中检查收录号。</summary>
internal sealed class KeepsakeCatalog
{
    private static readonly string[] Fields =
        ["keepsake", "lineage", "motif", "element", "stars", "aura", "focus_x", "period", "credit"];
    private readonly Dictionary<string, string> _editions = new(StringComparer.OrdinalIgnoreCase);

    public ResidentKeepsake? Read(string path, ConfigDecl cfg, ResidentConfig r)
    {
        var fields = cfg.Entries.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        if (!fields.Overlaps(Fields) && !fields.Contains("monster")
            && !fields.Contains("full_portrait")) return null;
        foreach (var field in Fields)
            if (!fields.Contains(field))
                throw new InvalidDataException($"{path} 纪念卡缺少 set_{field}");
        if (r.Keepsake.Length is < 1 or > 12 || !char.IsAsciiLetterOrDigit(r.Keepsake[0])
            || r.Keepsake.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '-'))
            throw new InvalidDataException($"{path} 纪念卡收录号只接受 1 至 12 位英数字及连字符，需以英数字开头");
        if (string.IsNullOrWhiteSpace(r.Lineage) || r.Lineage.Length > 24 || r.Lineage.Any(char.IsControl))
            throw new InvalidDataException($"{path} lineage 需要 1 至 24 位单行文字");
        if (r.Motif is not ("fusion" or "synchro" or "ritual"))
            throw new InvalidDataException($"{path} motif 仅支持 fusion、synchro 或 ritual");
        if (r.Element is not (1 or 2 or 4 or 8 or 16 or 32 or 64) || r.Stars is < 1 or > 12)
            throw new InvalidDataException($"{path} 纪念卡需提供单一属性和 1 至 12 颗星");
        if (r.Aura.Length != 7 || r.Aura[0] != '#' || !r.Aura.Skip(1).All(char.IsAsciiHexDigit))
            throw new InvalidDataException($"{path} aura 只接受 #RRGGBB");
        if (r.FocusX is < 0 or > 100 || r.Period is < 4 or > 60)
            throw new InvalidDataException($"{path} focus_x 须为 0 至 100，period 须为 4 至 60 秒");
        if (string.IsNullOrWhiteSpace(r.Credit) || r.Credit.Length > 40 || r.Credit.Any(char.IsControl))
            throw new InvalidDataException($"{path} credit 需要 1 至 40 位单行署名");
        if (fields.Contains("monster") && r.Monster is < 90000001 or > 99999999)
            throw new InvalidDataException($"{path} monster 需要原创怪兽卡号");
        if (fields.Contains("full_portrait") && (!ContentIds.Valid(r.FullPortrait) || r.Monster == 0))
            throw new InvalidDataException($"{path} full_portrait 需要已关联的怪兽与不带扩展名的立绘 ID");
        if (!_editions.TryAdd(r.Keepsake, path))
            throw new InvalidDataException($"{path} 纪念卡收录号 {r.Keepsake} 与 {_editions[r.Keepsake]} 重复");
        return new ResidentKeepsake(r.Keepsake, r.Lineage, r.Motif, r.Element, r.Stars, r.Aura, r.FocusX, r.Period,
            r.Credit, "", r.Monster, r.FullPortrait);
    }

    public static ResidentKeepsake? BindInscription(ResidentKeepsake? card, CompiledScene scene)
    {
        if (scene.TakeText("inscription") is not { } text) return card;
        if (card is null)
            throw new InvalidDataException($"{scene.Path} @TEXT inscription 需要住民纪念卡");
        if (text.Length > 100 || text.Split('\n').Length > 2 || text.Any(c => c != '\n' && char.IsControl(c)))
            throw new InvalidDataException($"{scene.Path} @TEXT inscription 需要 1 至 100 位文字，最多两行");
        return card with { Inscription = text };
    }
}
