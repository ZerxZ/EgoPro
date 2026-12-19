using System.Collections.Frozen;
using System.Globalization;
using EgoPro.Domain;

namespace EgoPro.Content;

public sealed record UiTheme(string Id, string Name, string Accent, string Base, string Gold);

/// <summary>从包内相对路径与源码构建一次完整快照。无文件系统、存档或 Godot 依赖。</summary>
public static class PackReader
{
    public static StoryPack Load(IReadOnlyDictionary<string, string> files) => Load(files, null, null);

    /// <summary>仅校验和加载剧情内容。含卡库的宿主用 Read 和同一份语言表读取各模块后再统一校验。</summary>
    public static StoryPack Load(IReadOnlyDictionary<string, string> files, PackLanguages? languages, string? locale)
    {
        var texts = new StoryLocalization(languages, locale);
        var pack = Read(files, texts);
        texts.ValidateStory();
        return pack;
    }

    public static string ExportTexts(IReadOnlyDictionary<string, string> files, PackLanguages languages, string package)
    {
        var texts = new StoryLocalization(languages, null, package);
        Read(files, texts);
        return texts.Export();
    }

    /// <summary>共享本次读取的语言表。独立卡片模块完成后，调用方再检查未匹配的来源。</summary>
    public static StoryPack Read(IReadOnlyDictionary<string, string> files, StoryLocalization texts) =>
        ReadWithThemes(files, texts).Pack;

    // 同一次编译产出界面主题，与故事进度和角色档分开交给宿主。
    public static (StoryPack Pack, IReadOnlyList<UiTheme> Themes) ReadWithThemes(
        IReadOnlyDictionary<string, string> files, StoryLocalization texts) => ReadWithThemes(files, texts, out _);

    /// <summary>按实际声明提供自由预组 ID 到包内源文件的索引，宿主据此查询挂载来源。</summary>
    public static (StoryPack Pack, IReadOnlyList<UiTheme> Themes) ReadWithThemes(
        IReadOnlyDictionary<string, string> files, StoryLocalization texts,
        out IReadOnlyDictionary<string, string> freeDeckSources)
    {
        ArgumentNullException.ThrowIfNull(files);
        var source = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, text) in files)
        {
            if (path.Contains('\\') || path.Contains(':') || path.Split('/').Any(s => s is "" or "." or ".."))
                throw new InvalidDataException($"非法包内路径 {path}");
            source.Add(path, text);
        }
        // Godot 的主线程同步上下文不能在同步 Load 期间等待自己的延续。
        var (pack, themes, sources) = Task.Run(() => BuildAsync(source, texts)).GetAwaiter().GetResult();
        freeDeckSources = sources;
        return (pack, themes);
    }

    private static async Task<(StoryPack, IReadOnlyList<UiTheme>, IReadOnlyDictionary<string, string>)> BuildAsync(
        SortedDictionary<string, string> files, StoryLocalization texts)
    {
        var config = new PackCatalog();
        foreach (var (path, text) in files)
        {
            if (path.StartsWith("data/cards/", StringComparison.Ordinal)) continue;
            if (path.StartsWith("data/", StringComparison.Ordinal) && path.EndsWith(".erc", StringComparison.Ordinal))
                config.Read(path, text, texts);
            else if (path.StartsWith("scripts/text/", StringComparison.Ordinal) && path.EndsWith(".erk", StringComparison.Ordinal))
                config.ReadTexts(path, text, texts);
        }
        config.Validate();
        var challenge = config.ResolveChallenge();
        // 单次建立本体卡号索引。声明与文件名是否相符由 CardBook 在建库时校验。
        var originals = files.Keys.Where(p => p.StartsWith("data/cards/", StringComparison.Ordinal)
                && !p.StartsWith("data/cards/mods/", StringComparison.Ordinal) && p.EndsWith(".erc", StringComparison.Ordinal))
            .Select(p => Path.GetFileNameWithoutExtension(p))
            .Select(name => int.TryParse(name, NumberStyles.None, CultureInfo.InvariantCulture, out int id)
                && !name.StartsWith('0') ? id : 0).Where(id => id > 0).ToFrozenSet();
        var (booster, extraBoosters) = config.ResolveBoosters(originals);
        var (retail, baseFreeDecks) = config.ResolveRetail(originals);
        var singles = config.ResolveSingles(originals, booster == null ? [] : [booster, .. extraBoosters]);
        if (!files.TryGetValue(DealRule.Path, out string? rule))
            throw new InvalidDataException($"缺少 {DealRule.Path}");
        Deck[] decks = await DealRule.AssignAsync(config.Decks, rule);
        var scenes = new Dictionary<string, CompiledScene>(StringComparer.Ordinal);
        var fragments = SceneFragments.Load(files);
        var backdrops = SceneResources.Check(files, fragments, config.Cast);
        foreach (var (path, text) in files)
        {
            if (!path.StartsWith("scripts/scenes/", StringComparison.Ordinal) ||
                !path.EndsWith(".erk", StringComparison.Ordinal)) continue;
            var scene = await SceneCompiler.ReadAsync(path, text, config.Cast.Speakers, fragments, texts);
            if (!scenes.TryAdd(scene.Id, scene))
                throw new InvalidDataException($"{path} 的剧情 ID {scene.Id} 重复");
        }
        foreach (var id in config.Activities.Select(a => a.Scene).Append("intro").Append("arrival"))
            if (!scenes.ContainsKey(id)) throw new InvalidDataException($"scripts/scenes/ 缺少剧情 {id}");

        var (residents, replies) = config.ResolveScenes(scenes);
        var lines = scenes.ToDictionary(s => s.Key, s => s.Value.Lines, StringComparer.Ordinal);
        var pack = new StoryPack(config.Pack!.Key, config.Pack.StartingDp, decks, [.. config.Cast.Rivals],
            [.. config.Activities], config.Texts, lines)
        {
            BusinessDp = config.Pack.BusinessDp, VentureDp = config.Pack.VentureDp,
            ContractDebt = config.Pack.ContractDebt,
            PropertyArrears = config.Pack.PropertyArrears,
            FreeDecks = [.. config.FreeDecks],
            BaseFreeDecks = baseFreeDecks.ToFrozenSet(),
            Backdrops = backdrops,
            Challenge = challenge,
            Booster = booster,
            ExtraBoosters = extraBoosters,
            Retail = retail,
            BaseCardCodes = originals,
            SinglePrices = singles,
            DistrictRoutes = [.. config.Routes],
            Outings = [.. config.Outings],
            Neighbors = config.Neighbors.ToFrozenDictionary(StringComparer.Ordinal),
            Venues = [.. config.Venues.OrderBy(v => v.Cost).ThenBy(v => v.Id, StringComparer.Ordinal)],
            Apartments = [.. config.Apartments.OrderBy(unit => unit.Suite)],
            DuelLines = await DuelDialogueCompiler.ReadAsync(files, config.Cast, texts),
            Replies = replies,
            Residents = residents,
            Welcome = config.Pack.Welcome
        };
        return (pack, config.Themes.AsReadOnly(), config.FreeDeckSources.AsReadOnly());
    }
}
