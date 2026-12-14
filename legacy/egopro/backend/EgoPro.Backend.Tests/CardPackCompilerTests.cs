using EgoPro.Backend.CardAuthoring;
using Microsoft.Data.Sqlite;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class CardPackCompilerTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-card-pack-");
    private string Source => _root.CreateSubdirectory("cards").FullName;
    private string Destination => Path.Combine(_root.FullName, "pack");
    public void Dispose() => _root.Delete(true);

    private const string Spell = """
        card(90107101)
            set_name("A \"test\"")
            set_text("Draw one.")
            set_kind("spell")
            set_trigger("activate")
            draw(1)
        """;
    private const string Monster = """
        card(90107102)
            set_name("Wind")
            set_text("Recover.")
            set_kind("monster")
            set_level(4)
            set_atk(1500)
            set_def(1200)
            set_attribute("wind")
            set_race("machine")
            set_trigger("normal_summon")
            set_once_per_turn(true)
            recover(600)
        """;

    [Fact]
    public void PackCanBeMountedAndMatchesCardSearchAndLua()
    {
        File.WriteAllText(Path.Combine(Source,"a.ers"), Spell);
        File.WriteAllText(Path.Combine(Source,"b.ers"), Monster);
        Assert.Equal(2, CardPackCompiler.Build(Source, Destination));
        var probe = ExternalDataMount.InspectExternalFolder(Destination);
        Assert.True(probe.IsValid, probe.Summary);
        Assert.Equal(1, probe.DatabaseCount);
        Assert.Throws<IOException>(() => CardPackCompiler.Build(Source, Destination));
        string drawn = File.ReadAllText(Path.Combine(Destination, "script", "c90107101.lua"));
        Assert.Contains("if chk==0 then return Duel.IsPlayerCanDraw(tp,1) end", drawn);
        Assert.Contains("Duel.Draw(tp,1,REASON_EFFECT)", drawn);
        Assert.DoesNotContain("GetChainInfo", drawn);
        Assert.DoesNotContain("SetCountLimit", drawn);
        string recovered = File.ReadAllText(Path.Combine(Destination, "script", "c90107102.lua"));
        Assert.Contains("e:SetCode(EVENT_SUMMON_SUCCESS)", recovered);
        Assert.Contains("e:SetCountLimit(1,id)", recovered);
        Assert.Contains("Duel.Recover(tp,600,REASON_EFFECT)", recovered);

        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(Destination, "cards.cdb"), Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        db.Open();
        using var query = db.CreateCommand();
        query.CommandText = "SELECT name, type, category, atk, def, race, attribute, str1, str16 FROM datas JOIN texts USING(id) ORDER BY id";
        using var rows = query.ExecuteReader();
        Assert.True(rows.Read());
        Assert.Equal("A \"test\"", rows.GetString(0));
        Assert.Equal(2, rows.GetInt32(1));
        Assert.Equal(0x100, rows.GetInt32(2));
        Assert.True(rows.Read());
        Assert.Equal(0x21, rows.GetInt32(1));
        Assert.Equal(0x800000, rows.GetInt32(2));
        Assert.Equal(1500, rows.GetInt32(3));
        Assert.Equal(1200, rows.GetInt32(4));
        Assert.Equal(32, rows.GetInt32(5));
        Assert.Equal(8, rows.GetInt32(6));
        Assert.Equal("Recover.", rows.GetString(7));
        Assert.Equal("", rows.GetString(8));
        Assert.False(rows.Read());
    }

    [Theory]
    [InlineData("draw(1)")]
    [InlineData("draw(1)\nrecover(600)")]
    [InlineData("draw(0)")]
    [InlineData("draw(61)")]
    [InlineData("draw(roll())")]
    [InlineData("set_atk(500)")]
    [InlineData("set_trigger(\"normal_summon\")")]
    public void DuplicateOrInvalidDeclarationsProduceNoPartialFiles(string alternative)
    {
        File.WriteAllText(Path.Combine(Source, "a.ers"), Spell);
        string second = alternative == "draw(1)" ? Spell : Spell.Replace("90107101", "90107103").Replace("draw(1)", alternative);
        File.WriteAllText(Path.Combine(Source, "b.ers"), second);
        var error = Assert.Throws<InvalidDataException>(() => CardPackCompiler.Build(Source, Destination));
        Assert.Contains("b.ers", error.Message);
        Assert.False(Directory.Exists(Destination));
    }
}
