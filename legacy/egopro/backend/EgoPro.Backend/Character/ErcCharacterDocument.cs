using EraScript.Ast;
using EraScript.Parsing;

namespace EgoPro.Backend;

/// <summary>在原文件中只修改当前角色已编辑的字段，保留其余声明、手写逻辑和属性顺序。</summary>
internal static class ErcCharacterDocument
{
    internal static string Update(string source, string file, ErcCharacterRecord original, ErcCharacterRecord edited)
    {
        var (ast, _) = EraParser.Parse(source, file, ErcCharacterSchemaCatalog.CreateConfiguredHostCatalog());
        var blocks = ast?.Declarations.OfType<ConfigDecl>()
            .Where(d => d.Kind == "chara" && d.Key == original.Key).ToArray();
        if (ast is null || blocks is not { Length: 1 })
            throw new InvalidDataException("原角色声明缺失或重复，请重新加载后检查。");

        string newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] lines = source.ReplaceLineEndings("\n").Split('\n');
        int first = blocks[0].Span.Line - 1;
        int end = ast.Declarations.Where(d => d.Span.Line > first + 1)
            .Select(d => d.Span.Line - 1).DefaultIfEmpty(lines.Length).Min();
        if (first < 0 || first >= lines.Length || !lines[first].TrimStart().StartsWith("chara(", StringComparison.Ordinal))
            throw new InvalidDataException("请使用角色源码编辑器保存复杂的角色声明。");

        var before = Setters(original);
        var after = Setters(edited);
        var changes = before.Keys.Union(after.Keys)
            .Where(k => !before.GetValueOrDefault(k, []).SequenceEqual(after.GetValueOrDefault(k, [])))
            .ToHashSet(StringComparer.Ordinal);

        if (edited.Key != original.Key)
        {
            string header = lines[first];
            int open = header.IndexOf('(');
            int close = header.IndexOf(')', open + 1);
            if (close < 0) throw new InvalidDataException("无法定位角色标识。");
            lines[first] = header[..(open + 1)] + "\"" + edited.Key + "\"" + header[close..];
        }

        // 仅根据编译器识别出的条目定位 setter，避免改到注释和内嵌脚本。
        var rows = blocks[0].Entries.Select(e => e.Span.Line - 1).Distinct().Order().ToArray();
        var replaced = new HashSet<string>(StringComparer.Ordinal);
        var removed = new HashSet<int>();
        foreach (int i in rows)
        {
            if (i <= first || i >= end) continue;
            string line = lines[i];
            string? key = Field(line);
            if (key is null || !changes.Contains(key)) continue;
            int close = line.LastIndexOf(')');
            string suffix = line[(close + 1)..].TrimStart();
            if (close < 0 || suffix.Length > 0 && !suffix.StartsWith("//", StringComparison.Ordinal))
                throw new InvalidDataException("修改多行字段时请使用剧本源码编辑器。");
            string[] values = replaced.Add(key) ? after.GetValueOrDefault(key, []).ToArray() : [];
            if (values.Length == 0 && suffix.Length == 0)
            {
                removed.Add(i);
                continue;
            }

            string indent = line[..(line.Length - line.TrimStart().Length)];
            string updated = string.Join(newline, values.Select(value => indent + value.TrimStart()));
            lines[i] = values.Length > 0 ? updated + line[(close + 1)..] : indent + suffix;
        }

        var update = changes.Except(replaced).SelectMany(k => after.GetValueOrDefault(k, [])).ToList();
        if (update.Count > 0) lines[first] += newline + string.Join(newline, update);
        string merged = string.Join(newline, lines.Where((_, i) => !removed.Contains(i)));
        var parsed = ErcCharacterCodec.ParseCharactersFromSource(merged, file);
        var stored = parsed.Characters.SingleOrDefault(r => r.Key == edited.Key);
        if (stored is null) throw new InvalidDataException("保存后的角色未能重新解析。");
        var final = Setters(stored);
        if (changes.Any(k => !final.GetValueOrDefault(k, []).SequenceEqual(after.GetValueOrDefault(k, []))))
            throw new InvalidDataException("角色包含继承或复杂字段，请在源码编辑器中调整。");
        return merged;
    }

    private static Dictionary<string, List<string>> Setters(ErcCharacterRecord actor)
    {
        var fields = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (string line in ErcCharacterCodec.EmitSource(actor).ReplaceLineEndings("\n").Split('\n'))
        {
            if (Field(line) is not { } key) continue;
            if (!fields.TryGetValue(key, out var group)) fields[key] = group = [];
            group.Add(line);
        }
        return fields;
    }

    private static string? Field(string line)
    {
        string clean = line.TrimStart();
        int open = clean.IndexOf('(');
        if (!clean.StartsWith("set_", StringComparison.Ordinal) || open < 5) return null;
        return clean[4..open].Trim() switch
        {
            "short_name" => "call_name",
            "accent" => "color",
            "desc" or "description" => "bio",
            "traits" or "talent" => "talents",
            "card" => "cards",
            "abilities" => "abl",
            "experiences" => "exp",
            "marks" => "mark",
            "height" => "height_cm",
            "work" => "origin",
            var key => key
        };
    }
}
