namespace EgoPro.Profiles;

/// <summary>每个角色只保留一场，战果另存。缺失或损坏的回放不影响故事档。</summary>
public sealed class ReplayStore(string root)
{
    private const int MaxBytes = 4 << 20;
    private readonly string _directory = Path.Combine(root, "replays");
    private string Location(Guid owner) => Path.Combine(_directory, $"{owner:N}.board");

    public void Write(Guid owner, byte[] data)
    {
        if (owner == Guid.Empty || data.Length is <= 0 or > MaxBytes) return;
        Directory.CreateDirectory(_directory);
        AtomicFile.Write(Location(owner), data, replace: true);
    }

    public byte[] Read(Guid owner)
    {
        try
        {
            using var source = new FileStream(Location(owner), FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
            if (source.Length is <= 0 or > MaxBytes) return [];
            var data = new byte[source.Length];
            source.ReadExactly(data);
            return data;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }
}
