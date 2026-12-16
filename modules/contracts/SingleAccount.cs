namespace EgoPro.Domain;

/// <summary>按卡号累计柜台购入与尚未回购的卖出数量。回购时核销对应的卖出额。</summary>
public sealed record SingleAccount(int Code, int Bought, long Spent, int Sold, long Earned);

/// <summary>仍可按原价买回的成交单。部分回购后剩余数量换发新票。</summary>
public sealed record Buyback(string Ticket, int Code, int Count, int UnitPrice, int Day);
