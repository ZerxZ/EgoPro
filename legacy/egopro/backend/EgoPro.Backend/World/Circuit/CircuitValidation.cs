namespace EgoPro.Backend;

// 可热载的脚本负责提供选项、目标和时间。宿主拒绝跳过同意或写入未知进度。
internal static class CircuitValidation
{
    internal static bool AllowsInquiry(string node, string action, string next) => (node, action, next) switch
    {
        ("opening", "seminar", "classroom") or ("opening", "report", "scorecard") or
            ("opening", "deposit", "custody") => true,
        ("classroom" or "scorecard" or "custody", "compare", "compare") => true,
        ("compare", "extra_turn", "mismatch") => true,
        ("compare" or "mismatch", "exit_log", "witness") => true,
        ("witness", "consent", "decision") => true,
        ("decision", "hold", "hold") => true,
        ("decision" or "hold", "submit", "shared") or ("decision" or "hold", "redact", "anonymous") => true,
        _ => false
    };

    internal static CircuitProgress Restore(CircuitProgress? state)
    {
        var p = state ?? new();
        p.Licenses ??= [];
        p.Licenses.RemoveWhere(id => id is not ("sun" or "night"));
        p.Replies ??= [];
        p.Replies.RemoveAll(m => m is null || m.Page is not ("hayate" or "shiori"));
        if (p.Invitation is not ("invite" or "later" or "quiz" or "retry" or "learned")) p.Invitation = "invite";
        if (p.Investigation is not ("letter" or "stamp" or "safe" or "hint" or "consent" or "sealed" or "archive"))
            p.Investigation = "letter";
        if (p.Bike is not ("sun" or "night") || p.TrainingStep is < -1 or > 10)
        {
            p.Bike = "";
            p.TrainingStep = 0;
        }
        if (p.Inquiry is not ("opening" or "classroom" or "scorecard" or "custody" or "compare" or "mismatch"
            or "witness" or "decision" or "hold" or "shared" or "anonymous")) p.Inquiry = "opening";
        if (p.Source is not ("seminar" or "report" or "deposit") || p.Inquiry == "opening") p.Source = "";
        p.Seasons ??= [];
        foreach (var (key, season) in p.Seasons.ToArray())
        {
            if (key < 0 || season is null)
            {
                p.Seasons.Remove(key);
                continue;
            }
            season.Loan = Math.Clamp(season.Loan, 0, 2);
            season.Matches = Math.Clamp(season.Matches, 0, 90 * 1440);
            season.Wins = Math.Clamp(season.Wins, 0, Math.Min(season.Matches, 5));
            season.Score = Math.Clamp(season.Score, 0, season.Wins * 1000);
            if (season.LastResult is not ("win" or "draw" or "loss")) season.LastResult = "";
        }
        return p;
    }
}
