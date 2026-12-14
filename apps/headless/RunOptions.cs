namespace EgoPro.Headless;

internal sealed record RunOptions(string Root, string Mode, int Rounds, string? Start, string[]? Seats)
{
    public static RunOptions Parse(string[] args)
    {
        string root = "content/projects/starcity";
        int rounds = 1;
        string? start = null, mode = null;
        string[]? seats = null;
        for (int i = 0; i < args.Length; i += 2)
        {
            if (i + 1 == args.Length) throw new ArgumentException($"缺少参数值 {args[i]}");
            string value = args[i + 1];
            switch (args[i])
            {
                case "--project" when !string.IsNullOrWhiteSpace(value): root = value; break;
                case "--start" when !string.IsNullOrWhiteSpace(value): start = value; break;
                case "--seats": seats = value.Split(',', StringSplitOptions.TrimEntries); break;
                case "--mode" when value is "single" or "tag" or "both": mode = value; break;
                case "--rounds" when int.TryParse(value, out rounds) && rounds is >= 1 and <= 100: break;
                default: throw new ArgumentException($"参数无效 {args[i]} {value}，用 --help 查看帮助");
            }
        }
        if (seats != null)
        {
            if (start != null || seats.Length is not (2 or 4) || seats.Any(string.IsNullOrEmpty))
                throw new ArgumentException("--seats 需要两个或四个卡组 ID，不能和 --start 同用。");
            string expected = seats.Length == 2 ? "single" : "tag";
            if (mode != null && mode != expected) throw new ArgumentException("--mode 与指定席位数不符。");
            mode = expected;
        }
        return new RunOptions(root, mode ?? "both", rounds, start, seats);
    }
}
