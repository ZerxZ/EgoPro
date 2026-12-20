using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Lobby;
using EgoPro.Journey;
using Godot;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class RoomDesignPresenter
{
    internal static Map Prints(Prologue run)
    {
        var prints = new Map();
        var deck = run.ActiveDeck;
        foreach (var code in deck.Extra.Concat(deck.Main).Distinct())
        {
            if (!run.Cards.Contains(code)) continue;
            prints[RoomItem.PrintId(code)] = new Map
            {
                ["art"] = Presenter.CardArt(run.Cards, code), ["name"] = run.Cards[code].Name
            };
        }
        return prints;
    }

    internal static Map Keepsakes(Prologue run, FamilyView? family, FamilyClubView? club)
    {
        var memories = new Map();
        var words = run.Pack.Texts;
        if (family is null || !words.ContainsKey("decor.memories") || !words.ContainsKey("link.title"))
            return memories;
        if (RoomItem.CanDisplay("memory.postcard", family))
            memories["memory.postcard"] = new Map
            {
                ["section"] = "album", ["choice"] = family.Choice,
                ["together"] = family.Outcome is "witnessed" or "spectate" or "repaired"
            };
        if (RoomItem.CanDisplay("memory.card", family) && words.ContainsKey("life.tab.card"))
            memories["memory.card"] = new Map
            {
                ["section"] = "card", ["art"] = Presenter.CardArt(run.Cards, family.FirstCard!.Code)
            };
        if (club != null)
        {
            foreach (var id in new[] { "memory.cover", "memory.spread" })
            {
                if (!RoomItem.CanDisplay(id, family)) continue;
                bool inside = id == "memory.spread";
                memories[id] = new Map
                {
                    ["section"] = inside ? "spread" : "club", ["topic"] = club.Topic, ["inside"] = inside,
                    ["title"] = words[inside ? "club.inside." + club.Topic : "life.tab.club"],
                    ["caption"] = words[inside ? "club.colophon" : "club.volume"]
                };
            }
        }
        return memories;
    }

    internal static Map Show(Duelist player, Map prints, Map memories)
    {
        var designs = new Map();
        foreach (var (room, design) in player.RoomDesigns)
        {
            var items = new Items();
            foreach (var item in design.Items)
            {
                var placement = new Map { ["id"] = item.Id, ["x"] = item.X, ["y"] = item.Y, ["size"] = item.Size };
                if (prints.TryGetValue(item.Id, out var print)) placement["art"] = print.AsGodotDictionary()["art"];
                if (memories.TryGetValue(item.Id, out var memory)) placement["memory"] = memory;
                items.Add(placement);
            }
            designs[room] = new Map
            {
                ["title"] = design.Title, ["layout"] = design.Layout, ["light"] = design.Light, ["items"] = items
            };
        }
        return designs;
    }

    internal static void Save(FrontDesk desk, long revision, Map data)
    {
        var items = Read(data, "items", Variant.Type.Array).AsGodotArray();
        if (items.Count > RoomDesign.ItemLimit) throw new CampaignException("error.intent");
        var placements = ImmutableArray.CreateBuilder<RoomItem>(items.Count);
        foreach (var value in items)
        {
            if (value.VariantType != Variant.Type.Dictionary) throw new CampaignException("error.intent");
            var item = value.AsGodotDictionary();
            placements.Add(new RoomItem(Text(item, "id"), Number(item, "x"), Number(item, "y"), Number(item, "size")));
        }
        var design = new RoomDesign(Text(data, "title"), Text(data, "layout"), Text(data, "light"), placements.MoveToImmutable());
        desk.DecorateRoom(revision, Text(data, "id"), design);
    }

    private static Variant Read(Map data, string key, Variant.Type type) =>
        data.TryGetValue(key, out var value) && value.VariantType == type
            ? value : throw new CampaignException("error.intent");

    private static string Text(Map data, string key) => Read(data, key, Variant.Type.String).AsString();

    private static int Number(Map data, string key)
    {
        long value = Read(data, key, Variant.Type.Int).AsInt64();
        return value is >= int.MinValue and <= int.MaxValue ? (int)value : throw new CampaignException("error.intent");
    }
}
