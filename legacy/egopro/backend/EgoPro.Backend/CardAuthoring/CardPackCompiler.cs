namespace EgoPro.Backend.CardAuthoring;

public static class CardPackCompiler
{
    /// <summary>读入独立的 cards 目录。先验证所有声明，随后一次发布到全新目录。</summary>
    public static int Build(string input, string output)
    {
        string source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(input));
        string destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(output));
        if (Directory.Exists(destination) || File.Exists(destination)
            || destination.StartsWith(source + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new IOException("请选择源目录以外、尚不存在的输出目录。");
        var cards = new Dictionary<int, CardDefinition>();
        foreach (string file in Directory.EnumerateFiles(source, "*.ers", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var card = CardDefinition.Read(File.ReadAllText(file), file);
            if (!cards.TryAdd(card.Code, card)) throw new InvalidDataException($"{file} 卡号 {card.Code} 重复。");
        }
        if (cards.Count == 0) throw new InvalidDataException("未找到卡片 .ers 文件。");
        string parent = Path.GetDirectoryName(destination)!;
        string scratch = Path.Combine(parent, $".forge-{Guid.NewGuid():N}");
        try
        {
            string scripts = Directory.CreateDirectory(Path.Combine(scratch, "script")).FullName;
            foreach (var card in cards.Values)
                File.WriteAllText(Path.Combine(scripts, $"c{card.Code}.lua"), OcgLuaWriter.Generate(card));
            CustomCardDatabase.Create(Path.Combine(scratch, "cards.cdb"), cards.Values.ToArray());
            Directory.Move(scratch, destination);
            return cards.Count;
        }
        finally
        {
            if (Directory.Exists(scratch)) Directory.Delete(scratch, true);
        }
    }
}
