using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Domain;

namespace EgoPro.Authoring;

/// <summary>加载与游戏同一份项目内容，不创建游戏会话或用户档案。</summary>
public sealed record ProjectReview(StoryPack Pack, int CardCount, IReadOnlyList<string> ArtErrors)
{
    public static ProjectReview Load(string directory, string? modsDirectory = null)
    {
        var source = ProjectFiles.Open(directory, modsDirectory);
        var files = source.Scripts;
        var pack = PackReader.Load(files);
        // 卡片文件名就是卡号，检查同名文件可同时指出两处冲突的位置。
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in files.Keys.Where(p => p.StartsWith("data/cards/", StringComparison.Ordinal)
                                                && p.EndsWith(".erc", StringComparison.Ordinal)))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (!sources.TryAdd(id, path))
                throw new InvalidDataException($"卡号 {id} 重复，见 {sources[id]} 和 {path}");
        }
        var book = new CardBook(files, pack.PlayDecks, pack.Residents);
        var errors = Artwork.Check(source.Art, sources, pack).ToArray();
        return new ProjectReview(pack, book.Count, errors);
    }
}
