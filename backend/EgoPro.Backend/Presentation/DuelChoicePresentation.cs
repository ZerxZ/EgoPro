namespace EgoPro.Backend.Presentation;

/// <summary>只在协议边界解读上游选项，不让本地化后的显示文字决定用户操作。</summary>
public readonly record struct DuelChoicePresentation(string Label, bool Finish, string Position, bool IsOpponent)
{
    public static DuelChoicePresentation Parse(string kind, string label, string zone, bool isOption)
    {
        string position = "";
        if (kind == "position")
        {
            int start = label.LastIndexOf('(');
            if (start >= 0 && label.EndsWith(')'))
            {
                string token = label[(start + 1)..^1];
                if (token is "FaceUpAttack" or "FaceDownAttack" or "FaceUpDefence" or "FaceDownDefence")
                    position = token;
            }
        }
        bool finish = kind == "finish" && label.EndsWith("(Finish)", StringComparison.Ordinal);
        bool opponent = zone.StartsWith("1:", StringComparison.Ordinal) || zone.StartsWith("对方", StringComparison.Ordinal);
        int colon = isOption ? label.IndexOf('：') : -1;
        if (colon > 0 && label.StartsWith("选项 #", StringComparison.Ordinal))
            label = label[(colon + 1)..].Trim();
        return new(label, finish, position, opponent);
    }
}
