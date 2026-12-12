using EgoPro.Backend.Content;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// 统一探测与枚举外部 <c>scripts/</c> 及启用 Mod <c>mods/&lt;id&gt;/scripts/</c> 下的 <c>.ers</c> / <c>.erk</c> 脚本文件。
/// 保证无论是通过 <see cref="DuelBackendService"/> 启动还是独立无头单元测试构造服务，均自动挂载外置脚本并在Mod拓扑序下支持覆写。
/// </summary>
public static class EraScriptFileLocator
{
    public static string? ProbeDefaultScriptsDirectory()
    {
        string cwd = "";
        try { cwd = Directory.GetCurrentDirectory(); } catch { }

        string[] candidates =
        [
            !string.IsNullOrWhiteSpace(cwd) && !EraGameContentRegistry.IsProtectedSystemRoot(cwd) ? Path.Combine(cwd, "scripts") : "",
            !string.IsNullOrWhiteSpace(AppContext.BaseDirectory) && !EraGameContentRegistry.IsProtectedSystemRoot(AppContext.BaseDirectory) ? Path.Combine(AppContext.BaseDirectory, "scripts") : "",
        ];

        foreach (string c in candidates)
        {
            if (HasAnyEraScripts(c))
                return Path.GetFullPath(c);
        }

        string? cur = (AppContext.BaseDirectory ?? "").TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        for (int i = 0; i < 8 && !string.IsNullOrEmpty(cur); i++)
        {
            if (EraGameContentRegistry.IsProtectedSystemRoot(cur))
                break;

            string probe = Path.Combine(cur, "scripts");
            if (HasAnyEraScripts(probe))
                return Path.GetFullPath(probe);

            try { cur = Directory.GetParent(cur)?.FullName; }
            catch { break; }
        }

        return null;
    }

    public static IReadOnlyList<string> DiscoverScriptFiles(EgoProWorkspaceLocator? workspace = null)
    {
        var files = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void CollectFromDir(string? dir)
        {
            if (string.IsNullOrWhiteSpace(dir) || EraGameContentRegistry.IsProtectedSystemRoot(dir))
                return;

            try
            {
                if (!Directory.Exists(dir))
                    return;

                foreach (string path in Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories)
                             .Where(IsEraScriptOrKojo)
                             .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
                {
                    string full = Path.GetFullPath(path);
                    if (seen.Add(full))
                        files.Add(full);
                }
            }
            catch
            {
            }
        }

        CollectFromDir(ProbeDefaultScriptsDirectory());

        if (workspace is not null)
        {
            foreach (string path in workspace.EnumerateEraScriptFiles())
            {
                if (!File.Exists(path) || !IsEraScriptOrKojo(path))
                    continue;
                string full = Path.GetFullPath(path);
                if (seen.Add(full))
                    files.Add(full);
            }
        }

        return files;
    }

    internal static bool IsActivityRule(string path) =>
        path.EndsWith(".activity.ers", StringComparison.OrdinalIgnoreCase);

    public static bool IsEraScriptOrKojo(string path) =>
        path.EndsWith(".ers", StringComparison.OrdinalIgnoreCase) ||
        path.EndsWith(".erk", StringComparison.OrdinalIgnoreCase);

    private static bool HasAnyEraScripts(string? dir)
    {
        if (string.IsNullOrWhiteSpace(dir) || EraGameContentRegistry.IsProtectedSystemRoot(dir))
            return false;
        try
        {
            return Directory.Exists(dir) &&
                   Directory.EnumerateFiles(dir, "*.*", SearchOption.AllDirectories).Any(IsEraScriptOrKojo);
        }
        catch
        {
            return false;
        }
    }
}
