using EgoGui.Markup;

if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
{
    PrintHelp();
    return 0;
}

var cmd = args[0].ToLowerInvariant();
return cmd switch
{
    "check" => RunCheck(args[1..]),
    _ => Fail($"Unknown command '{args[0]}'. Run 'egogui --help'."),
};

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
        egogui check <file.egox|.html|.uxml>
          Parse a UI blueprint and report node, prop and style counts.
        """);
}
