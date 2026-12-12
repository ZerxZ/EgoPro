namespace EgoPro.Backend;

/// <summary>新工程和导出目录共用仓库中的指南，调用方决定是否保留已有文件。</summary>
internal static class WorkspaceTemplates
{
    internal static IEnumerable<(string Directory, string File)> Guides(EgoProWorkspaceLocator workspace, string avatars)
    {
        yield return (avatars, "README_头像使用说明.txt");
        yield return (workspace.DecksRoot, "README_卡组目录说明.txt");
        yield return (workspace.ScriptsRoot, "README_SCRIPTS.txt");
        yield return (workspace.DataRoot, "README_DATA.txt");
        yield return (workspace.PackageRoot, "README_PACKAGE.txt");
        yield return (workspace.ModsRoot, "README_MODS.txt");
        yield return (workspace.LocalizationRoot, "README_LOCALIZATION.md");
    }

    internal static string Read(string name)
    {
        using var stream = typeof(WorkspaceTemplates).Assembly.GetManifestResourceStream("Templates." + name)
            ?? throw new InvalidOperationException($"Missing workspace template: {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    internal static void Write(string path) => File.WriteAllText(path, Read(Path.GetFileName(path)));
}
