using EgoPro.Domain;

namespace EgoPro.Decks;

// 试抽只消费副本，不改变卡组顺序、存档或任何真实决斗的随机状态。
public static class PracticeHand
{
    public static int[] Deal(Deck deck, Random random)
    {
        var pile = deck.Main.ToArray();
        random.Shuffle(pile);
        return pile[..5];
    }
}
