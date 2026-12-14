namespace EgoPro.Backend;

// 档案只保存选择和成绩，不存译文、脚本或跨会话的决斗凭据。
public sealed class CircuitProgress
{
    internal Guid Instance { get; } = Guid.NewGuid();
    public List<CircuitReply> Replies { get; set; } = [];
    public long Revision { get; set; }
    public string Inquiry { get; set; } = "opening";
    public string Source { get; set; } = "";
    public string Invitation { get; set; } = "invite";
    public string Investigation { get; set; } = "letter";
    public string Bike { get; set; } = "";
    public int TrainingStep { get; set; }
    public HashSet<string> Licenses { get; set; } = [];
    public Dictionary<int, CircuitSeason> Seasons { get; set; } = [];
}

public sealed class CircuitSeason
{
    public bool Registered { get; set; }
    public int Wins { get; set; }
    public int Matches { get; set; }
    public int Score { get; set; }
    public string LastResult { get; set; } = "";
    public int Loan { get; set; }
    public bool LoanVictory { get; set; }
    public bool OwnedVictory { get; set; }
}

public sealed record CircuitReply(string Page, string Node, string Action, int Day, int Minute);
public sealed record CircuitLine(string Name, string Message, string Date, bool Sent);

public sealed record CircuitBout(string Stamp, int Season, int Wins, string PlayerDeckId,
    string BotDeckId, string Opponent, int Award, int Minutes)
{
    public bool Owned { get; init; }
    internal YGOProSharp.Core.YdkDeckData? Player { get; init; }
    internal YGOProSharp.Core.YdkDeckData? Opposing { get; init; }
}

public sealed record CircuitTab(string Id, string Title, string Detail, bool Pending);
public sealed record CircuitOption(string Id, string Text, string Destination = "");
public sealed record CircuitView(string Id, string Stamp, string Date, CircuitTab[] Tabs, string Art,
    string Title, string Caption, string Speaker, string Body, string Note, string Meter,
    int Value, int Maximum, CircuitOption[] Options);
