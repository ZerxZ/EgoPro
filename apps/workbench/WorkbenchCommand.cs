using EgoPro.Authoring;

namespace EgoPro.Workbench;

public static class WorkbenchCommand
{
    private const string Usage = """
        EgoPro 内容检阅
        dotnet run --project apps/workbench -- [--project 目录] [--mods 目录]
            [--rival 宿敌ID] [--resident 住民ID] [--activity 活动ID] [--reply 回信ID] [--scene 场景ID] [--locale 语言] [--preview]
        用 --card 卡号 [--locale 语言] [--preview] 检阅单张卡，预览包含完整卡文。
        用 --export-text @base 或 --export-text ModID 输出原文 JSON。
        用 --export-schema 单独输出供 EraScript 编辑器读取的配置目录 JSON。
        默认读取星辉城与 content/mods。外部项目需显式指定 --mods。多个筛选项取交集。
        """;

    public static int Run(string[] args, TextWriter output, TextWriter error)
    {
        if (args is ["--help"] or ["-h"])
        {
            output.WriteLine(Usage);
            return 0;
        }

        if (args is ["--export-schema"])
        {
            output.WriteLine(ProjectReview.ExportSchema());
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
            if (options.TryGetValue("--export-text", out var package))
            {
                if (options.Keys.Any(key => key is not ("--export-text" or "--project" or "--mods")))
                    throw new ArgumentException("--export-text 仅可搭配 --project 和 --mods");
                output.WriteLine(ProjectReview.ExportTexts(root, mods, package));
                return 0;
            }
            int? cardId = RequestedCard(options);
            var project = ProjectReview.Load(root, mods, options.GetValueOrDefault("--locale"));
            foreach (string issue in project.ArtErrors) error.WriteLine(issue);
            bool preview = options.ContainsKey("--preview");
            if (cardId is int id)
            {
                Report.WriteCard(output, project, id, preview);
                return project.ArtErrors.Count == 0 ? 0 : 1;
            }
            var query = new SceneQuery(options.GetValueOrDefault("--rival"), options.GetValueOrDefault("--activity"),
                options.GetValueOrDefault("--reply"), options.GetValueOrDefault("--scene"),
                options.GetValueOrDefault("--resident"));
            var scenes = query.Select(project.Pack);
            if (scenes.Length == 0) throw new InvalidDataException("筛选条件没有共同场景");
            Report.Write(output, project, query, scenes, preview);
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

    private static int? RequestedCard(IReadOnlyDictionary<string, string> options)
    {
        if (!options.TryGetValue("--card", out string? number)) return null;
        if (options.Keys.Any(key => key is not ("--card" or "--project" or "--mods" or "--locale" or "--preview")))
            throw new ArgumentException("--card 不能搭配场景筛选项");
        if (!int.TryParse(number, System.Globalization.NumberStyles.None,
            System.Globalization.CultureInfo.InvariantCulture, out int id) || id <= 0)
            throw new ArgumentException("--card 需要正整数卡号");
        return id;
    }

    private static Dictionary<string, string> Parse(string[] args)
    {
        var options = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            string key = args[i];
            if (key is not ("--preview" or "--card" or "--locale" or "--export-text" or "--project" or "--mods" or "--resident" or "--rival" or "--activity" or "--reply" or "--scene"))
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
