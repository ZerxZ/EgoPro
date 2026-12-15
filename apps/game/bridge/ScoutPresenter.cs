using EgoPro.Domain;
using EgoPro.Cards;
using EgoPro.Duel;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

// 仅在本地获授权的对局中使用。配方取开局选定的清单，绝不暴露洗牌后的顺序。
internal sealed class ScoutPresenter(Prologue story)
{
    private readonly Dictionary<int, Map> _known = [];

    public Map Show(SeatCards seat, Deck? recipe = null)
    {
        var row = new Map
        {
            ["seat"] = seat.Seat, ["hand"] = Cards(seat.Hand),
            ["remaining"] = seat.Remaining, ["active"] = seat.Active, ["seen"] = seat.Seen
        };
        if (recipe != null)
        {
            row["main"] = Recipe(recipe.Main);
            row["extra"] = Recipe(recipe.Extra);
            row["deck_name"] = recipe.Name;
        }
        return row;
    }

    private Items Recipe(IEnumerable<int> codes) =>
        Cards(CardCatalog.InDeckOrder(codes.Select(id => story.Cards[id])).Select(card => card.Id));

    private Items Cards(IEnumerable<int> codes)
    {
        var cards = new Items();
        foreach (int code in codes)
        {
            if (!_known.TryGetValue(code, out var card))
                _known[code] = card = story.Cards.Contains(code) ? CardPreview.Show(story, code) : new();
            cards.Add(card);
        }
        return cards;
    }
}
