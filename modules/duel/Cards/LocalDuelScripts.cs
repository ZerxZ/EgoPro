using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using EgoPro.Cards;
using YGOProSharp.Abstractions.Ocg;

namespace EgoPro.Duel;

/// <summary>界面只据此选择预设提示。不得展示底层文件系统错误或 Lua 内容。</summary>
public sealed class LocalDuelScriptException : IOException
{
    internal LocalDuelScriptException(string message) : base(message) { }
}

/// <summary>开局前冻结同库卡片及三个公共函数库，运行时查表，原生回调绝不读磁盘或展开路径。</summary>
internal sealed partial class LocalDuelScripts : IScriptProvider
{
    private static readonly string[] Libraries = ["constant.lua", "utility.lua", "procedure.lua"];
    private const int MaxArchive = 64 << 20;
    private const int MaxScripts = 1024;
    private const int MaxEntries = 50_010;
    private readonly Dictionary<string, byte[]> _scripts = new(StringComparer.Ordinal);
    private int _remaining = MaxArchive;

    private LocalDuelScripts() { }

    public bool TryGetScript(string scriptName, out byte[] script)
    {
        if (scriptName.StartsWith("./", StringComparison.Ordinal)) scriptName = scriptName[2..];
        if (scriptName.StartsWith("script/", StringComparison.Ordinal)) scriptName = scriptName[7..];
        if (_scripts.TryGetValue(scriptName, out var bytes))
        {
            script = bytes;
            return true;
        }
        script = [];
        return false;
    }

    internal static IScriptProvider Load(LocalClientFiles source, IReadOnlyDictionary<int, CardData> cards,
        HashSet<int> required, CancellationToken token)
    {
        var result = new LocalDuelScripts();
        try
        {
            string root = source.Client == "ygopro2" ? LocalClientFiles.Subfolder(source.Root, "data") : source.Root;
            // 只在标准位置不存在时尝试同目录另一种布局。损坏、链接或缺文件都不能拼接补齐。
            bool loose = source.Client == "ygopro";
            try { File.GetAttributes(Path.Combine(root, loose ? "script" : "script.zip")); }
            catch (IOException ex) when (ex is FileNotFoundException or DirectoryNotFoundException) { loose = !loose; }
            if (loose) result.ReadFolder(root, cards, required, token);
            else result.ReadArchive(root, cards, token);
        }
        catch (Exception ex) when (LocalClientFiles.Unreadable(ex))
        {
            token.ThrowIfCancellationRequested();
            throw new LocalDuelScriptException("请检查所选客户端的 script 目录或 script.zip，无法安全读取本局脚本");
        }
        foreach (var library in Libraries)
            if (!result._scripts.ContainsKey(library)) throw new LocalDuelScriptException($"客户端缺少公共脚本 {library}");
        foreach (int code in required)
            if (!result._scripts.ContainsKey($"c{code}.lua")) throw new LocalDuelScriptException($"客户端缺少卡片 {code} 的效果脚本");
        token.ThrowIfCancellationRequested();
        return result;
    }

    private static bool Allowed(string name, IReadOnlyDictionary<int, CardData> cards)
    {
        if (Array.IndexOf(Libraries, name) >= 0) return true;
        return name.Length is >= 6 and <= 15 && name[0] == 'c' && name[1] != '0' &&
               name.EndsWith(".lua", StringComparison.Ordinal) &&
               LocalClientFiles.Number(name.AsSpan(1, name.Length - 5), out int code) && cards.ContainsKey(code);
    }

    // 仅追踪明确的卡片脚本名、类表和固定编号调用，避免把伤害值、卡组限定或整张常量表当成依赖。
    [GeneratedRegex(@"--[^\r\n]*|\bc(?<code>[1-9][0-9]{0,9})\s*[.:]|\b(?:CopyEffect|ReplaceEffect|LoadCardScript|GetMetatable)\s*\(\s*(?<code>[1-9][0-9]{0,9})\b|\bCreateToken\s*\([^,\r\n]{1,64},\s*(?<code>[1-9][0-9]{0,9})\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex References();

    private void ReadFolder(string root, IReadOnlyDictionary<int, CardData> cards, HashSet<int> required,
        CancellationToken token)
    {
        string folder = LocalClientFiles.Subfolder(root, "script");
        _remaining = 16 << 20;
        var pending = new Queue<string>(Libraries);
        foreach (int code in required) pending.Enqueue($"c{code}.lua");
        while (pending.TryDequeue(out var name))
        {
            token.ThrowIfCancellationRequested();
            using (var file = LocalClientFiles.Open(Path.Combine(folder, name))) Add(name, file, file.Length);
            var text = Encoding.UTF8.GetString(_scripts[name]);
            foreach (Match match in References().Matches(text))
            {
                if (!LocalClientFiles.Number(match.Groups["code"].ValueSpan, out int id) ||
                    !cards.TryGetValue(id, out var card) || !LocalDuelSource.NeedsScript(card)) continue;
                int dependency = card.AlsoCode > 0 ? card.AlsoCode : id;
                if (!cards.ContainsKey(dependency) || !required.Add(dependency)) continue;
                if (required.Count > MaxScripts) throw new InvalidDataException();
                pending.Enqueue($"c{dependency}.lua");
            }
        }
    }

    // 压缩包只需一个文件句柄，可以一并冻结整库编号脚本，支持对局中动态生成的卡号。
    private void ReadArchive(string root, IReadOnlyDictionary<int, CardData> cards, CancellationToken token)
    {
        using var file = LocalClientFiles.Open(Path.Combine(root, "script.zip"));
        if (file.Length is < 22 or > MaxArchive) throw new InvalidDataException();
        int count = LocalCardArchive.CheckDirectory(file);
        if (count > MaxEntries) throw new InvalidDataException();
        using var archive = new ZipArchive(file, ZipArchiveMode.Read);
        if (archive.Entries.Count != count) throw new InvalidDataException();
        foreach (var entry in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            string name = entry.FullName;
            if (name.StartsWith("script/", StringComparison.Ordinal)) name = name[7..];
            if (!Allowed(name, cards)) continue;
            if (entry.IsEncrypted || entry.CompressedLength is <= 0 or > OcgScriptSecurity.MaxScriptBytes + 65536)
                throw new InvalidDataException();
            using var input = entry.Open();
            Add(name, input, entry.Length);
        }
    }

    private void Add(string name, Stream input, long length)
    {
        if (length is <= 0 or > OcgScriptSecurity.MaxScriptBytes || length > _remaining || _scripts.ContainsKey(name))
            throw new InvalidDataException();
        var bytes = new byte[(int)length];
        input.ReadExactly(bytes);
        var body = bytes.AsSpan();
        if (body.StartsWith("\uFEFF"u8)) body = body[3..];
        if (input.ReadByte() != -1 || !body.ContainsAnyExcept(" \t\r\n"u8) ||
            !OcgScriptSecurity.IsSafeLuaScriptPayload(bytes, out _))
            throw new InvalidDataException();
        _remaining -= bytes.Length;
        _scripts.Add(name, bytes);
    }
}
