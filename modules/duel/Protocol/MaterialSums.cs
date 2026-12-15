using System.Collections.Immutable;
using System.Numerics;

namespace EgoPro.Duel.Protocol;

/// <summary>传统核心 MSG_SELECT_SUM。仅在改变暂选或提交时求解，选择顺序不改变结果。</summary>
internal static class MaterialSums
{
    private const int DisplayLimit = 16;
    private const int SearchBudget = 24_000;
    private static readonly MaterialSelection Invalid = new(false, false, [], []);

    public static MaterialSelection Analyze(PlayerPrompt prompt, IReadOnlyList<int> picks)
    {
        if (prompt.Sum is not { Target: > 0 } sum || picks.Count > prompt.Max ||
            picks.Count + sum.Fixed.Length > 63) return Invalid;

        var selected = picks.ToHashSet();
        if (selected.Count != picks.Count) return Invalid;
        var cards = sum.Fixed.ToList();
        var pool = new List<PlayerChoice>();
        foreach (var choice in prompt.Choices)
        {
            if (selected.Remove(choice.Index)) cards.Add(new(choice.Value, choice.Alternative));
            else pool.Add(choice);
        }
        if (selected.Count > 0 || sum.Exact && cards.Any(c => c.Maximum == 0)) return Invalid;

        var totals = new Totals(cards);
        bool matches = sum.Exact ? totals.Contains(sum.Target) : totals.Range.Matches(sum.Target);
        bool canSubmit = picks.Count >= prompt.Min && matches;
        bool truncated = totals.Values.Length > DisplayLimit;
        var display = truncated ? totals.Summary(sum.Target) : totals.Values;
        int room = Math.Min(prompt.Max - picks.Count, pool.Count);
        if (room == 0 || !sum.Exact && totals.Range.Redundant(sum.Target))
            return new(canSubmit, canSubmit, [], display, truncated);

        var mask = Extensions(sum, totals, pool, Math.Max(1, prompt.Min - picks.Count), room);
        var selectable = ImmutableArray.CreateBuilder<int>();
        for (int i = 0; i < pool.Count; ++i)
            if (mask is null || (mask.Value & (BigInteger.One << i)) != 0)
                selectable.Add(pool[i].Index);
        return new(canSubmit, canSubmit || selectable.Count > 0, selectable.ToImmutable(), display, truncated,
            Exhaustive: mask.HasValue);
    }

    // 同一张数和同一数值状态的后续选择完全相同，合并可到达这里的候选集合。
    // 倒序更新张数，保证同一候选只算一次。只限制提示的搜索量，不放宽最终应答。
    private static BigInteger? Extensions(SumRequirement sum, Totals totals, List<PlayerChoice> pool, int min, int max)
    {
        var levels = new Dictionary<State, BigInteger>[max + 1];
        for (int i = 0; i <= max; i++) levels[i] = [];
        if (sum.Exact)
        {
            if (totals.Values.Length > DisplayLimit) return null;
            foreach (int value in totals.Values)
                if (value < sum.Target) levels[0][new(value)] = 0;
        }
        else levels[0][totals.Range] = 0;

        int budget = SearchBudget;
        BigInteger found = 0;
        for (int i = 0; i < pool.Count; i++)
        {
            var card = new MaterialValue(pool[i].Value, pool[i].Alternative);
            var bit = BigInteger.One << i;
            for (int n = Math.Min(i + 1, max); n > 0; n--)
            {
                foreach (var (before, mask) in levels[n - 1])
                {
                    if (--budget < 0) return null;
                    if (sum.Exact)
                    {
                        if (card.Value > 0) Add(new(before.Low + card.Value), n, mask | bit);
                        if (card.Alternative > 0) Add(new(before.Low + card.Alternative), n, mask | bit);
                    }
                    else Add(before.Plus(card), n, mask | bit);
                }
            }
        }
        return found;

        void Add(State next, int count, BigInteger mask)
        {
            if (sum.Exact ? next.Low > sum.Target : next.Redundant(sum.Target)) return;
            if (count >= min && (sum.Exact ? next.Low == sum.Target : next.Matches(sum.Target)))
                found |= mask;
            if (count < max && (!sum.Exact || next.Low < sum.Target))
                levels[count][next] = levels[count].GetValueOrDefault(next) | mask;
        }
    }

    // 至少模式遵循原生 field::select_with_sum_limit 的回包检验。上界判断能否达到，
    // 下界减最小单卡判断是否多选，两项都包含锁定素材，不能仅按某一个双值组合计算。
    private readonly record struct State(int Low, int High = 0, int Smallest = int.MaxValue)
    {
        public State Plus(MaterialValue card) =>
            new(Low + card.Minimum, High + card.Maximum, Math.Min(Smallest, card.Minimum));
        public bool Redundant(int target) => Low - Smallest >= target;
        public bool Matches(int target) => High >= target && !Redundant(target);
    }

    // 用最小和作基准，每张双值卡只需选择是否加入高低差。即使组合数量很大，
    // 也只为最多 63 个 16 位差值的总跨度分配位图，不依赖外部给出的目标大小。
    private sealed class Totals
    {
        private readonly ulong[] _bits;
        public State Range { get; }
        public ImmutableArray<int> Values { get; }

        public Totals(List<MaterialValue> cards)
        {
            Range = cards.Aggregate(new State(0), (state, card) => state.Plus(card));
            _bits = new ulong[(Range.High - Range.Low) / 64 + 1];
            _bits[0] = 1;
            int width = 0;
            foreach (var card in cards)
            {
                int delta = card.Maximum - card.Minimum;
                if (delta == 0) continue;
                int words = delta / 64, shift = delta % 64;
                for (int i = width / 64; i >= 0; i--)
                {
                    ulong word = _bits[i];
                    _bits[i + words] |= word << shift;
                    if (shift > 0 && i + words + 1 < _bits.Length)
                        _bits[i + words + 1] |= word >> (64 - shift);
                }
                width += delta;
            }
            var values = ImmutableArray.CreateBuilder<int>();
            for (int i = 0; i < _bits.Length && values.Count <= DisplayLimit; i++)
                for (ulong word = _bits[i]; word != 0 && values.Count <= DisplayLimit; word &= word - 1)
                    values.Add(Range.Low + i * 64 + BitOperations.TrailingZeroCount(word));
            Values = values.ToImmutable();
        }

        public bool Contains(int value) => value >= Range.Low && value <= Range.High &&
            (_bits[(value - Range.Low) / 64] & (1UL << ((value - Range.Low) % 64))) != 0;

        public ImmutableArray<int> Summary(int target) =>
            target > Range.Low && target < Range.High && Contains(target)
                ? [Range.Low, target, Range.High] : [Range.Low, Range.High];
    }
}
