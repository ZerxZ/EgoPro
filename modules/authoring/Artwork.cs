using System.Buffers.Binary;
using EgoPro.Content;
using EgoPro.Domain;

namespace EgoPro.Authoring;

internal static class Artwork
{
    internal static IEnumerable<string> Check(IReadOnlyDictionary<string, string> assets,
        Dictionary<string, string> cards, StoryPack pack)
    {
        string Resolve(string path) => StoryLocalizedArt.FindImage(path, assets.ContainsKey) ?? path;

        foreach (var (id, source) in cards)
            if (Inspect(assets, $"art/cards/{id}.png") is string error)
                yield return $"{source} → {error}";

        var actors = pack.Rivals.Select(r => (r.Id, r.Portrait)).Concat(pack.Residents.Select(r => (r.Id, r.Portrait)));
        foreach (var actor in actors)
            if (Inspect(assets, Resolve($"art/scenes/{actor.Portrait}.png")) is string error)
                yield return $"角色 {actor.Id} → {error}";

        foreach (var backdrop in StoryArtwork.Backgrounds(pack))
            if (Inspect(assets, Resolve($"art/scenes/{backdrop.Key}.png")) is string problem)
                yield return $"{backdrop.Source}:{backdrop.Line} → {problem}";

        var variants = assets.Keys.Where(key => key.StartsWith("art/actors/", StringComparison.Ordinal) ||
            key.StartsWith(StoryLocalizedArt.Prefix, StringComparison.Ordinal));
        var required = StoryArtwork.RequiredLooks(pack).Select(look => Resolve(look.BaseImage));
        foreach (var path in variants.Union(required, StringComparer.Ordinal))
            if (Inspect(assets, path) is string problem)
                yield return $"角色外观 → {problem}";

        foreach (var actor in pack.Residents)
            if (actor.Keepsake is { FullPortrait.Length: > 0 } print &&
                Inspect(assets, Resolve($"art/scenes/{print.FullPortrait}.png")) is string issue)
                yield return $"角色 {actor.Id} 全身图 → {issue}";
    }

    private static string? Inspect(IReadOnlyDictionary<string, string> assets, string path)
    {
        // 只访问从包内枚举得到的精确相对路径，包括在 Windows 上区分大小写。
        if (!assets.TryGetValue(path, out var file))
            return path.StartsWith("art/cards/", StringComparison.Ordinal)
                ? $"未找到 {path}" : $"未找到 {Path.ChangeExtension(path, ".webp")} 或 {path}";
        using var stream = File.OpenRead(file);
        if (path.EndsWith(".webp", StringComparison.Ordinal))
            return StaticWebP.HasValidHeader(stream) ? null : $"{path} 的静态 WebP 文件头或尺寸无效";
        Span<byte> header = stackalloc byte[24];
        ReadOnlySpan<byte> prefix = [137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82];
        if (stream.ReadAtLeast(header, header.Length, throwOnEndOfStream: false) != header.Length
            || !header.StartsWith(prefix)
            || BinaryPrimitives.ReadInt32BigEndian(header[16..]) <= 0
            || BinaryPrimitives.ReadInt32BigEndian(header[20..]) <= 0)
            return $"{path} 的 PNG 文件头或尺寸无效";
        return null;
    }
}
