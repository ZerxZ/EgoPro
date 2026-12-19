using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Journey;
using EgoPro.Lobby;
using Godot;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class ShopJournalPresenter
{
    internal static void Configure(FrontDesk desk, long revision, Map data)
    {
        Variant Read(string key, Variant.Type type) =>
            data.TryGetValue(key, out var value) && value.VariantType == type
                ? value : throw new CampaignException("error.intent");
        bool Flag(string key) => Read(key, Variant.Type.Bool).AsBool();
        int Amount(string key)
        {
            long amount = Read(key, Variant.Type.Int).AsInt64();
            return amount is >= 0 and <= int.MaxValue ? (int)amount : throw new CampaignException("error.intent");
        }
        string mode = Read("mode", Variant.Type.String).AsString();
        if (mode is not ("manual" or "today" or "daily")) throw new CampaignException("error.intent");
        desk.ConfigureShop(revision, mode != "manual", new ShopAutomation(mode == "daily", Flag("restock"),
            Flag("pack"), Flag("box"), Flag("single"), Flag("built"), Amount("budget"), Amount("reserve")));
    }

    internal static Map Summary(Duelist player) => new()
    {
        ["open"] = player.Journal.Open,
        ["daily"] = player.Journal.Automation.Daily,
        ["restock"] = player.Journal.Automation.Restock,
        ["shifts"] = player.Journal.Staff.Today.Count(s => s.Status == ShiftStatus.Pending),
        ["payroll"] = player.Journal.Staff.Today.Where(s => s.Status == ShiftStatus.Pending).Sum(s => s.Wage),
        ["revenue"] = player.Journal.Today.Sum(r => (long)r.Price),
        ["last"] = player.Journal.Yesterday.Sum(r => (long)r.Price)
    };

    // 仅点击营业簿时解析两天的人物和卡图。展柜滚动与调价不重建流水。
    internal static Map Show(Prologue game, PackFiles files)
    {
        var player = game.Current!;
        var plan = player.Journal.Automation;
        var visitors = new Items();
        foreach (var guest in game.Shoppers)
        {
            var person = Person(guest.Id);
            person["preference"] = guest.Preference;
            person["budget"] = guest.Budget;
            person["remaining"] = guest.Remaining;
            person["status"] = guest.Status.ToString().ToLowerInvariant();
            person["choice"] = guest.Goods is { } goods
                ? GoodsPresenter.Product(game, player, goods.Kind, goods.Id)["name"].AsString()
                : guest.Choice is { } card ? game.Cards[card.Code].Name : "";
            person["price"] = guest.Goods?.Price ?? guest.Choice?.Price ?? 0;
            person["remote"] = guest.Remote;
            visitors.Add(person);
        }
        return new Map
        {
            ["day"] = player.Day, ["time"] = DistrictPresenter.Clock(player.Clock.Minute),
            ["staff"] = StaffPresenter.Plan(player, game.Pack.DistrictRoutes, Person),
            ["open"] = player.Journal.Open, ["enabled"] = game.CanOpenDisplay || player.Journal.Open,
            ["automation"] = new Map
            {
                ["mode"] = plan.Daily ? "daily" : player.Journal.Open ? "today" : "manual",
                ["restock"] = plan.Restock, ["pack"] = plan.Pack, ["box"] = plan.Box,
                ["single"] = plan.Single, ["built"] = plan.Built,
                ["budget"] = plan.Budget, ["reserve"] = plan.Reserve
            },
            ["visitors"] = visitors, ["today"] = Report(player.Day, player.Journal.Today),
            ["yesterday"] = Report(player.Day - 1, player.Journal.Yesterday)
        };

        Map Report(int day, ImmutableArray<ShopEntry> entries)
        {
            var rows = new Items();
            foreach (var entry in entries.Reverse())
            {
                var row = entry.Kind != Merchandise.Single && entry.Outcome == ShopOutcome.Manual
                    ? new Map { ["name"] = "", ["portrait"] = "" } : Person(entry.Buyer);
                row["time"] = DistrictPresenter.Clock(entry.Minute);
                row["status"] = entry.Outcome.ToString().ToLowerInvariant();
                row["price"] = entry.Price;
                row["cost"] = entry.Cost;
                row["clerk"] = entry.Clerk.Length == 0 ? "" : Person(entry.Clerk)["name"].AsString();
                row["remote"] = entry.Remote;
                if (entry.Price == 0 && game.NextShopVisit(entry.Buyer) is { } visit)
                {
                    row["next_visit"] = new Map
                    {
                        ["now"] = visit.Day == player.Day && visit.Minute == player.Clock.Minute,
                        ["day"] = visit.Day, ["time"] = DistrictPresenter.Clock(visit.Minute)
                    };
                }
                bool pending = day == player.Day && entry.Minute == player.Clock.Minute &&
                    entry.Target > 0 && plan.Includes(entry.Kind);
                row["refill"] = entry.Refill != RefillStatus.None
                    ? game.Pack.Texts["restock." + entry.Refill.ToString().ToLowerInvariant()]
                    : pending ? game.Pack.Texts["restock.pending"] : "";
                var card = entry.Kind == Merchandise.Single ? new Map()
                    : GoodsPresenter.Product(game, player, entry.Kind, entry.Product);
                if (entry.Code != 0 && game.Cards.Contains(entry.Code))
                {
                    card["name"] = game.Cards[entry.Code].Name;
                    card["art"] = Presenter.CardArt(game.Cards, entry.Code);
                }
                row["card"] = card;
                rows.Add(row);
            }
            long revenue = entries.Sum(e => (long)e.Price);
            long expense = entries.Sum(e => (long)e.Cost);
            var shifts = day == player.Day ? player.Journal.Staff.Today : player.Journal.Staff.Yesterday;
            int wages = shifts.Sum(s => s.Paid);
            var cash = ShopStatement.Read(player, day != player.Day);
            return new Map
            {
                ["day"] = day, ["sold"] = entries.Count(e => e.Price > 0),
                ["funds"] = cash == null ? new Map() : new Map
                {
                    ["opening"] = cash.Opening, ["closing"] = cash.Closing, ["change"] = cash.Change,
                    ["register"] = cash.Register, ["wholesale"] = -cash.Wholesale, ["cards"] = cash.Cards,
                    ["rent"] = cash.Rent, ["venues"] = cash.Venues, ["improvements"] = -cash.Improvements, ["debt"] = -cash.DebtPaid, ["other"] = cash.Other
                },
                ["shifts"] = StaffPresenter.Handover(shifts, Person), ["wages"] = wages,
                ["revenue"] = revenue, ["expense"] = expense, ["net"] = revenue - expense - wages,
                ["refilled"] = entries.Count(e => e.Refill is RefillStatus.Done or RefillStatus.FromWarehouse), ["rows"] = rows
            };
        }

        Map Person(string id) => Customer(game, files, id);
    }

    internal static Map Customer(Prologue game, PackFiles files, string id)
    {
        var rival = game.Pack.Rivals.FirstOrDefault(r => r.Id == id);
        var resident = game.Pack.Residents.FirstOrDefault(r => r.Id == id);
        bool counter = id is "" or "harbor_collector";
        string? portrait = counter ? "harbor_collector" : rival?.Portrait ?? resident?.Portrait;
        return new Map
        {
            ["name"] = counter ? game.Pack.Texts["counter.guest"] : rival?.Name ?? resident?.Name ?? id,
            ["portrait"] = portrait != null ? files.Portrait(portrait, "normal") : ""
        };
    }
}
