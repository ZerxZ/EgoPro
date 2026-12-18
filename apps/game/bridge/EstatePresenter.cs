using EgoPro.Domain;
using EgoPro.Journey;
using Godot;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

internal static class EstatePresenter
{
    internal static int Number(Map data, string key) =>
        data.TryGetValue(key, out var input) && input.VariantType == Variant.Type.Int &&
        input.AsInt64() is > 0 and <= int.MaxValue ? input.AsInt32() : throw new CampaignException("error.intent");

    internal static Registration Read(Map data)
    {
        if (!data.TryGetValue("apartment", out var apartment) || apartment.VariantType != Variant.Type.String ||
            !data.TryGetValue("shop", out var shop) || shop.VariantType != Variant.Type.String)
            throw new CampaignException("error.estate_name");
        return new(apartment.AsString(), shop.AsString(), Number(data, "cash"));
    }

    internal static Map Show(Prologue game)
    {
        var estate = game.Current?.Estate;
        var start = game.Registration;
        return new Map
        {
            ["apartment"] = estate?.Apartment ?? start.Apartment, ["shop"] = estate?.Shop ?? start.Shop,
            ["cash"] = start.Cash, ["choices"] = game.Pack.CashChoices,
            ["debt"] = estate?.Outstanding ?? game.Pack.ContractDebt,
            ["fees"] = estate?.Arrears ?? game.Pack.PropertyArrears,
            ["principal"] = estate?.Principal ?? game.Pack.ContractDebt - game.Pack.PropertyArrears
        };
    }

    internal static string Place(StoryPack pack, Duelist player, string id) => id switch
    {
        "apartment" when player.Estate != null => player.Estate.Apartment,
        "shop" when player.Estate != null => player.Estate.Shop,
        _ => pack.Texts["district." + id]
    };

    internal static void Labels(Map target, StoryPack pack, Duelist? player)
    {
        var shop = player?.Estate?.Shop ?? pack.Texts.GetValueOrDefault("district.shop", "");
        var apartment = player?.Estate?.Apartment ?? pack.Texts.GetValueOrDefault("district.apartment", "");
        foreach (var (key, label) in pack.Texts)
            target[key] = key switch
            {
                "district.shop" => shop,
                "district.apartment" => apartment,
                _ when label.Contains('{') => label.Replace("{shop_name}", shop).Replace("{apartment_name}", apartment),
                _ => label
            };
    }
}
