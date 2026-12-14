using EgoPro.Backend.Content;

internal static class SourceStrings
{
    // 动态 ID 的默认原文来自对应实体；同名 ui_text 优先，与运行时查找顺序一致。
    public static Dictionary<string, string> Collect(EraGameContentSnapshot data)
    {
        var result = new Dictionary<string, string>(data.Texts, StringComparer.OrdinalIgnoreCase);
        void Add(string prefix, params (string Field, string? Text)[] fields)
        {
            foreach (var (field, text) in fields)
                if (!string.IsNullOrWhiteSpace(text)) result.TryAdd($"{prefix}.{field}", text);
        }

        foreach (var x in data.Missions)
            Add($"mission.{x.Id}", ("title", x.Title), ("meta", x.RightMeta), ("reward", x.RewardText));
        foreach (var x in data.StarterDecks)
            Add($"deck.{x.Id}", ("title", x.Title));
        foreach (var x in data.UiThemes)
            Add($"ui.theme.{x.Id}", ("name", x.Name), ("subtitle", x.Subtitle));
        foreach (var x in data.UiEntries)
            Add($"ui.entry.{x.Id}", ("label", x.Label), ("detail", x.Detail));
        foreach (var x in data.Characters)
            Add($"chara.{x.Id}", ("name", x.Name), ("short_name", x.ShortName), ("title", x.Title),
                ("preferred_deck_name", x.PreferredDeckName), ("outfit_label", x.OutfitLabel),
                ("personality", x.Personality), ("bio", x.Bio), ("unlock_hint", x.UnlockHint));
        foreach (var x in data.Cgs)
            Add($"cg.{x.Id}", ("title", x.Title), ("subtitle", x.Subtitle), ("description", x.Description),
                ("unlock_hint", x.UnlockHint), ("character_label", x.CharacterLabel));
        foreach (var x in data.Cities)
            Add($"city.{x.CityId}", ("name", x.Name), ("subtitle", x.Subtitle), ("description", x.Description));
        foreach (var x in data.Districts)
            Add($"district.{x.DistrictId}", ("name", x.Name), ("subtitle", x.Subtitle));
        foreach (var x in data.Rooms)
            Add($"room.{x.RoomId}", ("name", x.Name), ("description", x.Description));
        foreach (var x in data.Commands)
            Add($"command.{x.Id}", ("label", x.Label), ("subtitle", x.Subtitle));
        foreach (var x in data.CommandCategories)
            Add($"command_category.{x.Id}", ("label", x.Label));
        foreach (var x in data.ShopPacks)
            Add($"shop.pack.{x.Id}", ("name", x.Name), ("subtitle", x.Subtitle));
        foreach (var x in data.ShopTiers)
            Add($"shop.tier.{x.Level}", ("title", x.Title), ("perk", x.PerkSummary));
        foreach (var x in data.ShopFacilities)
            Add($"shop.facility.{x.Id}", ("name", x.Name), ("category", x.Category),
                ("subtitle", x.Subtitle), ("unit", x.EffectUnit));
        foreach (var x in data.ShopCustomers)
        {
            string key = $"shop.customer.{x.Id}";
            Add(key, ("label", x.Label));
            for (int i = 0; i < x.Names.Count; ++i) Add(key, ($"name.{i}", x.Names[i]));
            for (int i = 0; i < x.BrowseLines.Count; ++i) Add(key, ($"line.{i}", x.BrowseLines[i]));
        }
        foreach (var x in data.DungeonRelics)
            Add($"dungeon.relic.{x.Id}", ("name", x.Name), ("desc", x.Description), ("short_tag", x.ShortTag));
        foreach (var x in data.DungeonEnemies)
            Add($"dungeon.enemy.{x.Id}", ("name", x.Name), ("node_title", x.NodeTitle));
        foreach (var x in data.DungeonMysteries)
            Add($"dungeon.mystery.{x.Id}", ("title", x.Title), ("body", x.Body), ("option_a", x.OptionALabel),
                ("option_b", x.OptionBLabel), ("option_c", x.OptionCLabel), ("option_a_desc", x.OptionADesc),
                ("option_b_desc", x.OptionBDesc), ("option_c_desc", x.OptionCDesc));
        foreach (var x in data.FieldVisitors)
            Add($"field.visitor.{x.Id}", ("name", x.Name), ("title", x.Title), ("note", x.Note));
        foreach (var x in data.FieldTiles)
            Add($"field.tile.{x.Id}", ("name", x.Name), ("subtitle", x.Subtitle),
                ("duel_field_summary", x.DuelFieldSummary), ("description", x.Description));
        foreach (var x in data.FieldReactions)
            Add($"field.reaction.{x.Id}", ("name", x.Name), ("description", x.Description),
                ("duel_rule_summary", x.DuelRuleSummary), ("exploration_effect_summary", x.ExplorationEffectSummary));
        return result;
    }
}
