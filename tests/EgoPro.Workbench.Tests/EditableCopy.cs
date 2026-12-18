using System.Security.Cryptography;

namespace EgoPro.Workbench.Tests;

/// <summary>仅在当前测试输出目录创建临时包，以同格式的 1×1 像素代替大图。</summary>
internal sealed class EditableCopy : IDisposable
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
    private static readonly byte[] WebPixel = Convert.FromBase64String(
        "UklGRkAAAABXRUJQVlA4WAoAAAAQAAAAAAAAAAAAQUxQSAIAAAAAIFZQOCAYAAAAMAEAnQEqAQABAAIANCWkAANwAP77/VAA");

    public string DirectoryPath { get; } = Path.Combine(AppContext.BaseDirectory, $"fixture-{Guid.NewGuid():N}");

    private readonly string _content;

    public EditableCopy()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (!Directory.Exists(Path.Combine(directory.FullName, "content/projects/starcity")))
            directory = directory.Parent ?? throw new DirectoryNotFoundException("找不到示例工程");
        _content = Path.Combine(directory.FullName, "content");
        Copy(Path.Combine(_content, "projects/starcity"), DirectoryPath);
    }

    public string CopyMod(string id)
    {
        var mods = FileAt("mods");
        Copy(Path.Combine(_content, "mods", id), Path.Combine(mods, id));
        return mods;
    }

    private static void Copy(string source, string destination)
    {
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var ext = Path.GetExtension(file);
            if (ext is not (".erc" or ".ers" or ".erk" or ".png" or ".webp")) continue;
            var target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (ext == ".png") File.WriteAllBytes(target, Pixel);
            else if (ext == ".webp") File.WriteAllBytes(target, WebPixel);
            else File.Copy(file, target);
        }
    }

    public string FileAt(string path) => Path.Combine(DirectoryPath, path);

    public string[] Snapshot() => Directory.EnumerateFiles(DirectoryPath, "*", SearchOption.AllDirectories)
        .Order(StringComparer.Ordinal)
        .Select(file => $"{file} {Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file)))}").ToArray();

    public void Dispose() => Directory.Delete(DirectoryPath, recursive: true);
}
