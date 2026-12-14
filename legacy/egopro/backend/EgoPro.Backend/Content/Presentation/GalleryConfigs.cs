using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("cg", Description = "声明事件 CG 与鉴赏室图鉴条目配置块。")]
public sealed partial class EgoCgErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    public string? Extends { get; set; }
    public string Id { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Title { get; set; } = "";

    public string Subtitle { get; set; } = "";

    [EraConfigField(Symbolic = true)]
    public string Category { get; set; } = "story";

    [EraConfigField(Aliases = ["character_id", "chara"])]
    public string Character { get; set; } = "";

    public string CharacterLabel { get; set; } = "";

    [EraConfigField(Aliases = ["path", "image_path", "file"])]
    public string Image { get; set; } = "";

    [EraConfigField(Aliases = ["thumb", "thumbnail_path"])]
    public string Thumbnail { get; set; } = "";

    [EraConfigField(Aliases = ["description", "summary"])]
    public string Desc { get; set; } = "";

    [EraConfigField(Aliases = ["hint"])]
    public string UnlockHint { get; set; } = "";

    public string Accent { get; set; } = "#38E1FF";

    [EraConfigField(Aliases = ["unlocked", "default_unlocked"])]
    public bool UnlockedByDefault { get; set; }

    [EraConfigField(Aliases = ["safe"])]
    public bool SafeForStream { get; set; } = true;

    public int? Order { get; set; }
    public string ModId { get; set; } = "";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public string ResolvedId => !string.IsNullOrWhiteSpace(Id) ? Id : Key;

    public EraCgDef? ToDef(int fallbackOrder)
    {
        string id = ResolvedId;
        if (string.IsNullOrWhiteSpace(id)) return null;
        return new EraCgDef(
            Id: id,
            Title: string.IsNullOrWhiteSpace(Title) ? id : Title,
            Subtitle: Subtitle,
            Category: string.IsNullOrWhiteSpace(Category) ? "story" : Category.Trim().ToLowerInvariant(),
            CharacterId: Character.Trim(),
            CharacterLabel: CharacterLabel.Trim(),
            ImagePath: Image.Trim(),
            ThumbnailPath: string.IsNullOrWhiteSpace(Thumbnail) ? Image.Trim() : Thumbnail.Trim(),
            Description: Desc.Trim(),
            UnlockHint: UnlockHint.Trim(),
            AccentHex: string.IsNullOrWhiteSpace(Accent) ? "#38E1FF" : Accent.Trim(),
            UnlockedByDefault: UnlockedByDefault,
            SafeForStream: SafeForStream,
            SortOrder: Order ?? fallbackOrder,
            SourceFile: SourceFile,
            ModId: ModId.Trim());
    }
}
