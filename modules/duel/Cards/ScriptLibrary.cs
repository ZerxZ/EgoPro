using System.Text;
using EgoPro.Cards;
using YGOProSharp.Core;

namespace EgoPro.Duel.Cards;

/// <summary>仅展开当前快照里首行声明的有序片段，不在 native 回调里读磁盘。</summary>
internal static class ScriptLibrary
{
    private const string Root = "scripts/cards/";
    private const string Prefix = "-- @egopro ";

    public static InMemoryScriptProvider Bind(IEnumerable<int> codes, IReadOnlyDictionary<string,string> files, CardBook? book = null)
    {
        var provider = new InMemoryScriptProvider();
        foreach (var id in codes)
        {
            string entry = $"c{id}.lua";
            var generated = book?[id] is { AddonId: not null } card ? LinkScript(card) : null;
            provider.RegisterText(entry, Resolve(entry, files, generated));
        }
        return provider;
    }

    // Mod 只能选已校验的模板。数值为 int，用户文字与文件路径不参与 Lua 生成。
    private static string LinkScript(CardData card)
    {
        string part = card.Ability switch
        {
            "convergence" => "kin_convergence",
            "resonance" => "kin_resonance",
            "breakthrough" => "kin_breakthrough",
            _ => throw new InvalidDataException($"不支持的卡片模板 {card.Id}")
        };
        return FormattableString.Invariant($"""
            -- @egopro base deploy target kin {part}
            function c{card.Id}.initial_effect(c)
                s.alias(c,{card.AlsoCode})
                s.register(c,{card.Id},{card.First},{card.Second},{card.Setcode})
            end
            """);
    }

    private static string Resolve(string entry, IReadOnlyDictionary<string,string> files, string? generated)
    {
        string Read(string path) => files.TryGetValue(Root + path, out var source) && !string.IsNullOrWhiteSpace(source)
            ? source : throw new InvalidDataException($"缺少脚本 {Root}{path}");

        string script = generated ?? Read(entry);
        if (!script.StartsWith(Prefix, StringComparison.Ordinal)) return script;
        using var reader = new StringReader(script);
        var parts = reader.ReadLine()![Prefix.Length..].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts.Distinct(StringComparer.Ordinal).Count() != parts.Length)
            throw new InvalidDataException($"{entry} 片段列表为空或有重复");
        var result = new StringBuilder();
        foreach (string part in parts)
        {
            if (part.Length > 40 || part.Any(c => !char.IsAsciiLetterOrDigit(c) && c != '_'))
                throw new InvalidDataException($"{entry} 的片段名无效");
            result.AppendLine(Read($"lib/{part}.lua"));
        }
        string body = reader.ReadToEnd();
        if (string.IsNullOrWhiteSpace(body)) throw new InvalidDataException($"{entry} 缺少正文");
        return result.Append(body).ToString();
    }
}
