using EgoGui.Codegen;
using EgoGui.Markup;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    PrintHelp();
    return 0;
}

var cmd = args[0].ToLowerInvariant();
return cmd switch
{
    "gen" => RunGen(args[1..]),
    "check" => RunCheck(args[1..]),
    _ => Fail($"Unknown command '{args[0]}'. Run 'egogui --help'."),
};

static int RunGen(string[] rest)
{
    if (rest.Length == 0)
        return Fail("Missing input file. Usage: egogui gen <file.egox|.html|.uxml> --lang csharp|imgui|erascript|lua|luau|egox [-o <out>]");

    var inputPath = rest[0];
    if (!File.Exists(inputPath))
        return Fail($"Input file not found: {inputPath}");

    var lang = "csharp";
    string? outPath = null;
    string? overrideName = null;
    string? overrideNs = null;

    for (var i = 1; i < rest.Length; i++)
    {
        switch (rest[i])
        {
            case "--lang" or "-l" when i + 1 < rest.Length:
                lang = rest[++i].ToLowerInvariant();
                break;
            case "-o" or "--out" when i + 1 < rest.Length:
                outPath = rest[++i];
                break;
            case "--name" when i + 1 < rest.Length:
                overrideName = rest[++i];
                break;
            case "--ns" or "--namespace" when i + 1 < rest.Length:
                overrideNs = rest[++i];
                break;
        }
    }

    var target = lang switch
    {
        "csharp" or "cs" or "csharp-partial" => EgoCodegenTarget.CSharpPartial,
        "imgui" or "csharp-imgui" => EgoCodegenTarget.CSharpImGui,
        "erascript" or "ers" => EgoCodegenTarget.EraScript,
        "lua" or "lua51" or "lua54" => EgoCodegenTarget.Lua,
        "luau" => EgoCodegenTarget.Luau,
        "egox" => EgoCodegenTarget.Egox,
        _ => (EgoCodegenTarget)(-1),
    };

    if ((int)target < 0)
        return Fail($"Unsupported --lang '{lang}'. Supported: csharp, imgui, erascript, lua, luau, egox.");

    try
    {
        var source = File.ReadAllText(inputPath);
        var fallbackName = Path.GetFileNameWithoutExtension(inputPath);
        var bp = EgoMarkupParser.ParseEgox(source, fallbackName);
        var generated = EgoCodeGenerator.Generate(bp, new EgoCodegenOptions(target, overrideName, overrideNs));

        if (!string.IsNullOrWhiteSpace(outPath))
        {
            var dir = Path.GetDirectoryName(Path.GetFullPath(outPath));
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.WriteAllText(outPath, generated);
            Console.WriteLine($"[egogui] Generated {target} -> {outPath} ({generated.Length} chars)");
        }
        else
        {
            Console.Write(generated);
        }
        return 0;
    }
    catch (Exception ex)
    {
        return Fail($"Generation failed: {ex.Message}");
    }
}

static int RunCheck(string[] rest)
{
    if (rest.Length == 0)
        return Fail("Missing input file. Usage: egogui check <file.egox|.html|.uxml>");

    var inputPath = rest[0];
    if (!File.Exists(inputPath))
        return Fail($"Input file not found: {inputPath}");

    try
    {
        var source = File.ReadAllText(inputPath);
        var bp = EgoMarkupParser.ParseEgox(source, Path.GetFileNameWithoutExtension(inputPath));
        var nodeCount = CountNodes(bp.Root);
        Console.WriteLine($"[egogui] OK: {bp.Name} ({nodeCount} nodes, {bp.Props.Count} props, {bp.Styles.Count} style rules)");
        return 0;
    }
    catch (Exception ex)
    {
        return Fail($"Check failed: {ex.Message}");
    }
}

static int CountNodes(EgoBlueprintNode n)
{
    var sum = 1;
    for (var i = 0; i < n.Children.Count; i++)
        sum += CountNodes(n.Children[i]);
    return sum;
}

static int Fail(string msg)
{
    Console.Error.WriteLine($"[egogui] ERROR: {msg}");
    return 1;
}

static void PrintHelp()
{
    Console.WriteLine("""
        egogui — EgoGui Blueprint Validator & Multi-Language Code Generator

        Commands:
          egogui gen <file> --lang <target> [-o <outFile>] [--name <Name>] [--ns <Namespace>]
            Targets: csharp | imgui | erascript | lua | luau | egox
          egogui check <file>
            Validates .egox / .html / .uxml markup and CSS rules.
        """);
}
