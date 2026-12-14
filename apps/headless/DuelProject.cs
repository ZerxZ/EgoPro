using EgoPro.Content;
using EgoPro.Duel;

namespace EgoPro.Headless;

/// <summary>纯对局只读卡片、牌组与对应脚本。没有故事、角色和用户目录也能开局。</summary>
public static class DuelProject
{
    public static NativeArena Open(string root)
    {
        var files = new Dictionary<string, string>(StringComparer.Ordinal);
        Read("data/cards", "*.erc");
        Read("data/decks", "*.erc");
        if (Directory.Exists(Path.Combine(root, "data/free_decks"))) Read("data/free_decks", "*.erc");
        Read("scripts/cards", "*.lua");
        return new NativeArena(files, DeckReader.Read(files));

        void Read(string folder, string pattern)
        {
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint,
                IgnoreInaccessible = false, MatchCasing = MatchCasing.CaseSensitive
            };
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, folder), pattern, options))
            {
                string key = Path.GetRelativePath(root, file).Replace('\\', '/');
                files.Add(key, File.ReadAllText(file));
            }
        }
    }
}
