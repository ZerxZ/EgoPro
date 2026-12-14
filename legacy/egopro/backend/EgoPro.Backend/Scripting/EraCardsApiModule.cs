using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>EraScript <c>Cards.*</c> 卡片发放与怪兽四性别覆写模块。</summary>
[EraModule("Cards")]
public sealed partial class EraCardsApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraCardsApiModule(IEraWorldScriptHost host) => _host = host;

    public bool GrantCard(int cardCode, string rarity = "SR") => _host.GrantCardToPlayer(cardCode, rarity);
    public string GetCardName(int cardCode) => _host.GetCardName(cardCode);
    public string GetMonsterGender(int cardCode) => _host.GetMonsterGenderKey(cardCode);
    public bool SetMonsterGender(int cardCode, string genderKey) => _host.SetMonsterGenderKey(cardCode, genderKey);
}
