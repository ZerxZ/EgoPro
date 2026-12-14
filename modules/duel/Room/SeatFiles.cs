using EgoPro.Domain;

namespace EgoPro.Duel.Room;

/// <summary>WindBot 要求实际的 YDK 文件。路径完全由本局产生，避免使用包名或不可信的卡组 ID 构建路径。</summary>
internal sealed class SeatFiles : IDisposable
{
    public string DirectoryPath { get; } = Directory.CreateDirectory(
        Path.Combine(AppContext.BaseDirectory, $"duel-{Guid.NewGuid():N}")).FullName;
    private readonly List<string> _created = [];

    public string Write(int seat, Deck deck)
    {
        string name = Path.Combine(DirectoryPath, $"{seat}.ydk");
        using var output = new StreamWriter(File.Open(name, FileMode.CreateNew, FileAccess.Write));
        _created.Add(name);
        output.WriteLine("#main");
        foreach (int code in deck.Main) output.WriteLine(code);
        output.WriteLine("#extra");
        foreach (int code in deck.Extra) output.WriteLine(code);
        output.WriteLine("!side");
        return name;
    }

    public void Dispose()
    {
        foreach (var path in _created) File.Delete(path);
        Directory.Delete(DirectoryPath);
    }
}
