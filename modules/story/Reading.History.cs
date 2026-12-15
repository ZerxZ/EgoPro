using System.Globalization;
using EgoPro.Domain;

namespace EgoPro.Journey;

public sealed record HistoryLine(string Speaker, string Text, int? Target);

public sealed partial class Reading
{
    private bool _open;

    // 已经读完的可见句子仍可查阅。不能通过回退重放一条明确排除在历史之外的台词。
    private int FirstReplayable()
    {
        if (!_open) return Index;
        var lines = pack.Scenes[Scene];
        for (int i = Index; i >= 0; i--)
            if (!lines[i].IncludeInBacklog) return i + 1;
        return 0;
    }

    public IEnumerable<HistoryLine> HistoryEntries(string name, Duelist? duelist)
    {
        int first = FirstReplayable();
        for (int i = 0; i < Index; i++)
        {
            var line = pack.Scenes[Scene][i];
            if (line.IncludeInBacklog)
                yield return new(line.Speaker, RenderText(line.Text, name, duelist), i >= first ? i : null);
        }
    }

    public IEnumerable<(string Speaker, string Text)> History(string name, Duelist? duelist) =>
        HistoryEntries(name, duelist).Select(line => (line.Speaker, line.Text));

    private bool Rewind(string value)
    {
        if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int target) ||
            target >= Index || target < FirstReplayable())
            throw new CampaignException("error.intent");

        Index = target;
        Beat = 0;
        AutoPlay = false;
        Resumed = false;
        SavePosition();
        return true;
    }
}
