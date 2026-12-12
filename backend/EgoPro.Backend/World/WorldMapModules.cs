using EgoPro.Backend.Content;
using EraScript.Ast;
using EraScript.Diagnostics;
using EraScript.Parsing;
using Key = (string Kind, string Id);

namespace EgoPro.Backend.World;

/// <summary>按地图节点的来源回写改动，保留未编辑的声明和文件。Mod 节点不写入项目。</summary>
internal sealed class WorldMapModules(EraGameContentSnapshot content)
{
    private sealed record Entry(Key Key, string Parent, string File, object Value)
    {
        public string Format() => Value switch
        {
            EraCityDef city => EraGameContentRegistry.FormatMapDeclarations([city], [], []),
            EraDistrictDef district => EraGameContentRegistry.FormatMapDeclarations([], [district], []),
            EraRoomDef room => EraGameContentRegistry.FormatMapDeclarations([], [], [room]),
            _ => throw new InvalidOperationException()
        };
    }

    private static Dictionary<Key, Entry> Index(IEnumerable<EraCityDef> cities,
        IEnumerable<EraDistrictDef> districts, IEnumerable<EraRoomDef> rooms) =>
        cities.Select(c => new Entry(("city", c.CityId), "", c.SourceFile, c))
            .Concat(districts.Select(d => new Entry(("district", d.DistrictId), d.CityId, d.SourceFile, d)))
            .Concat(rooms.Select(r => new Entry(("room", r.RoomId), r.DistrictId, r.SourceFile, r)))
            .ToDictionary(e => e.Key);

    private Dictionary<Key, Entry> _original = Index(content.Cities, content.Districts, content.Rooms);

    internal void Save(string directory, IReadOnlyList<EraCityDef> cities,
        IReadOnlyList<EraDistrictDef> districts, IReadOnlyList<EraRoomDef> rooms)
    {
        directory = Path.GetFullPath(directory);
        var files = Directory.EnumerateFiles(directory, "*.erc", new EnumerationOptions
            { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint })
            .ToHashSet(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        if (!files.Contains(Path.Combine(directory, "00_cities.erc")))
            throw new InvalidDataException("未找到地图分区索引 00_cities.erc。");

        string Destination(Entry entry)
        {
            var sibling = _original.Values.FirstOrDefault(e =>
                e.Key.Kind == entry.Key.Kind && e.Parent == entry.Parent && files.Contains(e.File));
            if (sibling is not null) return sibling.File;
            string path = Path.Combine(directory, entry.Key.Kind switch
            {
                "city" => "00_cities.erc", "district" => "91_districts.erc", _ => "92_rooms.erc"
            });
            if (!files.Contains(path) && File.Exists(path)) throw new IOException("不可写入该地图路径。");
            return path;
        }

        var current = Index(cities, districts, rooms);
        var changes = new Dictionary<string, List<Key>>(files.Comparer);
        foreach (var key in _original.Keys.Union(current.Keys).ToArray())
        {
            var original = _original.GetValueOrDefault(key);
            var edited = current.GetValueOrDefault(key);
            if (original is not null && !files.Contains(original.File))
            {
                if (!Equals(original.Value, edited?.Value))
                    throw new InvalidDataException($"节点 {key.Id} 来源于 Mod 或已移走，请在对应源码中编辑。");
                continue;
            }
            string path = original?.File ?? Destination(edited!);
            if (edited is not null) current[key] = edited with { File = path };
            if (Equals(original?.Value, edited?.Value)) continue;
            if (!changes.TryGetValue(path, out var keys)) changes[path] = keys = [];
            keys.Add(key);
        }

        // 所有改动都通过语法检查后再写盘，避免某个分区的错误污染其他文件。
        var pending = changes.ToDictionary(pair => pair.Key, pair => Render(pair.Key, pair.Value, current));
        foreach (var (file, source) in pending) ErcDocumentFile.Write(file, source);
        _original = current;
    }

    private string Render(string file, List<Key> keys, Dictionary<Key, Entry> current)
    {
        static Key Id(ConfigDecl d) => (d.Kind, d.Key ?? "");
        string source = File.Exists(file) ? File.ReadAllText(file) : "";
        string newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = source.ReplaceLineEndings("\n").Split('\n').ToList();
        var (ast, diagnostics) = EraParser.Parse(source, file, EraGameContentRegistry.CreateContentCatalog());
        var blocks = ast?.Declarations.OfType<ConfigDecl>().Where(d => keys.Contains(Id(d)))
            .OrderByDescending(d => d.Span.Line).ToArray() ?? [];
        if (diagnostics.Any(d => d.Severity == DiagnosticSeverity.Error)
            || !blocks.Select(Id).Order().SequenceEqual(keys.Where(_original.ContainsKey).Order()))
            throw new InvalidDataException($"地图声明已变更或重复，请重新加载 {Path.GetFileName(file)}。");

        foreach (var block in blocks)
        {
            int first = block.Span.Line - 1;
            int[] setters = block.Entries.Select(e => e.Span.Line - 1).Distinct().OrderDescending().ToArray();
            if (setters.Any(i => i <= first || !lines[i].TrimStart().StartsWith("set_", StringComparison.Ordinal)
                || !lines[i].TrimEnd().EndsWith(')')))
                throw new InvalidDataException($"请在源码中编辑含继承、注释或多行属性的节点 {block.Key}。");
            foreach (int i in setters) lines.RemoveAt(i);
            if (current.TryGetValue(Id(block), out var entry))
                lines[first] = entry.Format().TrimEnd();
            else
                lines.RemoveAt(first);
        }

        if (source.Length == 0) lines.Clear();
        foreach (var key in keys.Where(k => !_original.ContainsKey(k)))
            lines.Add(current[key].Format());
        string result = string.Join(newline, lines).TrimEnd().ReplaceLineEndings(newline) + newline;
        if (EraGameContentRegistry.LoadFromSource(result, file).Diagnostics.Count != 0)
            throw new InvalidDataException($"地图文件 {Path.GetFileName(file)} 校验失败。");
        return result;
    }
}
