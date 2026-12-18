using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Domain;
using Godot;
using Files = Godot.FileAccess;

namespace EgoPro.Game;

internal sealed class PackFiles
{
    internal const string Root = "res://generated/starcity/";
    internal const string Mods = "res://generated/mods/";
    private readonly List<string> _enabled = [];
    private readonly Dictionary<string, string> _sceneRoots = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _addonNames = new(StringComparer.Ordinal);
    private IReadOnlyDictionary<string, string> _freeDeckSources = new Dictionary<string, string>();
    public Dictionary<string, string> Sources { get; } = new(StringComparer.Ordinal);
    internal IReadOnlyList<UiTheme> Themes { get; private set; } = [];
    internal IEnumerable<string> ThemeIds => Themes.Select(t => t.Id);
    private readonly PackLanguages _languages = new();
    private readonly string _locale = TranslationServer.GetLocale();

    public PackFiles()
    {
        Collect(Root, "data", Sources);
        Collect(Root, "scripts", Sources);
        RegisterScenes(Root, Sources.Keys);
        IncludeLanguages(Root, "@base", Sources.Keys);
        using var mods = DirAccess.Open(Mods);
        if (mods == null) return;
        foreach (var id in mods.GetDirectories().Order(StringComparer.Ordinal))
        {
            string root = Mods + id + "/";
            if (!Files.FileExists(root + "mod.ers")) continue;
            var manifest = Files.GetFileAsString(root + "mod.ers");
            if (ContentAddons.BundledName(id, manifest) is not { } addon) continue;
            var extra = new Dictionary<string, string>(StringComparer.Ordinal);
            Collect(root, "data", extra);
            if (DirAccess.DirExistsAbsolute(root + "scripts")) Collect(root, "scripts", extra);
            if (!ContentAddons.Include(Sources, id, manifest, extra)) continue;
            _addonNames.Add(id, addon);
            RegisterScenes(root, extra.Keys);
            IncludeLanguages(root, id, extra.Keys);
            _enabled.Add(root);
        }
    }

    internal (StoryPack Pack, CardBook Cards) ReadPack()
    {
        var texts = _languages.Open(_locale);
        var (pack, themes) = PackReader.ReadWithThemes(Sources, texts, out var freeDeckSources);
        var cards = new CardBook(Sources, pack.PlayDecks, pack.Residents, texts.TranslateConfig);
        texts.Validate();
        _freeDeckSources = freeDeckSources;
        Themes = themes;
        return (pack, cards);
    }

    internal string? DeckAddon(string deckId) => _freeDeckSources.TryGetValue(deckId, out var path)
        && _languages.Owner(path) is { } id ? _addonNames.GetValueOrDefault(id) : null;

    private void IncludeLanguages(string root, string package, IEnumerable<string> sources)
    {
        var translations = new Dictionary<string, string>(StringComparer.Ordinal);
        string directory = root + "localization/";
        foreach (string file in PackLanguages.FilesFor(_locale))
            if (Files.FileExists(directory + file))
                translations.Add(file, Files.GetFileAsString(directory + file));
        _languages.Include(package, sources, translations);
    }

    private void RegisterScenes(string root, IEnumerable<string> paths)
    {
        foreach (var path in paths)
            if (path.StartsWith("scripts/scenes/", StringComparison.Ordinal) && path.EndsWith(".erk", StringComparison.Ordinal))
                _sceneRoots.Add(path, root);
    }

    internal string? Voice(string scene, EgoPro.Domain.StoryVoice? voice)
    {
        if (voice is null || !_sceneRoots.TryGetValue(voice.Source, out string? root)) return null;
        string? path = StoryVoices.Find(scene, voice, TranslationServer.GetLocale(),
            file => ResourceLoader.Exists(root + file, "AudioStream"));
        return path is null ? null : root + path;
    }

    internal void ValidateStageArt(EgoPro.Domain.StoryPack pack)
    {
        foreach (var art in StoryArtwork.Backgrounds(pack))
            if (SceneArt(art.Key) == null)
                throw new InvalidDataException($"{art.Source}:{art.Line} 缺少场景背景 {art.Key}");
        foreach (var portrait in pack.Residents.Select(r => r.Portrait).Concat(pack.Rivals.Select(r => r.Portrait)))
            if (SceneArt(portrait) == null) throw new InvalidDataException($"缺少立绘 {portrait}");
        foreach (var (portrait, path) in StoryArtwork.RequiredLooks(pack))
            if (FindScene(portrait) is not { } owner || FindImage(owner.Root, path) == null)
                throw new InvalidDataException($"外观缺少基础图 {path}");
    }

    internal string Portrait(string portrait, string expression, string appearance = "default")
    {
        string root = FindScene(portrait)?.Root ?? throw new InvalidDataException($"缺少立绘 {portrait}");
        return root + StoryPortraits.Resolve(portrait, appearance, expression,
            file => ResourceLoader.Exists(root + file, "Texture2D"), TranslationServer.GetLocale());
    }

    internal string? StageBackground(string id)
    {
        if (FindScene(id)?.Root is not { } root) return null;
        return root + StoryLocalizedArt.Scene(id, TranslationServer.GetLocale(),
            file => ResourceLoader.Exists(root + file, "Texture2D"));
    }

    internal string? SceneArt(string id) => FindScene(id)?.Image;

    internal static string? FindImage(string root, string path)
    {
        var image = StoryLocalizedArt.FindImage(path, file => ResourceLoader.Exists(root + file, "Texture2D"));
        return image == null ? null : root + image;
    }

    private (string Root, string Image)? FindScene(string id)
    {
        string file = "art/scenes/" + id + ".png";
        (string Root, string Image)? found = null;
        foreach (var root in _enabled.Prepend(Root))
        {
            if (FindImage(root, file) is not { } image) continue;
            if (found != null) throw new InvalidDataException($"立绘冲突 {id}");
            found = (root, image);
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
