using EraScript.Ast;
using EraScript.Config;

namespace EgoPro.Cards;

internal static class CardRules
{
    // 按编译后的声明顺序读取。规则索引与语言无关，原生卡库仍接收完整卡文。
    public static void Read(CardData card, ConfigDecl config, string path)
    {
        var entries = config.Entries.Where(e => e.Key == "effects").ToArray();
        if (entries.Length != 1 || entries[0].Value is not ArrayLiteralExpr array ||
            array.Elements.Count is not (>= 1 and <= 16))
            throw new InvalidDataException($"{path} · expected 1–16 effects");
        card.Effects = [];
        foreach (var item in array.Elements)
        {
            if (item.IsSpread || item.Expression is not StringLiteralExpr line || string.IsNullOrWhiteSpace(line.Value))
                throw new InvalidDataException($"{path} · invalid effect");
            card.Effects.Add(line.Value);
        }
        ValidateMechanics(card, config, path);
        var lines = card.Effects.Select((value, i) => $"{(char)('①' + i)}：{value}");
        var header = new[] { card.Materials, card.Restriction }.Where(text => text.Length != 0);
        string template = string.Join("\n", header.Concat(lines));
        bool hasRuleParts = card.Requirement.Length != 0 || card.Resolution.Length != 0 ||
            template.Contains("{requirement}") || template.Contains("{resolution}");
        if (hasRuleParts && (string.IsNullOrWhiteSpace(card.Resolution) ||
            !template.Contains("{requirement}") || !template.Contains("{resolution}")))
            throw new InvalidDataException($"{path} · inconsistent card text fields");
        if (card.PendulumEffect.Length > 0) template = card.PendulumEffect + "\n" + template;
        card.Desc = template.Replace("{requirement}", card.Requirement).Replace("{resolution}", card.Resolution);
    }

    private static void ValidateMechanics(CardData card, ConfigDecl config, string path)
    {
        bool isLink = card.Format == "link";
        if (isLink && (card.Def != 0 || card.Level is < 1 or > 8 ||
            (card.LinkMarkers & ~0x1ef) != 0 || System.Numerics.BitOperations.PopCount((uint)card.LinkMarkers) != card.Level)
            || !isLink && card.LinkMarkers != 0)
            throw new InvalidDataException($"{path} · invalid set_link_markers or LINK rating");

        bool pendulum = (card.Type & 0x1000000) != 0;
        // 生成绑定会跳过溢出的 int，不能让错误的费用静默退回到未声明。
        var cost = config.Entries.FirstOrDefault(entry => entry.Key == "activation_lp_cost");
        if (cost != null && (!EraConfigAstReader.TryReadInt(cost.Value, out int lp) || lp < 0))
            throw new InvalidDataException($"{path} · set_activation_lp_cost 需为非负整数");
        var half = config.Entries.FirstOrDefault(entry => entry.Key == "activation_lp_half");
        if (half != null && half.Value is not BoolLiteralExpr)
            throw new InvalidDataException($"{path} · set_activation_lp_half 需为布尔值");
        if (card.ActivationLpHalf && card.ActivationLpCost > 0)
            throw new InvalidDataException($"{path} · 固定费用和半数 LP 费用不能同时生效");
        if ((card.ActivationLpHalf || card.ActivationLpCost > 0) && (pendulum || card.Effects.Count != 1))
            throw new InvalidDataException($"{path} · LP 费用仅适用于单效果非灵摆卡");

        bool Has(string key) => config.Entries.Count(entry => entry.Key == key) == 1;
        if (pendulum && (!Has("left_scale") || !Has("right_scale") ||
            card.LeftScale is < 0 or > 13 || card.RightScale is < 0 or > 13 ||
            card.Effects.Count >= 16 || string.IsNullOrWhiteSpace(card.PendulumEffect))
            || !pendulum && (Has("left_scale") || Has("right_scale") || Has("pendulum_effect")))
            throw new InvalidDataException($"{path} · invalid pendulum scale or effect");
    }
}
