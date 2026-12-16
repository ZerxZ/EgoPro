namespace EgoPro.Domain;

/// <summary>按本体卡号报价。Buy 为玩家购入一张所付的 DP，Sell 为玩家卖出一张所得的 DP。</summary>
public sealed record SinglePrice(int Code, string Rarity, int Buy, int Sell);
