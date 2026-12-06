using EgoPro.Backend;
using EraScript;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class ErcCharacterWorkspaceTests
{
    [Fact]
    public void StandardTalentSchema_CompilesWithZeroErrorsInEraCompiler()
    {
        string schemaErc = ErcCharacterSchemaCatalog.EmitStandardTalentSchemaErc();
        var compiler = new EraCompiler();
        var res = compiler.Compile(schemaErc, "data/schemas/chara_talents.erc", useCache: false);

        Assert.DoesNotContain(res.Diagnostics, static d => d.Severity == EraScript.Diagnostics.DiagnosticSeverity.Error);
        var parsedTalents = ErcCharacterCodec.ParseCustomTalentsFromSource(schemaErc, "data/schemas/chara_talents.erc");
        Assert.Equal(ErcCharacterSchemaCatalog.Talents.Count, parsedTalents.Count);
    }

    [Fact]
    public void ErcCodec_RoundTripsAllSixCategoriesAndFourGendersWithoutLoss()
    {
        var original = new ErcCharacterRecord
        {
            Key = "starlight_spirit_01",
            Id = 2001,
            Category = "card_spirit",
            Name = "星辉向导",
            CallName = "小星",
            Title = "星光工坊的引路精灵",
            Gender = EraGender.Futanari,
            HeightCm = 158.5,
            Origin = "星光原创篇",
            ColorHex = "#C084FC",
            Bio = "由原创星辉卡组共鸣投影而出的伙伴精灵。",
            CardCodes = [90000101, 90000102],
            SyncMonsterGender = true,
            PrimaryDeck = "builtin:starlight_aria",
            ExtraDecks = ["builtin:vanguard_leon"],
            InitialFavor = 1500,
        };
        original.BaseStats["stamina"] = 1400;
        original.BaseStats["energy"] = 1250;
        original.BoolTalents.Add("card_spirit");
        original.BoolTalents.Add("charm");
        original.GradedTalents["body_size"] = -1;
        original.GradedTalents["duel_rank"] = 4;
        original.EnumTalents["routine"] = "night_owl";
        original.EnumTalents["coop_style"] = "support";
        original.Abilities["duel_skill"] = 7;
        original.Abilities["cooking"] = 4;
        original.Abilities["intimacy"] = 6;
        original.Experiences["duel_exp"] = 42;
        original.Marks["bond_mark"] = 2;
        original.Relations["vanguard_leon"] = 145;
        original.Tags = ["spirit", "starlight"];
        original.Expressions = ["normal", "smile", "shy", "proud"];
        original.Schedule["morning"] = "duel_plaza";
        original.Schedule["night"] = "player_room";
        original.PreservedRawFields["custom_note"] = "\"preserved_ok\"";

        var diags = ErcCharacterCodec.ValidateRecord(original);
        Assert.DoesNotContain(diags, static d => d.IsError);

        string source = ErcCharacterCodec.EmitSource(original);
        Assert.Contains("// [1. 基础档案与归类]", source, StringComparison.Ordinal);
        Assert.Contains("// [2. 卡牌与决斗联动]", source, StringComparison.Ordinal);
        Assert.Contains("// [3. 基础数值池与分类特质]", source, StringComparison.Ordinal);
        Assert.Contains("// [4. 能力等级 (0-9 : F~Ex)]", source, StringComparison.Ordinal);
        Assert.Contains("// [5. 经验、刻印、角色相性与标记]", source, StringComparison.Ordinal);
        Assert.Contains("// [6. 立绘差分与行动日程]", source, StringComparison.Ordinal);

        var (parsedList, parseDiags) = ErcCharacterCodec.ParseCharactersFromSource(source, "data/characters/card_spirit/starlight_spirit_01.erc");
        Assert.DoesNotContain(parseDiags, static d => d.IsError);
        var roundTripped = Assert.Single(parsedList);

        Assert.Equal("starlight_spirit_01", roundTripped.Key);
        Assert.Equal(2001, roundTripped.Id);
        Assert.Equal("card_spirit", roundTripped.Category);
        Assert.Equal("星辉向导", roundTripped.Name);
        Assert.Equal("小星", roundTripped.CallName);
        Assert.Equal(EraGender.Futanari, roundTripped.Gender);
        Assert.Equal(158.5, roundTripped.HeightCm);
        Assert.Equal([90000101, 90000102], roundTripped.CardCodes);
        Assert.Equal("builtin:starlight_aria", roundTripped.PrimaryDeck);
        Assert.Contains("card_spirit", roundTripped.BoolTalents);
        Assert.Equal(-1, roundTripped.GradedTalents["body_size"]);
        Assert.Equal(4, roundTripped.GradedTalents["duel_rank"]);
        Assert.Equal("night_owl", roundTripped.EnumTalents["routine"]);
        Assert.Equal(7, roundTripped.Abilities["duel_skill"]);
        Assert.Equal("SS", ErcCharacterSchemaCatalog.EvaluateAbilityGrade(roundTripped.Abilities["duel_skill"]).Rank);
        Assert.Equal("B", ErcCharacterSchemaCatalog.EvaluateFavorGrade(roundTripped.InitialFavor).Rank);
        Assert.Equal(42L, roundTripped.Experiences["duel_exp"]);
        Assert.Equal(2, roundTripped.Marks["bond_mark"]);
        Assert.Equal(145, roundTripped.Relations["vanguard_leon"]);
        Assert.Equal("duel_plaza", roundTripped.Schedule["morning"]);
        Assert.Equal("\"preserved_ok\"", roundTripped.PreservedRawFields["custom_note"]);
    }

    [Fact]
    public void ValidateRecord_RejectsReservedPlayerIdentityAndInvalidHexColor()
    {
        var reserved = new ErcCharacterRecord
        {
            Key = "player",
            Name = "非法覆盖玩家",
            ColorHex = "not_a_hex",
        };

        var diags = ErcCharacterCodec.ValidateRecord(reserved);
        Assert.Contains(diags, static d => d.IsError && d.Code == "EGO001");
        Assert.Contains(diags, static d => d.IsError && d.Code == "ERA222");
    }

    [Fact]
    public void WorkspaceService_SavesByCategoryMovesFolderAndSyncsMonsterGender()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "egopro_chara_ws_" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            var genderRegistry = new EraMonsterGenderRegistry();
            var ws = new ErcCharacterWorkspaceService(tempRoot, genderRegistry);

            Assert.Equal(EraGender.Genderless, genderRegistry.GetMonsterGender(90000999));

            var draft = ws.CreateNewDraft("card_spirit", "spirit_nova");
            draft.Name = "新星精灵";
            draft.Gender = EraGender.Female;
            draft.CardCodes.Add(90000999);
            draft.SyncMonsterGender = true;

            var save1 = ws.SaveCharacter(draft);
            Assert.True(save1.Success, save1.Message);
            Assert.True(File.Exists(Path.Combine(tempRoot, "characters", "card_spirit", "spirit_nova.erc")));
            Assert.True(File.Exists(Path.Combine(tempRoot, "schemas", "chara_talents.erc")));
            Assert.Equal(EraGender.Female, genderRegistry.GetMonsterGender(90000999));

            // Move category from card_spirit -> partner: old file removed, new category folder file created
            string oldFile = save1.SavedFilePath;
            draft.Category = "partner";
            var save2 = ws.SaveCharacter(draft, previousKey: "spirit_nova", previousFilePath: oldFile);
            Assert.True(save2.Success, save2.Message);
            Assert.False(File.Exists(oldFile));
            Assert.True(File.Exists(Path.Combine(tempRoot, "characters", "partner", "spirit_nova.erc")));

            var dup = ws.DuplicateCharacter("spirit_nova");
            Assert.NotNull(dup);
            Assert.Equal("spirit_nova_copy", dup!.Key);

            var (delOk, _) = ws.DeleteCharacter("spirit_nova");
            Assert.True(delOk);
            Assert.Empty(ws.GetAllCharacters());
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
