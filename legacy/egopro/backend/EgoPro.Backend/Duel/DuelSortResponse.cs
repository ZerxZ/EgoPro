namespace EgoPro.Backend;

/// <summary>界面给出按顺序点过的卡，协议需要每个原位置在新排列中的名次。</summary>
public static class DuelSortResponse
{
    public static int[]? ToRanks(IReadOnlyList<int> order, int count)
    {
        if (order.Count != count || count <= 0 || count > 64) return null;
        int[] ranks = new int[count];
        Array.Fill(ranks, -1);
        for (int rank = 0; rank < count; rank++)
        {
            int original = order[rank];
            if ((uint)original >= (uint)count || ranks[original] != -1) return null;
            ranks[original] = rank;
        }
        return ranks;
    }
}
