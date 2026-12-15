using EgoPro.Domain;

namespace EgoPro.Content;

/// <summary>从包内相对路径与源码构建一次完整快照。无文件系统、存档或 Godot 依赖。</summary>
public static class PackReader
{
    public static StoryPack Load(IReadOnlyDictionary<string, string> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        var source = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, text) in files)
        {
            if (path.StartsWith("data/cards/", StringComparison.Ordinal)) continue;
            if (path.Contains('\\') || path.Contains(':') || path.Split('/').Any(s => s is "" or "." or ".."))
                throw new InvalidDataException($"非法包内路径 {path}");
            source.Add(path, text);
        }
        // Godot 的主线程同步上下文不能在同步 Load 期间等待自己的延续。
        return Task.Run(() => BuildAsync(source)).GetAwaiter().GetResult();
    }

    private static async Task<StoryPack> BuildAsync(SortedDictionary<string, string> files)
    {
        var config = new PackCatalog();
        foreach (var (path, text) in files)
        {
            if (path.StartsWith("data/", StringComparison.Ordinal) && path.EndsWith(".erc", StringComparison.Ordinal))
                config.Read(path, text);
            else if (path.StartsWith("scripts/text/", StringComparison.Ordinal) && path.EndsWith(".erk", StringComparison.Ordinal))
                config.ReadTexts(path, text);
        }
        config.Validate();
        if (!files.TryGetValue(DealRule.Path, out string? rule))
            throw new InvalidDataException($"缺少 {DealRule.Path}");
        Deck[] decks = await DealRule.AssignAsync(config.Decks, rule);
        var scenes = new Dictionary<string, CompiledScene>(StringComparer.Ordinal);
        foreach (var (path, text) in files)
        {
            if (!path.StartsWith("scripts/scenes/", StringComparison.Ordinal) ||
                !path.EndsWith(".erk", StringComparison.Ordinal)) continue;
            var scene = await SceneCompiler.ReadAsync(path, text, config.Cast.Speakers);
            if (!scenes.TryAdd(scene.Id, scene))
                throw new InvalidDataException($"{path} 的剧情 ID {scene.Id} 重复");
        }
        foreach (var id in config.Activities.Select(a => a.Scene).Append("intro").Append("arrival"))
            if (!scenes.ContainsKey(id)) throw new InvalidDataException($"scripts/scenes/ 缺少剧情 {id}");

        var (residents, replies) = config.ResolveScenes(scenes);
        var lines = scenes.ToDictionary(s => s.Key, s => s.Value.Lines, StringComparer.Ordinal);
        return new StoryPack(config.Pack!.Key, config.Pack.StartingDp, decks, [.. config.Cast.Rivals],
            [.. config.Activities], config.Texts, lines)
        {
            FreeDecks = [.. config.FreeDecks],
            DuelLines = await DuelDialogueCompiler.ReadAsync(files, config.Cast),
            Replies = replies,
            Residents = residents,
            Welcome = config.Pack.Welcome
        };
    }
}
