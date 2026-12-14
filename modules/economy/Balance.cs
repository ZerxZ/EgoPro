using EgoPro.Domain;

namespace EgoPro.Economy;

/// <summary>用同一报价判断可用性和结算结果。写档由请求交易的世界会话负责。</summary>
public readonly record struct Balance(int Available, int Delta)
{
    private long Total => (long)Available + Delta;
    public bool CanSettle => Total is >= 0 and <= int.MaxValue;
    public int Settle() => Total switch
    {
        < 0 => throw new CampaignException("error.dp"),
        > int.MaxValue => throw new CampaignException("error.limit"),
        var total => (int)total
    };
}
