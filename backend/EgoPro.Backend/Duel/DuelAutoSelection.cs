using YGOProSharp.AgentBridge;
using static EgoPro.Backend.DuelClientPacketTracker;

namespace EgoPro.Backend;

/// <summary>仅为用户明确请求的「代打一步」挑选候选，所有动作仍须通过原会话校验。</summary>
public static class DuelAutoSelection
{
    public static int[]? Pick(AgentPendingPrompt prompt, IReadOnlyList<int> weights, SelectSumMeta? sum)
    {
        if (prompt.PromptType == "select_sum")
            return sum is null ? null : FindSum(sum, prompt.MinSelect, prompt.MaxSelect);

        var cards = prompt.Choices.Where(c => c.Kind is not ("cancel" or "finish" or "pass_chain"));
        if (prompt.PromptType == "select_tribute")
        {
            int Weight(AgentLegalActionChoice c) =>
                (uint)c.ActionIndex < (uint)weights.Count ? Math.Max(1, weights[c.ActionIndex]) : 1;
            var picks = new List<int>();
            int remaining = prompt.MinSelect;
            foreach (var card in cards.OrderByDescending(Weight).Take(prompt.MaxSelect))
            {
                picks.Add(card.ActionIndex);
                remaining -= Weight(card);
                if (remaining <= 0) return picks.ToArray();
            }
            return null;
        }
        int count = Math.Max(1, prompt.MinSelect);
        if (count > prompt.MaxSelect) return null;
        int[] selected = cards.Take(count).Select(c => c.ActionIndex).ToArray();
        return selected.Length == count ? selected : null;
    }

    // 每张卡按倒序扩展一次，避免同一张卡的两种数值被同时选入。
    // 只为可达的 (张数, 合计) 保留一个路径。达到工作上限时让玩家手选。
    public static int[]? FindSum(SelectSumMeta sum, int min, int max)
    {
        max = Math.Min(max, sum.SelectableCards.Count);
        if (min < 0 || max < min || sum.TargetSum < 0) return null;
        int budget = 100_000;
        int target = sum.TargetSum;
        var states = new Dictionary<int, PickNode?>[max + 1];
        for (int i = 0; i <= max; i++) states[i] = [];
        states[0][0] = null;

        bool Extend(Dictionary<int, PickNode?> from, Dictionary<int, PickNode?> to, SumCardMeta card, int index)
        {
            foreach (var (value, path) in from)
            {
                if (--budget < 0) return false;
                Add(card.Val1);
                if (card.Val2 > 0 && card.Val2 != card.Val1) Add(card.Val2);

                void Add(int delta)
                {
                    if (delta < 0 || (sum.Exact && delta > target - value)) return;
                    int next = value + Math.Min(delta, target - value);
                    if (!to.ContainsKey(next)) to[next] = index < 0 ? path : new PickNode(index, path);
                }
            }
            return true;
        }

        foreach (var required in sum.MustCards)
        {
            Dictionary<int, PickNode?> next = [];
            if (!Extend(states[0], next, required, -1)) return null;
            states[0] = next;
        }
        if (min == 0 && states[0].ContainsKey(target)) return [];
        for (int index = 0; index < sum.SelectableCards.Count; index++)
        {
            for (int n = Math.Min(index + 1, max); n > 0; n--)
                if (!Extend(states[n - 1], states[n], sum.SelectableCards[index], index)) return null;
        }
        for (int n = min; n <= max; n++)
        {
            if (!states[n].TryGetValue(target, out var node)) continue;
            int[] picked = new int[n];
            for (int i = n - 1; i >= 0; i--, node = node!.Previous)
                picked[i] = node!.Index;
            return picked;
        }
        return null;
    }

    private sealed record PickNode(int Index, PickNode? Previous);
}
