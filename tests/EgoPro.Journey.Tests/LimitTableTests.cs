using EgoPro.Decks;
using Xunit;

namespace EgoPro.Journey.Tests;

public sealed class LimitTableTests
{
    [Fact]
    public void TablesKeepFileOrderAndUseStrictestExplicitQuantity()
    {
        var tables = LimitTable.Parse("\uFEFF# 文件说明\r\n!  春季  \r\n90000001\t2 -- 说明\n" +
            "90000001 1\n90000001 2\n90000002 0\n! 邀请赛\n$whitelist\n90000001 3 # 开放\n" +
            "90000003 2\n! 夏季\n90000001 0");

        Assert.Equal(["春季", "邀请赛", "夏季"], tables.Select(t => t.Name));
        Assert.Equal(2, tables[0].Entries.Count);
        Assert.Equal(1, tables[0].Limit(90000001));
        Assert.Equal(0, tables[0].Limit(90000002));
        Assert.Equal(3, tables[0].Limit(90000003));
        Assert.True(tables[1].Whitelist);
        Assert.Equal(3, tables[1].Limit(90000001));
        Assert.Equal(0, tables[1].Limit(90000002));
        Assert.False(tables[1].Entries.ContainsKey(90000002));
        Assert.Equal(2, tables[1].Limit(90000003));
        Assert.False(tables[2].Whitelist);
        Assert.Equal(3, tables[2].Limit(90000003));
    }

    [Fact]
    public void InvalidInputRejectsTheEntireFile()
    {
        foreach (var text in new[] { "", "# 注释", "!  \n90000001 1", "90000001 1", "$whitelist\n!A\n90000001 1" })
            Assert.Throws<InvalidDataException>(() => LimitTable.Parse(text));

        const string valid = "!A\n90000001 2\n";
        foreach (var tail in new[] { "! a \n90000002 3", "!空表", "$genesys 100", "$whitelis", "90000001",
            "0 2", "-1 2", "2147483648 1", "90000001 4", "90000001 -1", "90000001 0 2", "90000001 2\0" })
            Assert.Throws<InvalidDataException>(() => LimitTable.Parse(valid + tail));
    }

    [Fact]
    public void LimitsApplyAcrossTheFileIncludingCommentsAndDuplicateRows()
    {
        var many = string.Concat(Enumerable.Range(1, 257).Select(i => $"!表{i}\n90000001 1\n"));
        Assert.Throws<InvalidDataException>(() => LimitTable.Parse(many));
        var repeated = string.Concat(Enumerable.Repeat("90000001 2\n", 100_001));
        Assert.Throws<InvalidDataException>(() => LimitTable.Parse("!春季\n" + repeated));
        var oversized = "!春季\n90000001 1\n#" + new string('字', LimitTable.MaxBytes / 3);
        Assert.Throws<InvalidDataException>(() => LimitTable.Parse(oversized));
    }
}
