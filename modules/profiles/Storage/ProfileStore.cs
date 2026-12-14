using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using EgoPro.Domain;

namespace EgoPro.Profiles;

public sealed record SaveDocument(string PackId, Duelist Profile, SavedDeck[] Cards);

public sealed record SavedProfile(Duelist Profile, byte[] Original)
{
    // RivalDecks 在 CampaignRules 中冻结。两个进度数组不对外共享。
    public Duelist Snapshot() => Profile with
    {
        CompletedToday = [.. Profile.CompletedToday],
        Discovered = [.. Profile.Discovered]
    };
}

public sealed class ProfileStore(string directory, Func<Duelist, SaveDocument> capture, Func<Guid, SaveDocument?, Duelist> validate)
{
    private const int MaxBytes = 1 << 20;
    private readonly string _directory = Path.GetFullPath(directory);
    private static readonly JsonSerializerOptions Json = new()
    {
        AllowDuplicateProperties = false,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        // 读档缺少回信字段时不能套用创建角色时的空默认值，避免重复提交。
        TypeInfoResolver = new DefaultJsonTypeInfoResolver().WithAddedModifier(static info =>
        {
            if (info.Type != typeof(Duelist)) return;
            foreach (var field in info.Properties)
                if (field.Name is nameof(Duelist.Discovered) or nameof(Duelist.ReplyId)) field.IsRequired = true;
        })
    };

    public Duelist[] List()
    {
        if (!Directory.Exists(_directory)) return [];
        var files = new DirectoryInfo(_directory).EnumerateFiles("*.json")
            .OrderByDescending(file => file.LastWriteTimeUtc).ThenBy(file => file.Name, StringComparer.Ordinal);
        var profiles = new List<Duelist>();
        foreach (var file in files)
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file.Name), "N", out var id) ||
                file.Name != FileName(id))
                continue;
            try { profiles.Add(Read(id).Snapshot()); }
            catch (CampaignException ex) when (ex.Key == "error.profile") { /* 忽略坏档，保留原件。 */ }
        }
        return profiles.ToArray();
    }

    public SavedProfile Read(Guid id)
    {
        byte[] source = ReadBytes(Path.Combine(_directory, FileName(id))) ?? throw new CampaignException("error.profile");
        try
        {
            var save = JsonSerializer.Deserialize<SaveDocument>(source, Json);
            return new SavedProfile(validate(id, save), source);
        }
        catch (JsonException) { throw new CampaignException("error.profile"); }
    }

    public SavedProfile Write(Duelist profile, SavedProfile? previous)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(capture(profile), Json);
        if (bytes.Length > MaxBytes) throw new CampaignException("error.limit");
        Directory.CreateDirectory(_directory);
        string path = Path.Combine(_directory, FileName(profile.Id));
        // 两个会话写同一档案时，后到的必须重新读档。改坏的文件也不能被自动覆盖。
        using var guard = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
            FileShare.None, 1, FileOptions.DeleteOnClose);
        if (previous is not null && !previous.Original.AsSpan().SequenceEqual(ReadBytes(path)))
            throw new CampaignException("error.stale");
        AtomicFile.Write(path, bytes, replace: previous is not null);
        return new SavedProfile(profile, bytes);
    }

    private static string FileName(Guid id) => $"{id:N}.json";

    private static byte[]? ReadBytes(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (file.Length is <= 0 or > MaxBytes) return null;
            var bytes = new byte[file.Length];
            file.ReadExactly(bytes);
            return bytes;
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

}

internal static class AtomicFile
{
    public static void Write(string path, byte[] bytes, bool replace)
    {
        string temporary = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: replace);
        }
        finally { File.Delete(temporary); }
    }
}
