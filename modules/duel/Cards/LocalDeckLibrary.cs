using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EgoPro.Cards;
using static EgoPro.Duel.LocalClientFiles;

namespace EgoPro.Duel;

/// <summary>工坊只读目录项。Missing 按缺失张数计，无法解析或卡号有歧义时不给出可导入的残缺配方。</summary>
public sealed record LocalDeckEntry(string Title, string Client, string Ydk, int Main, int Extra, int Side,
    int Missing, string Error)
{
    public int[] CoverIds { get; init; } = [];
    public string LibraryId { get; init; } = "";
    public string BotKey { get; init; } = "";
    public bool IsBot => BotKey.Length > 0;
}

/// <summary>只读已确认客户端的约定牌组目录，或玩家另行选择的 YgoMaster 结构预组。</summary>
public static class LocalDeckLibrary
{
    private const int SourceLimit = 16;
    private const int FileLimit = 512;
    private static readonly UTF8Encoding Utf8 = new(false, true);

    /// <summary>配方浏览器仅列公共 WindBot 预组，同一构筑保留优先来源。</summary>
    public static IReadOnlyList<LocalDeckEntry> Load((string Client, string Path)[] sources,
        IReadOnlyList<CardData> cards, CancellationToken token = default) =>
        ReadClients(sources, cards, token, library: false);

    /// <summary>我的卡组按文件保留各来源的普通 YDK 和公共预组，同名或同构筑也能分别选取。</summary>
    public static IReadOnlyList<LocalDeckEntry> LoadForLibrary((string Client, string Path)[] sources,
        IReadOnlyList<CardData> cards, CancellationToken token = default) =>
        ReadClients(sources, cards, token, library: true);

    private static IReadOnlyList<LocalDeckEntry> ReadClients((string Client, string Path)[] sources,
        IReadOnlyList<CardData> cards, CancellationToken token, bool library)
    {
        token.ThrowIfCancellationRequested();
        var rows = new List<LocalDeckEntry>();
        var loaded = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        var available = cards.Select(c => c.Id).ToHashSet();
        var recipes = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (client, path) in sources.Take(SourceLimit))
        {
            token.ThrowIfCancellationRequested();
            if (client is not ("mdpro" or "ygopro" or "ygopro2")) continue;
            LocalClientFiles source;
            try { source = LocalClientFiles.Resolve(client, path); }
            catch (Exception ex) when (Unreadable(ex)) { continue; }
            if (!loaded.Add(source.Database)) continue;
            if (library) ReadFolder(source, bot: false);
            ReadFolder(source, bot: true);
            if (!library && rows.Count >= FileLimit) break;
        }
        return rows;

        void ReadFolder(LocalClientFiles source, bool bot)
        {
            token.ThrowIfCancellationRequested();
            string client = source.Client;
            try
            {
                string folder = bot
                    ? Subfolder(source.Root, client == "mdpro" ? "Windbot" : "WindBot", "Decks")
                    : client == "mdpro" // MDPro3 的公共资源在 Data，Deck 与 Data 同级。
                        ? Subfolder(Path.GetDirectoryName(source.Root)!, "Deck")
                        : Subfolder(source.Root, "deck");
                var names = bot ? WindBotDecks.Labels(client, source.Root, source.Locale) : null;
                foreach (string file in library ? LibraryFiles(folder) : Files(folder, ".ydk"))
                {
                    token.ThrowIfCancellationRequested();
                    string stem = Path.GetFileNameWithoutExtension(file);
                    string title = names is null ? stem : WindBotDecks.Title(names, stem);
                    LocalDeckEntry entry;
                    try
                    {
                        var recipe = WindBotDecks.Read(ReadText(file, 64 << 10));
                        // 忽略注释、编码与分区内顺序的差异。导入仍保留高优先级来源的原顺序和每张副本。
                        if (!library && !recipes.Add(recipe.Signature())) continue;
                        int missing = recipe.Zones.Sum(zone => zone.Count(id => !available.Contains(id)));
                        entry = recipe.Entry(title, client, missing, false);
                    }
                    catch (Exception ex) when (Unreadable(ex)) { entry = Invalid(title, client); }
                    rows.Add(entry with { LibraryId = library ? FileId(client, file) : "", BotKey = bot ? stem : "" });
                    if (!library && rows.Count >= FileLimit) break;
                }
            }
            catch (Exception ex) when (Unreadable(ex)) { /* 单个目录缺失或不可读不影响其余目录。 */ }
        }
    }

    // 每个目录单独限额。只读第一层普通文件，不跟随链接或进入账号目录。
    private static IEnumerable<string> LibraryFiles(string folder) =>
        Directory.EnumerateFiles(folder, "*.ydk", new EnumerationOptions
        {
            MatchCasing = MatchCasing.CaseInsensitive,
            AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.Device
        }).Take(FileLimit).Order(StringComparer.OrdinalIgnoreCase);

    private static string FileId(string client, string file)
    {
        // 以已校验的位置区分同款客户端的多份安装。标识不含明文路径，原位编辑后保持稳定。
        string key = OperatingSystem.IsWindows() ? file.ToUpperInvariant() : file;
        return $"client:{client}:{Convert.ToHexStringLower(SHA256.HashData(Utf8.GetBytes(key)))}";
    }

    public static IReadOnlyList<LocalDeckEntry> LoadMaster(string folder, IReadOnlyList<CardData> cards,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            string root = Subfolder(folder);
            string decks;
            try { decks = Subfolder(root, "StructureDecks"); }
            catch (IOException ex) when (ex is DirectoryNotFoundException or FileNotFoundException)
            {
                root = Subfolder(root, "Data");
                decks = Subfolder(root, "StructureDecks");
            }
            var reader = new MasterDecks(ReadText(Path.Combine(root, "YdkIds.txt"), 4 << 20), cards, token);
            var results = new List<LocalDeckEntry>();
            foreach (string file in Files(decks, ".json"))
            {
                token.ThrowIfCancellationRequested();
                string id = Path.GetFileNameWithoutExtension(file);
                if (!Number(id, out int product)) continue;
                try { results.Add(reader.Read(product, ReadText(file, 128 << 10))); }
                catch (Exception ex) when (Unreadable(ex) || ex is JsonException) { results.Add(Invalid(id, "master")); }
            }
            return results;
        }
        catch (Exception ex) when (Unreadable(ex))
        {
            throw new InvalidDataException("请选择包含 StructureDecks 与 YdkIds.txt 的 YgoMaster 或 Data 目录");
        }
    }

    private static LocalDeckEntry Invalid(string title, string client) => new(title, client, "", 0, 0, 0, 0, "invalid");

    internal static IEnumerable<string> Files(string folder, string extension)
    {
        var files = Directory.EnumerateFiles(folder, "*", SearchOption.TopDirectoryOnly).Take(FileLimit + 1).ToArray();
        if (files.Length > FileLimit) throw new InvalidDataException();
        return files.Where(p => Path.GetExtension(p).Equals(extension, StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.OrdinalIgnoreCase);
    }

    // 目录已由 LocalPath 逐段校验，只接受该目录下的普通文件。以只读句柄的长度约束实际读取。
    internal static string ReadText(string path, int maximum)
    {
        using var file = LocalClientFiles.Open(path);
        if (file.Length <= 0 || file.Length > maximum) throw new InvalidDataException();
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        return Utf8.GetString(bytes).TrimStart('\uFEFF');
    }
}

internal sealed record LocalRecipe(int[] Main, int[] Extra, int[] Side)
{
    public int[] Pickups { get; init; } = [];
    internal int[][] Zones => [Main, Extra, Side];
    internal string Signature() => string.Join('|', Zones.Select(z => string.Join(',', z.Order())));

    internal LocalDeckEntry Entry(string title, string client, int missing, bool ambiguous)
    {
        string error = ambiguous ? "ambiguous" : missing != 0 ? "missing" : "";
        var ydk = new StringBuilder();
        if (error == "")
        {
            foreach (var (header, cards) in new[] { ("#main", Main), ("#extra", Extra), ("!side", Side) })
            {
                ydk.Append(header).Append('\n');
                foreach (int id in cards) ydk.Append(id).Append('\n');
            }
            if (Pickups.Length > 0)
            {
                ydk.Append("#pickup\n");
                foreach (int id in Pickups) ydk.Append('#').Append(id).Append('\n');
            }
        }
        // 封面仅用于辨认牌组，不改变分区和原始排法。
        return new(title, client, ydk.ToString(), Main.Length, Extra.Length, Side.Length, missing, error)
        {
            CoverIds = error == ""
                ? Pickups.Length > 0
                    ? [.. Pickups.Take(3)]
                    : [.. Main.Take(1).Concat(Extra.Take(1)).Concat(Main).Distinct().Take(3)]
                : []
        };
    }
}
