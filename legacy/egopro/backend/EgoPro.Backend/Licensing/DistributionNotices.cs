namespace EgoPro.Backend;

/// <summary>直接使用随程序集嵌入的许可原文，离线部署无需访问源码目录。</summary>
internal static class DistributionNotices
{
    private const string Prefix = "Distribution.";

    public static string Read(string name)
    {
        using var stream = typeof(DistributionNotices).Assembly.GetManifestResourceStream(Prefix + name)
            ?? throw new InvalidOperationException($"Missing license resource: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    public static void Export(string directory)
    {
        foreach (var resource in typeof(DistributionNotices).Assembly.GetManifestResourceNames())
        {
            if (!resource.StartsWith(Prefix, StringComparison.Ordinal))
                continue;
            var name = resource[Prefix.Length..];
            var path = Path.Combine(directory, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, Read(name));
        }
    }
}
