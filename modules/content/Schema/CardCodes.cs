using EraScript.Ast;
using EraScript.Config;

namespace EgoPro.Content.Schema;

// 生成器注册数组语法。从字面量逐项读取才能在转换前检查范围并保留顺序和同名复数。
internal static class CardCodes
{
    public static List<int> Read(string path, ConfigDecl cfg, string key, bool optional = false)
    {
        var fields = cfg.Entries.Where(entry => entry.Key == key).ToArray();
        if (fields.Length == 0 && optional) return [];
        if (fields.Length != 1 || fields[0].Value is not ArrayLiteralExpr array)
            throw new InvalidDataException($"{path} 请提供一份 set_{key} 卡号数组");
        var cards = new List<int>(array.Elements.Count);
        foreach (var item in array.Elements)
        {
            if (item.IsSpread || !EraConfigAstReader.TryReadLong(item.Expression, out long code)
                || code is <= 0 or > int.MaxValue)
                throw new InvalidDataException($"{path} {key} 的卡号须为有效正整数");
            cards.Add((int)code);
        }
        return cards;
    }
}
