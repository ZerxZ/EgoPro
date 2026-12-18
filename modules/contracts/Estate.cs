namespace EgoPro.Domain;

// 登记只决定现金与招牌，债务始终取自内容包，交接后按档案余额结算。
public sealed record Registration(string Apartment, string Shop, int Cash);

public sealed record Estate(string Apartment, string Shop, int Arrears, int Principal)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public int Outstanding => checked(Arrears + Principal);
}
