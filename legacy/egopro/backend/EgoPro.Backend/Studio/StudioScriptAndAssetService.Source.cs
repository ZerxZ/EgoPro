using System.Text;

namespace EgoPro.Backend.Studio;

public static partial class StudioScriptAndAssetService
{
    // 保留未编辑的行（包括 @EVENT 优先级、条件、注释和原换行）。更换视图不产生修改。
    public static string SourceFromBlocks(StudioScriptDocument doc)
    {
        string source = doc.RawSource;
        var original = ParseBlocks(source);
        var originalLines = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var block in original)
            originalLines.TryAdd(block.RawLine, SerializeBlocks([block]).TrimEnd('\r', '\n'));
        string newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        string[] lines = source.ReplaceLineEndings("\n").Split('\n');

        string Render(StudioScriptBlock block)
        {
            string code = SerializeBlocks([block]).TrimEnd('\r', '\n');
            return originalLines.TryGetValue(block.RawLine, out var before) && before == code ? block.RawLine : code;
        }

        if (doc.Blocks.Count == original.Count)
        {
            int index = 0;
            for (int i = 0; i < lines.Length; i++)
                if (!string.IsNullOrWhiteSpace(lines[i])) lines[i] = Render(doc.Blocks[index++]);
            return string.Join(newline, lines);
        }

        return string.Join(newline, doc.Blocks.Select(Render)) + newline;
    }

    public static (bool Success, string Message) SaveDocument(StudioScriptDocument doc, bool syncBlocksToSource = true)
    {
        if (doc.IsPreview || string.IsNullOrWhiteSpace(doc.FilePath))
            return (false, "预览文档没有可写入的项目路径。");

        string source = syncBlocksToSource ? SourceFromBlocks(doc) : doc.RawSource;
        try
        {
            string? dir = Path.GetDirectoryName(doc.FilePath);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            string temp = doc.FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, source, new UTF8Encoding(false));
                File.Move(temp, doc.FilePath, overwrite: true);
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return (false, ex.Message);
        }

        doc.RawSource = source;
        if (!syncBlocksToSource) doc.Blocks = ParseBlocks(source);
        doc.IsDirty = false;
        doc.BranchCount = doc.Blocks.Count(static b => b.Kind == StudioBlockKind.Choice);
        doc.Speakers = doc.Blocks
            .Where(static b => b.Kind == StudioBlockKind.Dialogue && !string.IsNullOrWhiteSpace(b.Speaker))
            .Select(static b => b.Speaker)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return (true, $"✓ 已保存剧本：{doc.RelativePath}");
    }
}
