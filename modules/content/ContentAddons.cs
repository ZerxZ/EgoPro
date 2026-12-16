namespace EgoPro.Content;

/// <summary>仅读取随包启用的住民扩展，清单只接受四行字面量，不送入脚本运行时。</summary>
public static class ContentAddons
{
    public static bool Include(IDictionary<string, string> files, string id, string manifest,
        IReadOnlyDictionary<string, string> extra)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(extra);
        if (!IsBundled(id, manifest)) return false;

        // 整批路径通过后再写入，避免最后一项冲突导致前半个 Mod 已生效。
        var paths = files.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var pending = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, text) in extra)
        {
            if (!Allowed(path)) throw new InvalidDataException($"Mod {id} 不支持路径 {path}");
            if (path.StartsWith("scripts/duel/", StringComparison.Ordinal) &&
                (path == "scripts/duel/default.erk" ||
                 !extra.ContainsKey($"data/residents/{Path.GetFileNameWithoutExtension(path)}.erc")))
                throw new InvalidDataException($"Mod {id} 的决斗口上 {path} 只能属于同包同名住民");
            var target = MountedPath(id, path);
            if (DeckReader.IsFree(path) && paths.Contains(path) || !paths.Add(target))
                throw new InvalidDataException($"Mod {id} 不允许覆盖 {path}");
            pending.Add(target, text);
        }
        foreach (var (path, text) in pending) files.Add(path, text);
        return true;
    }

    // 无语言表时也需保留卡片和预组的归属。译文仍引用作者看到的原始相对路径。
    internal static string MountedPath(string package, string path)
    {
        if (package == "@base") return path;
        if (path.StartsWith("data/cards/", StringComparison.Ordinal))
            return $"data/cards/mods/{package}/{path["data/cards/".Length..]}";
        return DeckReader.IsFree(path) ? $"data/free_decks/mods/{package}/{path["data/free_decks/".Length..]}" : path;
    }

    public static bool IsBundled(string id, string manifest) => BundledName(id, manifest) != null;

    /// <summary>只有已启用且允许随包的扩展才会返回经过清单校验的名称。</summary>
    public static string? BundledName(string id, string manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        var lines = manifest.TrimStart('\uFEFF').Split(['\r', '\n'],
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!ContentIds.Valid(id) || lines.Length != 4 || lines[0] != $"mod(\"{id}\")"
            || ReadName(lines[1]) is not { } name
            || lines[2] is not ("set_enabled(true)" or "set_enabled(false)")
            || lines[3] is not ("set_bundle(true)" or "set_bundle(false)"))
            throw new InvalidDataException($"{id}/mod.ers 需要与目录同名的 mod、名称及 enabled、bundle 布尔字面量");
        return lines[2] == "set_enabled(true)" && lines[3] == "set_bundle(true)" ? name : null;
    }

    private static string? ReadName(string line)
    {
        const string prefix = "set_name(\"";
        const string suffix = "\")";
        if (!line.StartsWith(prefix, StringComparison.Ordinal) || !line.EndsWith(suffix, StringComparison.Ordinal)
            || line.Length <= prefix.Length + suffix.Length) return null;
        string name = line[prefix.Length..^suffix.Length];
        return string.IsNullOrWhiteSpace(name) || name.Any(c => c is '"' or '\\' || char.IsControl(c)) ? null : name;
    }

    private static bool Allowed(string path)
    {
        if (path.Split('/') is not [var top, var folder, var file]) return false;
        if (top == "data" && folder == "cards")
            return file.Length == 12 && file[0] == '9' && file[..8].All(char.IsAsciiDigit)
                && file.EndsWith(".erc", StringComparison.Ordinal);
        string extension = (top, folder) switch
        {
            ("data", "residents" or "free_decks" or "themes") => ".erc",
            ("scripts", "scenes" or "duel") => ".erk",
            _ => ""
        };
        return extension != "" && file.Length > extension.Length && file.EndsWith(extension, StringComparison.Ordinal)
            && file[..^extension.Length].All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
    }
}
