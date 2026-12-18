using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Content.Schema;
using EgoPro.Domain;
using EraScript.Config;

namespace EgoPro.Authoring;

/// <summary>加载与游戏同一份项目内容，不创建游戏会话或用户档案。</summary>
public sealed record ProjectReview(StoryPack Pack, int CardCount, IReadOnlyList<string> ArtErrors)
{
    private CardBook? Book { get; init; }
    public IReadOnlyDictionary<string, string> Portraits { get; private init; } = new Dictionary<string, string>();

    public CardData? FindCard(int id) => Book?.Contains(id) == true ? Book[id] : null;

    public static string ExportSchema() =>
        EraConfigSchema.Export([.. PackSchema.AllDescriptors, CardData.ConfigDescriptor]);

    public static string ExportTexts(string directory, string? modsDirectory, string package)
    {
        var source = ProjectFiles.Open(directory, modsDirectory, readTranslations: false);
        var texts = source.Languages.ForExport(package);
        ReadContent(source, texts);
        return texts.Export();
    }

    public static ProjectReview Load(string directory, string? modsDirectory = null, string? locale = null)
    {
        var source = ProjectFiles.Open(directory, modsDirectory);
        var sources = CardSources(source.Scripts);
        var (pack, book) = ReadContent(source, source.Languages.Open(locale));
        var errors = Artwork.Check(source.Art, sources, pack).ToArray();
        var portraits = pack.Rivals.Select(r => r.Portrait).Concat(pack.Residents.Select(r => r.Portrait))
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(id => id, id => StoryPortraits.Resolve(id, "default", "normal", source.Art.ContainsKey, locale),
                StringComparer.Ordinal);
        return new ProjectReview(pack, book.Count, errors) { Book = book, Portraits = portraits };
    }

    private static (StoryPack Pack, CardBook Cards) ReadContent(ProjectFiles source, StoryLocalization texts)
    {
        var pack = PackReader.Read(source.Scripts, texts);
        var book = new CardBook(source.Scripts, pack.PlayDecks, pack.Residents, texts.TranslateConfig);
        texts.Validate();
        return (pack, book);
    }

    private static Dictionary<string, string> CardSources(IReadOnlyDictionary<string, string> files)
    {
        // 卡片文件名就是卡号，检查同名文件可同时指出两处冲突的位置。
        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var path in files.Keys.Where(p => p.StartsWith("data/cards/", StringComparison.Ordinal)
                                                && p.EndsWith(".erc", StringComparison.Ordinal)))
        {
            var id = Path.GetFileNameWithoutExtension(path);
            if (!sources.TryAdd(id, path))
                throw new InvalidDataException($"卡号 {id} 重复，见 {sources[id]} 和 {path}");
        }
        return sources;
    }
}
