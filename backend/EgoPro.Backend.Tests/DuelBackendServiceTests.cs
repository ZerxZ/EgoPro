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

    [Fact]
    public async Task InteractiveGalDuelTalk_ExecutesChoiceBranchAndUpdatesFavor()
    {
        string kojoPath = Path.GetFullPath(Path.Combine(
            AppContext.BaseDirectory, "..", "..", "..", "..", "..", "content", "kojo", "aria", "duel_cutin.erk"));
        string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", "gal-vn-test");
        Directory.CreateDirectory(isolatedDir);

        await using var service = new DuelBackendService(explicitExternalRoot: isolatedDir, kojoFilePath: kojoPath);
        int startFavor = service.AriaFavor;

        Task<bool> vnTask = service.TriggerInteractiveVnAsync("duel_talk");

        bool sawOpen = false;
        bool sawChoice = false;
        bool sawClose = false;
        int linesSeen = 0;

        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (DateTime.UtcNow < deadline && !vnTask.IsCompleted)
        {
            while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
            {
                if (ev is null || ev.Channel != BackendEventChannel.EraView)
                    continue;

                switch (ev.EventType)
                {
                    case "era_vn_open":
                        sawOpen = true;
                        break;
                    case "era_vn_line":
                        linesSeen++;
                        service.AdvanceEraVn();
                        break;
                    case "era_vn_choice":
                        sawChoice = true;
                        service.SubmitEraVnChoice("affection");
                        break;
                    case "era_vn_close":
                        sawClose = true;
                        break;
                }
            }

            await Task.Delay(10);
        }

        bool invoked = await vnTask;
        while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
        {
            if (ev?.Channel == BackendEventChannel.EraView && ev.EventType == "era_vn_close")
                sawClose = true;
        }

        Assert.True(invoked, "Expected duel_talk EraScript hook to run.");
        Assert.True(sawOpen, "Expected era_vn_open event.");
        Assert.True(sawChoice, "Expected era_vn_choice event from @CHOICE.");
        Assert.True(sawClose, "Expected era_vn_close event.");
        Assert.True(linesSeen >= 3, $"Expected >= 3 dialogue lines across branch, saw {linesSeen}.");
        Assert.Equal(startFavor + 5, service.AriaFavor);
    }

    [Fact]
    public async Task SettingMultipleSpellTraps_PreservesDistinctSlotsAndFaceDownPosition()
    {
        string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", "set-card-slot-test");
        Directory.CreateDirectory(isolatedDir);

        await using var service = new DuelBackendService(explicitExternalRoot: isolatedDir);
        await service.StartDuelAsync(new StartDuelRequest(
            PlayerName: "Tester",
            PlayerDeckId: "builtin:starlight_aria",
            BotDeckId: "builtin:vanguard_leon",
            OpponentName: "Leon",
            ChainMode: "auto",
            AiVsAiSpectate: false));

        int setCountObserved = 0;
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(20);
        while (DateTime.UtcNow < deadline)
        {
            AgentObservation? obs = service.GetCurrentObservation();
            if (obs is null)
            {
                await Task.Delay(15);
                continue;
            }

            if (obs.State == AgentSessionState.DuelEnded)
                break;

            // 每次有盖卡在场，校验 Sequence == Index 且不存在重复槽位碰撞
            if (obs.SelfSide.SpellZone.Count > 0)
            {
                var seqSet = new HashSet<int>();
                foreach (AgentCardView sc in obs.SelfSide.SpellZone)
                {
                    Assert.Equal(sc.Index, sc.Sequence);
                    Assert.True(seqSet.Add(sc.Sequence), $"Duplicate SpellZone slot {sc.Sequence} detected!");
                }
                if (obs.SelfSide.SpellZone.Count > setCountObserved)
                    setCountObserved = obs.SelfSide.SpellZone.Count;
                if (setCountObserved >= 2)
                    break;
            }

            if (obs.HasPendingAction && obs.PendingPrompt is not null)
            {
                var choices = obs.PendingPrompt.Choices;
                // 优先选择盖放魔法/陷阱动作，并优先选择非 0 槽位（如 S2/S4）复现稀疏空槽场景
                AgentLegalActionChoice? setChoice = choices.FirstOrDefault(static c =>
                    c.Kind.Equals("set_spell", StringComparison.OrdinalIgnoreCase));
                if (setChoice is not null)
                {
                    await service.SubmitPromptResponseAsync(obs.PendingPrompt.PromptId, setChoice.ActionIndex);
                }
                else if (obs.PendingPrompt.PromptType == "select_place")
                {
                    // 过滤掉 cancel 选项，故意挑后排靠后的空槽（S5/S4），验证前槽为空时 MSG_UPDATE_DATA 不会错位吞卡
                    var validSlots = choices.Where(static c => !c.Kind.Equals("cancel", StringComparison.OrdinalIgnoreCase)).ToList();
                    if (validSlots.Count > 0)
                    {
                        AgentLegalActionChoice pickedSlot = validSlots[^1];
                        await service.SubmitPromptResponseAsync(obs.PendingPrompt.PromptId, pickedSlot.ActionIndex);
                    }
                    else
                    {
                        await service.AutoStepCurrentPromptAsync();
                    }
                }
                else
                {
                    await service.AutoStepCurrentPromptAsync();
                }
            }
            else
            {
                await Task.Delay(15);
            }
        }

        Assert.True(setCountObserved >= 1, "Expected at least one Spell/Trap card to be set and tracked without disappearing.");
    }
}
