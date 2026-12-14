using EgoPro.Backend.Content;

namespace EgoPro.Backend.AlterSphere;

internal static class FieldVisitorResolver
{
    internal static IEnumerable<AlterSphereCharacterAttractionDef> Build(EraGameContentSnapshot content)
    {
        var visitors = content.FieldVisitors;
        var defaults = visitors.FirstOrDefault(v => v.Id == "default");
        var explicitIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var v in visitors.Where(v => v != defaults && v.Match.Count == 0))
        {
            explicitIds.Add(v.Id);
            yield return new(v.Id, content.UiText($"field.visitor.{v.Id}.name", v.Name),
                content.UiText($"field.visitor.{v.Id}.title", v.Title), v.Accent, v.Guest,
                v.Tags, v.Attributes.Select(static x => AlterSphereFormatters.ParseAttribute(x)).ToArray(),
                v.TimeSlots.Select(AlterSphereFormatters.ParseTimeSlot).ToArray(),
                content.UiText($"field.visitor.{v.Id}.note", v.Note), v.Deck);
        }

        // 译文只参与展示。更换语言不应改变角色的行为或出现时段。
        foreach (var ch in content.Characters)
        {
            if (ch.ScriptOnly || explicitIds.Contains(ch.Id)) continue;
            string source = $"{ch.Id} {ch.Name} {ch.Title} {ch.Bio}";
            var matches = visitors.Where(v => v.Match.Any(word => word.Length > 0 &&
                source.Contains(word, StringComparison.OrdinalIgnoreCase))).ToArray();
            var tags = matches.SelectMany(v => v.Tags).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            var attributes = matches.FirstOrDefault(v => v.Attributes.Count > 0)?.Attributes ?? defaults?.Attributes ?? [];
            var slots = matches.FirstOrDefault(v => v.TimeSlots.Count > 0)?.TimeSlots ?? defaults?.TimeSlots ?? [];
            yield return new(ch.Id, content.UiText($"field.visitor.{ch.Id}.name", ch.Name),
                content.UiText($"field.visitor.{ch.Id}.title", string.IsNullOrWhiteSpace(ch.Title) ? defaults?.Title ?? "" : ch.Title),
                string.IsNullOrWhiteSpace(ch.AccentHex) ? "#38E1FF" : ch.AccentHex,
                ch.SourceFile.Replace('\\', '/').Contains("/mods/", StringComparison.OrdinalIgnoreCase),
                tags.Length > 0 ? tags : defaults?.Tags ?? [],
                attributes.Select(static x => AlterSphereFormatters.ParseAttribute(x)).ToArray(),
                slots.Select(AlterSphereFormatters.ParseTimeSlot).ToArray(),
                content.UiText($"field.visitor.{ch.Id}.note", string.IsNullOrWhiteSpace(ch.Bio) ? defaults?.Note ?? "" : ch.Bio),
                ch.PreferredDeckId);
        }
    }
}
