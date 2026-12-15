using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EgoPro.Profiles;

public sealed record ReadingPosition(string Scene, string Version, int Index, int Day, string? Activity, int Beat = 0);
public sealed record ReadingSave(ReadingPosition? Position, Dictionary<string, int> ReadThrough);

/// <summary>阅读进度独立于世界档案。只记录场景位置和已读前缀，不保存台词、姓名或结算数据。</summary>
public sealed class ReadingStore(string directory, string pack, bool lobby)
{
    private const int Limit = 1024 * 1024;
    private readonly string _folder = Path.Combine(directory, "reading");
    private readonly string _pack = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pack)));
    private string FileName(Guid? owner) => Path.Combine(_folder,
        $"{_pack}.{(lobby ? "lobby" : "story")}.{owner?.ToString("N") ?? "guest"}.reading");

    public ReadingSave Load(Guid? owner)
    {
        try
        {
            using var file = File.Open(FileName(owner), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length is > 0 and <= Limit &&
                JsonSerializer.Deserialize<ReadingSave>(file) is { ReadThrough: not null } save)
                return save;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // 缺失或损坏的书签不能阻止玩家读取有效世界档案。
        }
        return new(null, []);
    }

    public bool TryWrite(Guid? owner, ReadingSave save)
    {
        try
        {
            var bytes = JsonSerializer.SerializeToUtf8Bytes(save);
            if (bytes.Length > Limit) return false;
            Directory.CreateDirectory(_folder);
            AtomicFile.Write(FileName(owner), bytes, replace: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // 活动可能已经提交，书签写入失败时不能要求重做上一项行动。
            return false;
        }
    }
}
