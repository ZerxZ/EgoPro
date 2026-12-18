using EgoPro.Content;
using EgoPro.Domain;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class ApartmentContentTests : StarCityCase
{
    private const string DirectoryKey = "data/apartments/";
    private const string Unit = DirectoryKey + "202.erc";

    [Fact]
    public void StarCityOffersTwoFloorsOfWeeklyLeasesAndPacksMayOmitHousing()
    {
        var expected = Enumerable.Range(202, 7).Select(suite => new ApartmentUnit(suite, 15, 7))
            .Concat(Enumerable.Range(301, 8).Select(suite => new ApartmentUnit(suite, 20, 7)));
        Assert.Equal(expected, Pack.Apartments);
        var files = Files.Where(entry => !entry.Key.StartsWith(DirectoryKey, StringComparison.Ordinal))
            .ToDictionary(StringComparer.Ordinal);
        Assert.Empty(PackReader.Load(files).Apartments);
        files[Unit] = "apartment_unit(\"202\")\n    set_rent(20)\n    set_nights(3)";
        Assert.Equal(new ApartmentUnit(202, 20, 3), Assert.Single(PackReader.Load(files).Apartments));
        // 声明 3 楼房源时须同时具备 2 楼基础房源。
        files.Remove(Unit);
        files[DirectoryKey + "301.erc"] = "apartment_unit(\"301\")\n    set_rent(20)\n    set_nights(7)";
        Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
    }

    [Fact]
    public void OnlyOneDeclarationPerRentableRoomInItsOwnFile()
    {
        foreach (string key in new[] { "201", "209", "300", "309", "401", "0202", "202.5" })
            Invalid($"{DirectoryKey}{key}.erc", Files[Unit].Replace("202", key));
        Invalid(DirectoryKey + "copy.erc", Files[Unit]);
        Invalid(Unit, Files[Unit] + "\n" + Files[Unit]);
        Invalid(Unit, Files[Unit].Replace("202", "208"));
    }

    [Fact]
    public void RentAndNightsAreRequiredUniqueBoundedIntegers()
    {
        string original = Files[Unit];
        foreach (var (field, value, limit) in new[] { ("rent", 15, 999999), ("nights", 7, 365) })
        {
            string entry = $"set_{field}({value})";
            Invalid(Unit, original.Replace(entry, ""));
            Invalid(Unit, original + $"\n    {entry}");
            foreach (string invalid in new[] { "0", "1.5", "\"7\"", "4294967297", $"{limit + 1}" })
                Invalid(Unit, original.Replace(entry, $"set_{field}({invalid})"));
        }
        Invalid(Unit, original + "\n    set_other(1)");
    }

    private static void Invalid(string path, string source)
    {
        var files = new Dictionary<string, string>(Files) { [path] = source };
        Assert.Contains(path, Assert.Throws<InvalidDataException>(() => PackReader.Load(files)).Message);
    }
}
