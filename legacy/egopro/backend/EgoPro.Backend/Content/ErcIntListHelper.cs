using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

/// <summary>
/// 辅助读取 <c>EraConfigGenerator</c> 之外的整数列表（如卡组卡密列表、指定素材卡号列表）。
/// </summary>
internal static class ErcIntListHelper
{
    public static void ApplyIntList(List<int> target, CollectionOp op, EraExpr expr)
    {
        var items = ReadInts(expr);
        switch (op)
        {
            case CollectionOp.Set:
                target.Clear();
                target.AddRange(items);
                break;
            case CollectionOp.Add:
                target.AddRange(items);
                break;
            case CollectionOp.Remove:
                foreach (int v in items)
                    target.Remove(v);
                break;
        }
    }

    public static List<int> ReadInts(EraExpr expr)
    {
        if (TryReadSingleInt(expr, out int single))
            return [single];
        if (expr is not ArrayLiteralExpr arr)
            return [];

        var list = new List<int>(arr.Elements.Count);
        foreach (ArrayElement el in arr.Elements)
        {
            if (!el.IsSpread && TryReadSingleInt(el.Expression, out int iv))
                list.Add(iv);
        }
        return list;
    }

    public static bool TryReadSingleInt(EraExpr expr, out int value)
    {
        if (EraConfigAstReader.TryReadInt(expr, out value))
            return true;
        if (expr is StringLiteralExpr s && TryParseLongOrHex(s.Value, out long parsed))
        {
            value = (int)parsed;
            return true;
        }
        value = 0;
        return false;
    }

    public static bool TryParseLongOrHex(string raw, out long value)
    {
        string s = raw.Trim();
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return long.TryParse(s.AsSpan(2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);
        return long.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }
}
