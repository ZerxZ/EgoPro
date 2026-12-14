using EgoPro.Content;
using Godot;
using Files = Godot.FileAccess;

namespace EgoPro.Game;

internal sealed class PackFiles
{
    internal const string Root = "res://generated/starcity/";
    internal const string Mods = "res://generated/mods/";
    private readonly List<string> _enabled = [];
    public Dictionary<string, string> Sources { get; } = new(StringComparer.Ordinal);

    public PackFiles()
    {
        Collect(Root, "data", Sources);
        Collect(Root, "scripts", Sources);
        using var mods = DirAccess.Open(Mods);
        if (mods == null) return;
        foreach (var id in mods.GetDirectories().Order(StringComparer.Ordinal))
        {
            string root = Mods + id + "/";
            if (!Files.FileExists(root + "mod.ers")) continue;
            var manifest = Files.GetFileAsString(root + "mod.ers");
            if (!ContentAddons.IsBundled(id, manifest)) continue;
            var extra = new Dictionary<string, string>(StringComparer.Ordinal);
            Collect(root, "data", extra);
            Collect(root, "scripts", extra);
            if (ContentAddons.Include(Sources, id, manifest, extra)) _enabled.Add(root);
        }
    }

    internal string? SceneArt(string id)
    {
        string file = "art/scenes/" + id + ".png";
        string? found = null;
        foreach (var root in _enabled.Prepend(Root))
        {
            if (!ResourceLoader.Exists(root + file)) continue;
            if (found != null) throw new InvalidDataException($"立绘冲突 {file}");
            found = root + file;
        }
        return found;
    }

    private static void Collect(string root, string path, Dictionary<string, string> files)
    {
        using var dir = DirAccess.Open(root + path) ?? throw new IOException(path);
        foreach (var name in dir.GetFiles())
        {
            if (Path.GetExtension(name) is not (".erc" or ".ers" or ".erk" or ".lua")) continue;
            var key = path + "/" + name;
            files.Add(key, Files.GetFileAsString(root + key));
        }
        foreach (string sub in dir.GetDirectories()) Collect(root, path + "/" + sub, files);
    }
}
