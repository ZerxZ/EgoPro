using EgoPro.Domain;
using EraScript.FileSystem;
using EraScript.Visual;

namespace EgoPro.Content;

/// <summary>在执行剧情前扫描未选分支和片段。图像文件的存在性由主线程用实际资源目录确认。</summary>
internal static class SceneResources
{
    internal static StoryBackdrop[] Check(IReadOnlyDictionary<string, string> files, IEraFileSystem fragments,
        CastCatalog cast)
    {
        var actors = cast.Speakers.Select(actor => actor.Id).ToHashSet(StringComparer.Ordinal);
        var backgrounds = new Dictionary<string, StoryBackdrop>(StringComparer.Ordinal);
        foreach (var (path, text) in files)
        {
            if (!path.EndsWith(".erk", StringComparison.Ordinal) ||
                !(path.StartsWith("scripts/scenes/", StringComparison.Ordinal) ||
                  path.StartsWith("scripts/fragments/", StringComparison.Ordinal))) continue;

            string? Resolve(string name) => fragments.ResolveImportPath(name, path) is { } file
                ? fragments.ReadAllText(file) : null;
            var doc = ErkVisualCodec.FromSource(text, path, fragmentResolver: Resolve);
            foreach (var item in ErkVisualCodec.CollectStageResources(doc))
            {
                if (item.FilePath != path) continue; // 每份片段按包内完整路径检查一次。
                bool valid = item.Kind switch
                {
                    ErkResourceKind.Actor => actors.Contains(item.Key),
                    ErkResourceKind.Position or ErkResourceKind.Anchor => StoryDirections.IsSlot(item.Key),
                    ErkResourceKind.Motion => StoryDirections.IsMotion(item.Key),
                    ErkResourceKind.Transition => StoryDirections.IsTransition(item.Key),
                    ErkResourceKind.Background => ContentIds.Valid(item.Key),
                    ErkResourceKind.Expression or ErkResourceKind.Appearance => ContentIds.Valid(item.Key),
                    _ => true
                };
                if (!valid) throw new InvalidDataException($"{path}:{item.Line} 无效的 {item.Kind} {item.Key}");
                if (item.Kind == ErkResourceKind.Background)
                    backgrounds.TryAdd(item.Key, new(item.Key, path, item.Line));
            }
        }
        return backgrounds.Values.ToArray();
    }
}
