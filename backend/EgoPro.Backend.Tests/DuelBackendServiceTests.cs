using EgoPro.Backend;
using Xunit;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend.Tests;

public sealed class DuelBackendServiceTests
{
    [Fact]
    public async Task OriginalStarlightPack_Headless1v1Duel_CompletesCleanlyAndFiresEraCutin()
    {
        string kojoPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "content", "kojo", "aria", "duel_cutin.erk"));

        // 强制使用一个空临时目录以验证 100% 零外部依赖原创演示卡组也能完整打完一局
        string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", "empty-mount-test");
        Directory.CreateDirectory(isolatedDir);

        await using var service = new DuelBackendService(explicitExternalRoot: isolatedDir, kojoFilePath: kojoPath);

        var catalog = service.GetCatalogSnapshot();
        Assert.True((int)catalog["total_card_count"]! >= 10);

        await service.StartDuelAsync(new StartDuelRequest(
            PlayerName: "Player",
            PlayerDeckId: "builtin:starlight_aria",
            BotDeckId: "builtin:vanguard_leon",
            OpponentName: "Leon",
            ChainMode: "auto",
            AiVsAiSpectate: false));

        bool sawBoardSnapshot = false;
        bool sawEraCutin = false;
        bool finished = false;

        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(25);
        while (DateTime.UtcNow < deadline && !finished)
        {
            while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
            {
                if (ev is null)
                    continue;

                if (ev.Channel == BackendEventChannel.DuelPresentation && ev.EventType == "board_updated")
                    sawBoardSnapshot = true;
                if (ev.Channel == BackendEventChannel.DuelPresentation && ev.EventType == "era_duel_cutin")
                    sawEraCutin = true;
                if (ev.Channel == BackendEventChannel.DuelPresentation && ev.EventType == "duel_ended")
                    finished = true;
            }

            AgentObservation? obs = service.GetCurrentObservation();
            if (obs?.State is AgentSessionState.DuelEnded)
            {
                finished = true;
                break;
            }

            if (obs is { HasPendingAction: true })
                await service.AutoStepCurrentPromptAsync();
            else
                await Task.Delay(15);
        }

        // 消费剩余队列中的战后结算事件
        await Task.Delay(60);
        while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
        {
            if (ev?.EventType == "era_duel_cutin")
                sawEraCutin = true;
            if (ev?.EventType == "duel_ended")
                finished = true;
        }

        Assert.True(sawBoardSnapshot, "Expected at least one board_updated snapshot.");
        Assert.True(sawEraCutin, "Expected EraScript duel_cutin.erk to emit era_duel_cutin.");
        Assert.True(finished, "Expected 1v1 original Starlight duel to reach completion within 25s.");
    }

    [Fact]
    public async Task ExternalMdPro3Mount_WhenPresent_LoadsCardsDecksAndStartsDuel()
    {
        if (!Directory.Exists(@"C:\Game\MDPro3"))
            return;

        await using var service = new DuelBackendService(explicitExternalRoot: @"C:\Game\MDPro3");
        Assert.True(service.Mount.HasExternalData);
        Assert.True(service.NamedCards.GetAllCards().Count > 5000);
        Assert.True(service.Mount.BotDecks.Count > 5);

        DeckOptionInfo aiDeck = service.Mount.BotDecks.First(static d => d.SourceKind == "external_ai");
        await service.StartDuelAsync(new StartDuelRequest(
            PlayerName: "Duelist",
            PlayerDeckId: $"ai_preset:{aiDeck.WindBotExecutorHint}",
            BotDeckId: aiDeck.Id,
            OpponentName: "WindBot"));

        // 推进猜拳/先后攻与前几步决策，确认外部 script.zip + cards.cdb 真规则运行无误
        bool enteredDuel = false;
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (DateTime.UtcNow < deadline)
        {
            AgentObservation? obs = service.GetCurrentObservation();
            if (obs is { State: AgentSessionState.InDuel, TurnCount: >= 1 })
            {
                enteredDuel = true;
                break;
            }

            if (obs is { HasPendingAction: true })
                await service.AutoStepCurrentPromptAsync();
            else
                await Task.Delay(20);
        }

        Assert.True(enteredDuel, "Expected duel using external MDPro3 cards.cdb & script.zip to enter Turn 1.");
    }
}
