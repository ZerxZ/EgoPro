namespace EgoPro.Backend;

public sealed partial class DeckEditSession
{
    /// <summary>在编辑变更时统计一次。滚动卡池与查看禁限表时，按规则同名卡号查表即可。</summary>
    public IReadOnlyDictionary<int, int> SnapshotCopyCounts()
    {
        var counts = new Dictionary<int, int>(Main.Count + Extra.Count + Side.Count);
        Add(Main);
        Add(Extra);
        Add(Side);
        return counts;

        void Add(List<int> zone)
        {
            foreach (int code in zone)
            {
                if (code <= 0) continue;
                int key = GetCanonicalRuleCode(code);
                counts[key] = counts.GetValueOrDefault(key) + 1;
            }
        }
    }
}
