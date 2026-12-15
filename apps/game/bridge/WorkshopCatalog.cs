using System.Text.Json;
using EgoPro.Cards;
using EgoPro.Lobby;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

/// <summary>已去重的工坊目录。包内卡回传卡号复用页面上的卡面，外部卡仅投影命中页。</summary>
internal sealed class WorkshopCatalog
{
    private readonly LocalCardSearch _index;
    private readonly LocalCardSearch _personal;
    private readonly IReadOnlyDictionary<string, string> _words;
    private readonly Dictionary<(int Type, int Attribute, int Race), string> _traits = [];
    private string? _encoded;
    private CatalogFilter _filter = new();

    public WorkshopCatalog(FrontDesk desk)
    {
        _words = desk.Story.Pack.Texts;
        var cards = CardCatalog.InDeckOrder(desk.Story.Cards.All.Concat(desk.Workshop.LocalCards)).ToArray();
        _index = new(cards);
        // 同一批本机来源可在两种工坊间复用。故事只显示角色卡池允许的本体卡和本机卡。
        _personal = cards.Any(c => c.AddonId != null) ? new(cards.Where(c => c.AddonId == null).ToArray()) : _index;
    }

    public Map Page(FrontDesk desk, string encoded, int requested, int size)
    {
        if (encoded != _encoded)
        {
            try { _filter = Parse(encoded); }
            catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
            {
                return new() { ["error"] = "error.stale" };
            }
            _encoded = encoded;
        }
        var index = desk.Workshop.Personal ? _personal : _index;
        var matches = index.Find(_filter, desk.Workshop.Current!.EffectiveLimits, Traits);
        int pages = Math.Max(1, (matches.Count + size - 1) / size);
        int page = Math.Clamp(requested, 0, pages - 1);
        var rows = new Items();
        for (int i = page * size; i < Math.Min((page + 1) * size, matches.Count); i++)
        {
            var card = matches[i];
            rows.Add(desk.Story.Cards.Contains(card.Id)
                ? new Map { ["id"] = card.Id }
                : WorkshopPresenter.Local(desk, card, actions: false));
        }
        return new() { ["total"] = matches.Count, ["local_total"] = desk.Workshop.LocalCards.Count,
            ["pages"] = pages, ["page"] = page, ["cards"] = rows };
    }

    private string Traits(CardData card)
    {
        var key = (card.Type, card.Attribute, card.Race);
        if (_traits.TryGetValue(key, out string? terms)) return terms;
        string kind = card.Format is "spell" or "trap" ? card.Format : "monster";
        var tags = CardPreview.Traits(card, CatalogFilter.Frame(card), _words);
        return _traits[key] = string.Join(' ', _words["workshop.stat_" + kind],
            _words.GetValueOrDefault("design.attr." + card.Attribute), string.Join(_words["design.sep"], tags));
    }

    private static CatalogFilter Parse(string encoded)
    {
        if (encoded.Length > 4096) throw new FormatException();
        using var request = JsonDocument.Parse(encoded);
        var root = request.RootElement;
        string Text(string key) => root.TryGetProperty(key, out var item) ? item.GetString() ?? "" : "";
        int? Number(string key) => root.TryGetProperty(key, out var item)
            ? (int)Math.Clamp(item.GetInt64(), -1, int.MaxValue) : null;
        CardRange Bounds(string key) => new(Number(key + "_min"), Number(key + "_max"));
        return new(Text("query").Trim(), Text("sort"), Number("limit") ?? -1, Text("type"),
            Number("attr"), Number("race"), Bounds("level"), Bounds("atk"), Bounds("def"), Bounds("scale"));
    }
}
