using EgoPro.Backend;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class LauncherComplianceAndGenderTests
{
    [Fact]
    public void GenderSystem_SupportsExactFourGendersAndMonstersDefaultToGenderless()
    {
        Assert.Equal(4, EraGenderRules.AllGenders.Count);
        Assert.Contains(EraGender.Male, EraGenderRules.AllGenders);
        Assert.Contains(EraGender.Female, EraGenderRules.AllGenders);
        Assert.Contains(EraGender.Futanari, EraGenderRules.AllGenders);
        Assert.Contains(EraGender.Genderless, EraGenderRules.AllGenders);

        Assert.Equal(EraGender.Male, EraGenderRules.Parse("男性"));
        Assert.Equal(EraGender.Female, EraGenderRules.Parse("女性"));
        Assert.Equal(EraGender.Futanari, EraGenderRules.Parse("扶她"));
        Assert.Equal(EraGender.Genderless, EraGenderRules.Parse("无性别"));

        // 默认全部怪兽为无性别
        Assert.Equal(EraGender.Genderless, EraGenderRules.DefaultMonsterGender);
        var reg = new EraMonsterGenderRegistry();
        Assert.Equal(EraGender.Genderless, reg.GetMonsterGender(OriginalStarlightPack.AriaAceCode));
        Assert.Equal(EraGender.Genderless, reg.GetMonsterGender(90000999));

        // 外部 EraScript 项目可按卡号覆写，且可重置回默认无性别
        reg.SetMonsterGenderOverride(OriginalStarlightPack.AriaAceCode, EraGender.Futanari);
        Assert.Equal(EraGender.Futanari, reg.GetMonsterGender(OriginalStarlightPack.AriaAceCode));
        reg.SetMonsterGenderOverride(OriginalStarlightPack.AriaAceCode, EraGender.Genderless);
        Assert.Equal(EraGender.Genderless, reg.GetMonsterGender(OriginalStarlightPack.AriaAceCode));
    }

    [Fact]
    public async Task NeutralLauncher_PlayerIsPlayer_MonstersDefaultGenderless_NoBuiltinScriptLoaded()
    {
        string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", "neutral-launcher-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(isolatedDir);
        try
        {
            await using var service = new DuelBackendService(explicitExternalRoot: isolatedDir, kojoFilePath: null);

            // 1. 玩家永远是「玩家」，不是 Alice / Aria
            Assert.Equal("玩家", service.PlayerProfile.Name);
            Assert.False(service.HasExternalEraScript);

            var catalog = service.GetCatalogSnapshot();
            Assert.Equal("玩家", catalog["player_name"]);
            Assert.Equal("genderless", catalog["default_monster_gender"]);
            Assert.Equal("无性别", catalog["default_monster_gender_label"]);
            Assert.Equal(false, catalog["has_external_era_script"]);
            Assert.Contains("学习和免费游玩", catalog["launcher_notice"]!.ToString()!.Replace("学习、技术研究与免费游玩", "学习和免费游玩"));
            Assert.Contains("科乐美", catalog["launcher_notice"]!.ToString()!);

            // 2. 切换玩家性别至扶她 / 女性 / 无性别 / 男性
            service.SetPlayerProfile(null, EraGender.Futanari);
            Assert.Equal("玩家", service.PlayerProfile.Name);
            Assert.Equal(EraGender.Futanari, service.PlayerProfile.Gender);

            // 3. 所有怪兽卡元数据默认性别为无性别
            var cardDetail = service.GetCardDetail(OriginalStarlightPack.AriaAceCode);
            Assert.Equal("genderless", cardDetail["gender"]);
            Assert.Equal("无性别", cardDetail["gender_label"]);

            // 4. 纯净启动器未挂载外部 EraScript 时，不触发硬编码角色剧情
            bool vnRan = await service.TriggerInteractiveVnAsync("duel_talk");
            Assert.False(vnRan);
        }
        finally
        {
            if (Directory.Exists(isolatedDir))
                Directory.Delete(isolatedDir, recursive: true);
        }
    }

    [Fact]
    public async Task ExternalEraScript_ReceivesPlayerIdentityAndDefaultMonsterGenderless()
    {
        string tempScript = Path.Combine(Path.GetTempPath(), "EgoPro", "ext-script-" + Guid.NewGuid().ToString("N") + ".erk");
        Directory.CreateDirectory(Path.GetDirectoryName(tempScript)!);
        try
        {
            File.WriteAllText(tempScript, """
                @EVENT("check_identity")
                @KOJO on_check
                    player.normal: name=${player.name}|self=${self.name}|pg=${player_gender()}|mg=${monster_gender(90000101)}
                    @RETURN true
                """);

            using var engine = new EraDuelCutinEngine(
                kojoFilePath: tempScript,
                monsterGenders: new EraMonsterGenderRegistry(),
                playerProfile: new EraPlayerProfile("玩家", EraGender.Futanari));

            Assert.True(engine.HasExternalScriptLoaded);
            var msgs = await engine.TriggerEventAsync("check_identity");
            Assert.Single(msgs);
            Assert.Equal("player", msgs[0].SpeakerKey);
            Assert.Equal("玩家", msgs[0].SpeakerName);
            Assert.Equal("name=玩家|self=玩家|pg=futanari|mg=genderless", msgs[0].Text);
        }
        finally
        {
            if (File.Exists(tempScript))
                File.Delete(tempScript);
        }
    }

    [Fact]
    public void DeployGame_IncludesLearningOnlyFreeNonCommercialAndZeroKonamiDeclarations()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "EgoPro", "deploy-compliance-" + Guid.NewGuid().ToString("N"));
        string srcProj = Path.Combine(tempRoot, "Src");
        string outDir = Path.Combine(tempRoot, "Out");
        try
        {
            Directory.CreateDirectory(Path.Combine(srcProj, "content"));
            DeployGameResult res = GameDeployService.DeployGame(new DeployGameOptions(
                SourceProjectRoot: srcProj,
                OutputDirectory: outDir,
                GameTitle: "EgoPro Launcher"));

            Assert.True(res.Success);
            string readme = File.ReadAllText(Path.Combine(outDir, "README_PLAYER.txt"));
            Assert.Contains("免费游玩", readme);
            Assert.Contains("严禁用于任何商业用途", readme);
            Assert.Contains("科乐美", readme);
            Assert.Contains("外部独立项目", readme);
            Assert.Contains("男性", readme);
            Assert.Contains("女性", readme);
            Assert.Contains("扶她", readme);
            Assert.Contains("无性别", readme);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
