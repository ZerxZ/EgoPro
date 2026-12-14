using EgoPro.Authoring;

namespace EgoPro.Workbench;

public static class WorkbenchCommand
{
    private const string Usage = """
        EgoPro 内容检阅
        dotnet run --project apps/workbench -- [--project 目录] [--mods 目录]
            [--rival 宿敌ID] [--resident 住民ID] [--activity 活动ID] [--reply 回信ID] [--scene 场景ID] [--preview]
        默认读取星辉城与 content/mods。外部项目需显式指定 --mods。多个筛选项取交集。
        """;

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is ["--help"] or ["-h"])
        {
            output.WriteLine(Usage);
            return 0;
        }

        try
        {
            var options = Parse(args);
            var builtIn = DefaultProject();
            var root = options.GetValueOrDefault("--project") ?? builtIn
                ?? throw new DirectoryNotFoundException("未找到星辉城示例，请用 --project 指定目录");
            var mods = options.GetValueOrDefault("--mods");
            if (mods == null && Path.TrimEndingDirectorySeparator(Path.GetFullPath(root)) == builtIn)
            {
                var defaults = Path.GetFullPath(Path.Combine(root, "..", "..", "mods"));
                if (Directory.Exists(defaults)) mods = defaults;
            }
            var project = ProjectReview.Load(root, mods);
            foreach (string issue in project.ArtErrors) error.WriteLine(issue);
            var query = new SceneQuery(options.GetValueOrDefault("--rival"), options.GetValueOrDefault("--activity"),
                options.GetValueOrDefault("--reply"), options.GetValueOrDefault("--scene"),
                options.GetValueOrDefault("--resident"));
            var scenes = query.Select(project.Pack);
            if (scenes.Length == 0) throw new InvalidDataException("筛选条件没有共同场景");
            Report.Write(output, project, query, scenes, options.ContainsKey("--preview"));
            return project.ArtErrors.Count == 0 ? 0 : 1;
        }
        catch (ArgumentException ex)
        {
            error.WriteLine(ex.Message);
            error.WriteLine(Usage);
            return 2;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            error.WriteLine(ex.Message);
            return 1;
        }
    }

    private static Dictionary<string, string> Parse(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i];
            if (key is not ("--preview" or "--project" or "--mods" or "--resident" or "--rival" or "--activity" or "--reply" or "--scene"))
                throw new ArgumentException($"未知选项 {key}");
            if (options.ContainsKey(key)) throw new ArgumentException($"重复选项 {key}");
            if (key == "--preview") options[key] = "";
            else if (++i >= args.Length || string.IsNullOrWhiteSpace(args[i]) ||
                     args[i].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"{key} 需要一个值");
            else options[key] = args[i];
        }
        return options;
    }

    private static string? DefaultProject()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            var path = Path.Combine(dir.FullName, "content", "projects", "starcity");
            if (Directory.Exists(path)) return path;
        }
        return null;
    }
}
