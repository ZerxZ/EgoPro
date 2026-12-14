using System.Globalization;
using EraScript.Ast;
using EraScript.Attributes;
using EraScript.Config;
using EraScript.Semantics;

namespace EgoPro.Backend.Content;

[EraConfig("game", BuiltIn = true, KeyOptional = true, AllowExtends = false, Description = "声明 EgoPro 游戏工程全局元数据配置块。")]
public sealed partial class EgoProjectErcConfig
{
    [EraConfigKey]
    public string Key { get; set; } = "";

    [EraConfigField(Aliases = ["id"])]
    public string ProjectId { get; set; } = "";

    [EraConfigField(Aliases = ["name"])]
    public string Title { get; set; } = "EgoPro";

    public string Version { get; set; } = "1.0.0";
    public string Author { get; set; } = "Creator";

    [EraConfigField(Aliases = ["desc"])]
    public string Description { get; set; } = "";

    public string StartCity { get; set; } = "city_starlight";
    public string StartDistrict { get; set; } = "dist_starlight_city";
    public string StartRoom { get; set; } = "city_hall";
    public string DefaultPlayerDeck { get; set; } = "";
    public string DefaultBotDeck { get; set; } = "";
    public string StoryStarterDeck { get; set; } = "";
    public string DefaultLocale { get; set; } = "zh-CN";

    [EraIgnore]
    public string SourceFile { get; set; } = "";

    public EraProjectDef ToDef()
    {
        string id = !string.IsNullOrWhiteSpace(ProjectId) ? ProjectId : (!string.IsNullOrWhiteSpace(Key) ? Key : "egopro_starlight");
        return new EraProjectDef(
            Id: id,
            Title: Title,
            Version: Version,
            Author: Author,
            Description: Description,
            StartCityId: StartCity,
            StartDistrictId: StartDistrict,
            StartRoomId: StartRoom,
            DefaultPlayerDeckId: DefaultPlayerDeck,
            DefaultBotDeckId: DefaultBotDeck,
            DefaultLocale: DefaultLocale,
            SourceFile: SourceFile,
            StoryStarterDeckId: StoryStarterDeck);
    }
}
