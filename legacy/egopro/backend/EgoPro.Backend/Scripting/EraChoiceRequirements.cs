using System.Globalization;
using Lua;

namespace EgoPro.Backend.Scripting;

/// <summary>选项门槛只决定是否可选。实际消费由分支调用对应的世界事务。</summary>
internal readonly record struct EraChoiceRequirements(int Dp, int Stamina)
{
    public static EraChoiceRequirements Read(LuaTable item) =>
        new(ReadMinimum(item, "min_dp"), ReadMinimum(item, "min_stamina"));

    private static int ReadMinimum(LuaTable item, string key)
    {
        var value = item[key];
        if (value.Type == LuaValueType.Nil) return 0;
        if (value.Type != LuaValueType.Number || !value.TryRead<double>(out var n)
            || !double.IsFinite(n) || n < 0 || n > int.MaxValue || n != Math.Truncate(n))
            throw new InvalidDataException($"@CHOICE {key}: expected a non-negative integer.");
        return (int)n;
    }

    public bool SatisfiedBy(IEraWorldScriptHost host) =>
        (Dp == 0 || host.PlayerDp >= Dp) && (Stamina == 0 || host.PlayerStamina >= Stamina);

    public string Describe(Func<string, string> translate)
    {
        string Format(string key, int minimum) => translate(key)
            .Replace("{amount}", minimum.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
        var parts = new List<string>(2);
        if (Dp > 0) parts.Add(Format("world.dialogue.min_dp", Dp));
        if (Stamina > 0) parts.Add(Format("world.dialogue.min_stamina", Stamina));
        return string.Join(" · ", parts);
    }
}
