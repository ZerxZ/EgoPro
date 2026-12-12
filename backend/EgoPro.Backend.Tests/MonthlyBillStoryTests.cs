using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed class MonthlyBillStoryTests : IAsyncLifetime
{
    private const string Mission = "tushan_first_debt_payment";
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("egopro-monthly-bill-");
    private readonly string _script = Path.GetFullPath(Path.Combine(EraGameContentRegistry.ProbeDefaultDataDirectory()!,
        "..", "scripts", "kojo", "tushan_onboarding.erk"));
    private readonly DuelBackendService _service;
    private EraVnTheaterEngine Theater => _service.VnTheater;
    private AlterSphereDebtLedgerSnapshot Ledger => _service.AlterSphere.GetSnapshot().DebtLedger!;
    private int Progress => Assert.Single(_service.LobbyProgression.GetMissions(), x => x.Id == Mission).Current;

    public MonthlyBillStoryTests()
    {
        var workspace = EgoProWorkspaceLocator.CreateExternalProjectScaffold(_root.FullName);
        _service = new DuelBackendService(workspace: workspace, allowAutoDetectExternal: false);
        Assert.True(_service.WorldSaves.StartNewGame(new WorldNewGameOptions(CreateNewCharacter: true)).Success);
    }

    private async Task<EraVnLineState> ReadChoices(EraVnLineState? line)
    {
        for (int step = 0; line is { Choices.Count: 0 } && step < 12; step++)
            line = await Theater.AdvanceAsync();
        Assert.Empty(Theater.LastError);
        Assert.NotNull(line);
        Assert.Contains(line.Choices, choice => choice.Id == "pay_wallet");
        Assert.Contains(line.Choices, choice => choice.Id == "rollover");
        return line;
    }

    [Fact]
    public async Task EmptyWalletAllowsRetryAndRolloverNeverEarnsTheFirstPaymentReward()
    {
        var preview = await Theater.StartEventAsync(_script, "tushan_monthly_collection");
        Assert.NotNull(preview);
        Assert.Empty(preview.Choices);
        Assert.Null(await Theater.AdvanceAsync());
        Assert.Equal(0, Progress);

        _service.AlterSphere.AdvanceCycle(30, AlterSphereTimeSlot.Morning);
        Assert.True(_service.RpgWorld.HasPendingMonthlyBill());
        Assert.Equal(0, Ledger.TotalPaidDp);
        var shop = _service.CardShop.ExportSaveDataCopy();
        shop.Coins = 0;
        _service.CardShop.ImportSaveData(shop);
        Assert.Empty(_service.RpgWorld.ResolveMonthlyDebtBill("unsupported"));
        await ReadChoices(await Theater.StartEventAsync(_script, "tushan_monthly_collection"));
        var failed = await Theater.SelectChoiceAsync("pay_wallet");
        Assert.NotNull(failed);
        Assert.Contains("没能扣", failed.RawText);
        Assert.True(Ledger.MonthlyBillDuePending);
        await ReadChoices(failed);
        Assert.NotNull(await Theater.SelectChoiceAsync("rollover"));
        Assert.Null(await Theater.AdvanceAsync());
        Assert.False(Ledger.MonthlyBillDuePending);
        Assert.Equal(1, Ledger.InterestRolloverCount);
        Assert.Equal(0, Ledger.TotalPaidDp);
        Assert.Equal(0, Progress);
        Assert.False(_service.LobbyProgression.ClaimMission(Mission).Success);

        Assert.True(_service.AlterSphere.SubmitDuelBountyForDebt(100).DebtPaidDp > 0);
        Assert.Equal(1, Progress);
    }

    [Fact]
    public async Task ActualPaymentCompletesOnceAndReplayingItsReceiptDoesNotChargeAgain()
    {
        _service.AlterSphere.AdvanceCycle(30, AlterSphereTimeSlot.Morning);
        var shop = _service.CardShop.ExportSaveDataCopy();
        shop.Coins = 150;
        _service.CardShop.ImportSaveData(shop);
        await ReadChoices(await Theater.StartEventAsync(_script, "tushan_monthly_collection"));
        var receipt = await Theater.SelectChoiceAsync("pay_wallet");
        Assert.NotNull(receipt);
        Assert.Equal(150, Ledger.TotalPaidDp);
        Assert.Equal(1, Progress);
        Assert.True(_service.LobbyProgression.ClaimMission(Mission).Success);
        int balance = _service.CardShop.GetEconomySummary().Coins;
        Theater.Stop(keepCheckpoint: true);
        var replay = await Theater.ResumeAsync(_script);
        Assert.Empty(Theater.LastError);
        Assert.Equal(receipt.RawText, replay?.RawText);
        Assert.Equal(balance, _service.CardShop.GetEconomySummary().Coins);
        Assert.Equal(150, Ledger.TotalPaidDp);
        Assert.False(_service.LobbyProgression.ClaimMission(Mission).Success);
    }

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await _service.DisposeAsync();
        _root.Delete(recursive: true);
    }
}
