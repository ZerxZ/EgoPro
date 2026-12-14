namespace EgoPro.Backend;

/// <summary>
/// EgoPro 开源软件许可证、参考与致敬项目名录及特别致谢词真源目录（纯 C# 无头模型，零 Godot 耦合）。
/// </summary>
public static partial class OpenSourceCreditsCatalog
{
    public sealed record GratitudeParagraph(
        string Badge,
        string Heading,
        string Body);

    public sealed record GratitudeBanner(
        string Title,
        string Subtitle,
        IReadOnlyList<GratitudeParagraph> Paragraphs,
        string ComplianceTitle,
        string ComplianceBody);

    public sealed record CategoryFilter(
        string Key,
        string Label);

    public sealed record ReferenceProjectEntry(
        string Id,
        string GroupKey,
        string GroupLabel,
        string Name,
        string AuthorsOrCommunity,
        string RoleTag,
        string TributeAndInspiration,
        string UpstreamUrl);

    public sealed record OpenSourceLicenseEntry(
        string Id,
        string CategoryKey,
        string CategoryLabel,
        string Name,
        string VersionOrScope,
        string CopyrightHolder,
        string SpdxIdentifier,
        string UpstreamUrl,
        string UsageInEgoPro,
        string FullLicenseText,
        bool IsBundledRuntime = true);

    public sealed record AboutAttributionItem(
        string Badge,
        string Heading,
        string Body);

    public sealed record AboutAttributionBanner(
        string Title,
        string Subtitle,
        string Summary,
        IReadOnlyList<AboutAttributionItem> Items,
        string PlainTextNotice);

    public static IReadOnlyList<CategoryFilter> ReferenceGroups { get; } =
    [
        new("all", "全部致敬项目"),
        new("ocg", "OCG 规则与客户端生态"),
        new("era", "Era 叙事与本地化先驱"),
        new("ux", "卡牌交互与 UI 架构灵感"),
    ];

    public static IReadOnlyList<CategoryFilter> LicenseCategories { get; } =
    [
        new("all", "全部许可证"),
        new("engine", "引擎、物理与插件"),
        new("core", "同源核心引擎栈"),
        new("vm", "规则内核、AI 与虚拟机"),
        new("dotnet", ".NET、数据与工具链"),
    ];

    public static OpenSourceLicenseEntry? FindLicenseById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return null;
        for (int i = 0; i < Licenses.Count; i++)
        {
            if (string.Equals(Licenses[i].Id, id, StringComparison.Ordinal))
                return Licenses[i];
        }
        return null;
    }
}
