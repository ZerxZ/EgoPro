namespace EgoPro.Backend;

public static partial class OpenSourceCreditsCatalog
{
    public static AboutAttributionBanner About { get; } = new(
        Title: "关于 EgoPro / EgoAlterSphere",
        Subtitle: "规则模拟器与 EraScript 启动器 · " + ProjectLicense.Id,
        Summary: "提供立绘剧场、2D 与 3D 决斗场、卡组编辑和外部项目加载。",
        Items:
        [
            new("原作归属", "灵感来源", ProjectLicense.Attribution),
            new("独立项目", "非官方声明", ProjectLicense.Independent),
            new("源码许可", ProjectLicense.Id, ProjectLicense.Terms),
            new("素材权利", "外部项目与第三方资源", ProjectLicense.Assets)
        ],
        PlainTextNotice: ProjectLicense.Notice);

    public static GratitudeBanner Gratitude { get; } = new(
        Title: "致谢",
        Subtitle: "感谢引擎、规则、工具和内容的贡献者",
        Paragraphs:
        [
            new("01", "规则与运行时", "感谢各决斗核心、Godot、.NET 与脚本运行时的开发者和维护者。"),
            new("02", "客户端与人工智能", "感谢开源客户端、WindBot 及卡组工具的作者。"),
            new("03", "互动叙事与本地化", "感谢文字游戏社区、剧本作者、译者和参与测试的决斗者。")
        ],
        ComplianceTitle: "源码、第三方组件与素材",
        ComplianceBody: ProjectLicense.Notice);
}
