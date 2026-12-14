namespace EgoPro.Backend;

public static partial class OpenSourceCreditsCatalog
{
    private static OpenSourceLicenseEntry[] FontAndSkinNotices() =>
    [
        new(
            Id: "lic_titillium_web",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Titillium Web Bold",
            VersionOrScope: "700",
            CopyrightHolder: "Copyright (c) 2009-2011 by Accademia di Belle Arti di Urbino and students of MA course of Visual design.",
            SpdxIdentifier: "OFL-1.1",
            UpstreamUrl: "https://github.com/google/fonts/tree/main/ofl/titilliumweb",
            UsageInEgoPro: "决斗备战模式的英文标识和数字。",
            FullLicenseText: DistributionNotices.Read("notices/TitilliumWeb-OFL.txt")),
        new(
            Id: "lic_nunito",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "Nunito Regular / Black",
            VersionOrScope: "3.602",
            CopyrightHolder: "Copyright 2014 The Nunito Project Authors",
            SpdxIdentifier: "OFL-1.1",
            UpstreamUrl: "https://github.com/googlefonts/nunito",
            UsageInEgoPro: "Phantom Camera 插件附带的界面与示例字体。",
            FullLicenseText: DistributionNotices.Read("notices/Nunito-OFL.txt")),
        new(
            Id: "notice_card_skin",
            CategoryKey: "engine",
            CategoryLabel: "引擎、物理与插件",
            Name: "卡面素材来源声明 · DataEditorY Extra 兼容包",
            VersionOrScope: "3.6.1 及用户提供的附加图层",
            CopyrightHolder: "各图片和字体权利人详见分项记录，部分来源待核实。",
            SpdxIdentifier: "NOASSERTION",
            UpstreamUrl: "https://github.com/kkr223/DataEditorY/tree/v3.6.1",
            UsageInEgoPro: "卡牌预览与攻守数字。随本地构建提供，署名不授予再分发权。",
            FullLicenseText: DistributionNotices.Read("notices/CARD_SKIN_CREDITS.md"))
    ];
}
