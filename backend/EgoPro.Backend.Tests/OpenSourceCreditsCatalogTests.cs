using EgoPro.Backend;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class OpenSourceCreditsCatalogTests
{
    [Fact]
    public void GratitudeBanner_ContainsHeartfeltParagraphsAndNonCommercialPledge()
    {
        var g = OpenSourceCreditsCatalog.Gratitude;

        Assert.False(string.IsNullOrWhiteSpace(g.Title));
        Assert.False(string.IsNullOrWhiteSpace(g.Subtitle));
        Assert.True(g.Paragraphs.Count >= 3);
        Assert.All(g.Paragraphs, p =>
        {
            Assert.False(string.IsNullOrWhiteSpace(p.Badge));
            Assert.False(string.IsNullOrWhiteSpace(p.Heading));
            Assert.True(p.Body.Length >= 40);
        });

        Assert.Contains("严禁用于任何商业用途", g.ComplianceBody);
        Assert.Contains("BYOD", g.ComplianceBody);
    }

    [Fact]
    public void ReferenceProjects_CoverCoreOcgEraAndUiInspirationsWithUniqueIds()
    {
        var refs = OpenSourceCreditsCatalog.ReferenceProjects;
        Assert.True(refs.Count >= 12);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var validGroups = OpenSourceCreditsCatalog.ReferenceGroups
            .Select(static f => f.Key)
            .Where(static k => k != "all")
            .ToHashSet(StringComparer.Ordinal);

        foreach (var entry in refs)
        {
            Assert.True(ids.Add(entry.Id), $"Duplicate reference id: {entry.Id}");
            Assert.Contains(entry.GroupKey, validGroups);
            Assert.False(string.IsNullOrWhiteSpace(entry.Name));
            Assert.False(string.IsNullOrWhiteSpace(entry.AuthorsOrCommunity));
            Assert.False(string.IsNullOrWhiteSpace(entry.RoleTag));
            Assert.True(entry.TributeAndInspiration.Length >= 30);
            Assert.StartsWith("https://", entry.UpstreamUrl, StringComparison.Ordinal);
        }

        Assert.Contains(refs, static r => r.Name.Contains("YGOPro", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("MDPro3", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("EDOPro", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("WindBot", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("YGOMobile", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("Emuera", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("eraOCG2", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("Slay the Spire 2", StringComparison.Ordinal));
        Assert.Contains(refs, static r => r.Name.Contains("Dear ImGui", StringComparison.Ordinal));
    }

    [Fact]
    public void Licenses_CoverAllBundledEnginesAndProvideFullVerifiableLicenseTexts()
    {
        var lics = OpenSourceCreditsCatalog.Licenses;
        Assert.True(lics.Count >= 16);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var validCategories = OpenSourceCreditsCatalog.LicenseCategories
            .Select(static c => c.Key)
            .Where(static k => k != "all")
            .ToHashSet(StringComparer.Ordinal);

        foreach (var lic in lics)
        {
            Assert.True(ids.Add(lic.Id), $"Duplicate license id: {lic.Id}");
            Assert.Contains(lic.CategoryKey, validCategories);
            Assert.False(string.IsNullOrWhiteSpace(lic.Name));
            Assert.False(string.IsNullOrWhiteSpace(lic.CopyrightHolder));
            Assert.False(string.IsNullOrWhiteSpace(lic.SpdxIdentifier));
            Assert.False(string.IsNullOrWhiteSpace(lic.UsageInEgoPro));
            Assert.True(lic.FullLicenseText.Length >= 200, $"FullLicenseText too short for {lic.Id}");
            Assert.Same(lic, OpenSourceCreditsCatalog.FindLicenseById(lic.Id));
        }

        Assert.Null(OpenSourceCreditsCatalog.FindLicenseById("non_existent_license"));

        Assert.Contains(lics, static l => l.Id == "lic_godot" && l.SpdxIdentifier == "MIT");
        Assert.Contains(lics, static l => l.Id == "lic_jolt" && l.SpdxIdentifier == "MIT");
        Assert.Contains(lics, static l => l.Id == "lic_phantom_camera" && l.CopyrightHolder.Contains("Marcus Skov", StringComparison.Ordinal));
        Assert.Contains(lics, static l => l.Id == "lic_lucide" && l.SpdxIdentifier == "ISC");
        Assert.Contains(lics, static l => l.Id == "lic_iconify" && l.SpdxIdentifier == "MIT");
        Assert.Contains(lics, static l => l.Id == "lic_egogui" && l.SpdxIdentifier == "MIT");
        Assert.Contains(lics, static l => l.Id == "lic_ygoprosharp" && l.SpdxIdentifier == "MIT");
        Assert.Contains(lics, static l => l.Id == "lic_erascript" && l.SpdxIdentifier == "MIT");
        Assert.Contains(lics, static l => l.Id == "lic_ygopro_core" && l.CopyrightHolder.Contains("Fluorohydride", StringComparison.Ordinal));
        Assert.Contains(lics, static l => l.Id == "lic_lua" && l.CopyrightHolder.Contains("PUC-Rio", StringComparison.Ordinal));
        Assert.Contains(lics, static l => l.Id == "lic_luacsharp" && l.CopyrightHolder.Contains("nuskey8", StringComparison.Ordinal));
        Assert.Contains(lics, static l => l.Id == "lic_windbot" && l.CopyrightHolder.Contains("IceYGO", StringComparison.Ordinal));
        Assert.Contains(lics, static l => l.Id == "lic_pidgin" && l.CopyrightHolder.Contains("Benjamin Hodgson", StringComparison.Ordinal));
        Assert.Contains(lics, static l => l.Id == "lic_sqlite_pcl");
        Assert.Contains(lics, static l => l.Id == "lic_lzma_sdk");
    }
}
