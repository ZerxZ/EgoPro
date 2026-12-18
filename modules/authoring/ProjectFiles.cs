using System.Text;
using EgoPro.Content;

namespace EgoPro.Authoring;

/// <summary>目录读取只在作者工具中进行。Mod 目录由调用方明确传入。</summary>
internal sealed class ProjectFiles
{
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    public Dictionary<string, string> Scripts { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> Art { get; } = new(StringComparer.Ordinal);
    public PackLanguages Languages { get; } = new();

    private readonly bool _readTranslations;

    private ProjectFiles(bool readTranslations) => _readTranslations = readTranslations;

    public static ProjectFiles Open(string directory, string? modsDirectory, bool readTranslations = true)
    {
        var root = Path.GetFullPath(directory);
        var source = new ProjectFiles(readTranslations);
        foreach (var folder in new[] { "data", "scripts" })
            foreach (var path in Files(root, folder))
                if (Path.GetExtension(path) is ".erc" or ".ers" or ".erk")
                    source.Scripts.Add(path, Read(root, path));

        source.IncludeLanguages(root, "@base", source.Scripts.Keys);
        source.AddArt(root);
        if (modsDirectory != null)
        {
            var mods = Path.GetFullPath(modsDirectory);
            CheckDirectory(mods);
            var options = new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = false };
            foreach (var mod in Directory.EnumerateDirectories(mods, "*", options).Order(StringComparer.Ordinal))
                source.IncludeMod(mod);
        }
        return source;
    }

    private void IncludeMod(string root)
    {
        const string filename = "mod.ers";
        var file = Path.Combine(root, filename);
        if (!File.Exists(file)) return;
        if (File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException($"请使用包内清单 {file}");

        var id = Path.GetFileName(root);
        var manifest = Read(root, filename);
        if (!ContentAddons.IsBundled(id, manifest)) return;

        var extra = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var folder in new[] { "data", "scripts" })
        {
            foreach (var path in Files(root, folder))
                if (Path.GetExtension(path) is ".erc" or ".ers" or ".erk" or ".lua")
                    extra.Add(path, Read(root, path));
        }
        ContentAddons.Include(Scripts, id, manifest, extra);
        IncludeLanguages(root, id, extra.Keys);
        if (Directory.Exists(Path.Combine(root, "art"))) AddArt(root, mod: true);
    }

    private void IncludeLanguages(string root, string package, IEnumerable<string> sources)
    {
        var translations = new Dictionary<string, string>(StringComparer.Ordinal);
        if (_readTranslations && Directory.Exists(Path.Combine(root, "localization")))
            foreach (string path in Files(root, "localization"))
                if (path.EndsWith(".json", StringComparison.Ordinal))
                    translations.Add(path["localization/".Length..], Read(root, path));
        Languages.Include(package, sources, translations);
    }

    private void AddArt(string root, bool mod = false)
    {
        var files = Files(root, "art").Where(path => Path.GetExtension(path) is ".webp" or ".png").ToArray();
        var local = files.ToHashSet(StringComparer.Ordinal);
        // 先检查已经装入的包。同包允许两种格式并存，换扩展名不能覆盖别的包的立绘。
        if (mod)
            foreach (string scene in files.Where(p => p.StartsWith("art/scenes/", StringComparison.Ordinal)))
                if (StoryLocalizedArt.FindImage(scene, Art.ContainsKey) is { } existing)
                    throw new InvalidDataException($"{root} 的 {scene} 不允许覆盖 {existing}");

        foreach (var path in files)
        {
            StoryLocalizedArt.ValidateOwner(path, local);
            if (path.StartsWith("art/actors/", StringComparison.Ordinal))
            {
                var parts = path.Split('/');
                if (parts.Length != 5 || Path.GetFileNameWithoutExtension(parts[^1]).Contains('.'))
                    throw new InvalidDataException($"{path} 需要按外观目录提供完整表情立绘");
                string scene = $"art/scenes/{parts[2]}.png";
                if (StoryLocalizedArt.FindImage(scene, local.Contains) == null)
                    throw new InvalidDataException($"{path} 需要同包基础立绘 {Path.ChangeExtension(scene, ".webp")} 或 {scene}");
            }
            if (mod && !path.StartsWith("art/scenes/", StringComparison.Ordinal)
                && !path.StartsWith(StoryLocalizedArt.Prefix, StringComparison.Ordinal)
                && !path.StartsWith("art/actors/", StringComparison.Ordinal)
                && !path.StartsWith("art/cards/", StringComparison.Ordinal)) continue;
            if (!Art.TryAdd(path, Path.Combine(root, path)))
                throw new InvalidDataException($"{root} 不允许覆盖 {path}");
        }
    }

    private static string Read(string root, string path)
    {
        try
        {
            return File.ReadAllText(Path.Combine(root, path), StrictUtf8);
        }
        catch (DecoderFallbackException error)
        {
            throw new InvalidDataException($"{path} 不是有效的 UTF-8 文件", error);
        }
    }

    private static IEnumerable<string> Files(string root, string folder)
    {
        var directory = Path.Combine(root, folder);
        CheckDirectory(directory);
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        return Directory.EnumerateFiles(directory, "*", options)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .Order(StringComparer.Ordinal);
    }

    private static void CheckDirectory(string directory)
    {
        if (!Directory.Exists(directory)) throw new DirectoryNotFoundException($"缺少目录 {directory}");
        if (File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint))
            throw new InvalidDataException($"请使用包内实际目录 {directory}");
    }
}
