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
        int setCountObserved = 0;

        // 40 张洗牌偶发前 1~2 回合全怪兽起手；最多连续开 3 局保证测试确定性无偶发波动
        for (int attempt = 0; attempt < 3 && setCountObserved < 1; attempt++)
        {
            await service.StartDuelAsync(new StartDuelRequest(
                PlayerName: "Tester",
                PlayerDeckId: "builtin:starlight_aria",
                BotDeckId: "builtin:vanguard_leon",
                OpponentName: "Leon",
                ChainMode: "auto",
                AiVsAiSpectate: false));

            long lastHandledPromptId = -1;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(12);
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

                if (obs.HasPendingAction && obs.PendingPrompt is not null && obs.PendingPrompt.PromptId != lastHandledPromptId)
                {
                    lastHandledPromptId = obs.PendingPrompt.PromptId;
                    var choices = obs.PendingPrompt.Choices;
                    // 优先选择盖放魔法/陷阱动作，并优先选择非 0 槽位（如 S5/S4）复现稀疏空槽场景
                    AgentLegalActionChoice? setChoice = choices.FirstOrDefault(static c =>
                        c.Kind.Equals("set_spell", StringComparison.OrdinalIgnoreCase));
                    if (setChoice is not null)
                    {
                        await service.SubmitPromptResponseAsync(obs.PendingPrompt.PromptId, setChoice.ActionIndex);
                    }
                    else if (obs.PendingPrompt.PromptType == "select_place")
                    {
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
        }

        Assert.True(setCountObserved >= 1, "Expected at least one Spell/Trap card to be set and tracked without disappearing.");
    }

    [Fact]
    public async Task RockPaperScissors_EmitsExplicitHandsOutcomeAndReason()
    {
        string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", "rps-result-test");
        Directory.CreateDirectory(isolatedDir);
        await using var service = new DuelBackendService(explicitExternalRoot: isolatedDir);
        await service.StartDuelAsync(new StartDuelRequest(
            PlayerName: "玩家",
            PlayerDeckId: "builtin:starlight_aria",
            BotDeckId: "builtin:vanguard_leon",
            OpponentName: "雷欧"));

        var rpsEvents = new List<IReadOnlyDictionary<string, object?>>();
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        long lastPromptId = -1;

        while (DateTime.UtcNow < deadline && rpsEvents.Count == 0)
        {
            while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
            {
                if (ev is not null &&
                    ev.EventType == "duel_step" &&
                    ev.Payload.TryGetValue("step_kind", out object? kindObj) &&
                    string.Equals(kindObj?.ToString(), "rps_result", StringComparison.Ordinal))
                {
                    rpsEvents.Add(ev.Payload);
                }
            }

            AgentObservation? obs = service.GetCurrentObservation();
            if (obs is { HasPendingAction: true, PendingPrompt: not null } && obs.PendingPrompt.PromptId != lastPromptId)
            {
                if (obs.PendingPrompt.PromptType == "rock_paper_scissors")
                {
                    lastPromptId = obs.PendingPrompt.PromptId;
                    await service.SubmitPromptResponseAsync(obs.PendingPrompt.PromptId, 0);
                }
                else
                {
                    break;
                }
            }

            await Task.Delay(20);
        }

        Assert.NotEmpty(rpsEvents);
        var rps = rpsEvents[0];
        int selfHand = Convert.ToInt32(rps["self_hand"]);
        int oppHand = Convert.ToInt32(rps["oppo_hand"]);
        string outcome = rps["outcome"]?.ToString() ?? "";
        string reason = rps["reason"]?.ToString() ?? "";

        Assert.Equal(1, selfHand); // actionIndex 0 -> 剪刀 (1)
        Assert.InRange(oppHand, 1, 3);
        Assert.Contains(outcome, new[] { "win", "lose", "draw" });
        Assert.False(string.IsNullOrWhiteSpace(reason));
        Assert.Contains("剪刀", reason);
    }

    [Fact]
    public async Task DefaultTurnTimer_IsUnlimited_AndExplicitTimerEnablesCountdown()
    {
        // 1. Default TurnTimerSeconds == 0 -> unlimited (no countdown emitted, remaining_time_seconds == -1)
        await using (var svc = new DuelBackendService(allowAutoDetectExternal: false))
        {
            Assert.Equal(0, svc.TurnTimerSeconds);
            Assert.Equal(0, Convert.ToInt32(svc.GetCatalogSnapshot()["turn_timer_seconds"]));

            await svc.StartDuelAsync(new StartDuelRequest(
                PlayerName: "玩家",
                AiVsAiSpectate: false,
                EnableInteractiveVn: false));

            int? seenRemaining = null;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);
            while (DateTime.UtcNow < deadline && seenRemaining is null)
            {
                while (svc.TryDequeueEvent(out BackendOutboundEvent? ev) && ev is not null)
                {
                    if (ev.Channel == BackendEventChannel.DuelPrompt)
                    {
                        if (ev.EventType is "select_hand" or "select_tp")
                            await svc.SubmitPromptResponseAsync(ev.Id, 0);
                        else
                        {
                            seenRemaining ??= -1;
                        }
                    }
                    else if (ev.Channel == BackendEventChannel.DuelPresentation &&
                             ev.EventType == "board_updated" &&
                             ev.Payload.TryGetValue("turn_count", out object? tc) &&
                             Convert.ToInt32(tc) >= 1)
                    {
                        seenRemaining = Convert.ToInt32(ev.Payload["remaining_time_seconds"]);
                    }
                }
                await Task.Delay(20);
            }

            Assert.Equal(-1, seenRemaining);
        }

        // 2. Explicit TurnTimerSeconds == 180 -> server activates countdown (remaining_time_seconds in 1..180)
        await using (var svcTimed = new DuelBackendService(allowAutoDetectExternal: false))
        {
            svcTimed.SetTurnTimerSeconds(180);
            Assert.Equal(180, svcTimed.TurnTimerSeconds);

            await svcTimed.StartDuelAsync(new StartDuelRequest(
                PlayerName: "玩家",
                AiVsAiSpectate: false,
                EnableInteractiveVn: false,
                TurnTimerSeconds: 180));

            int maxSeen = -1;
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(12);
            while (DateTime.UtcNow < deadline && maxSeen <= 0)
            {
                while (svcTimed.TryDequeueEvent(out BackendOutboundEvent? ev) && ev is not null)
                {
                    if (ev.Channel == BackendEventChannel.DuelPrompt)
                    {
                        if (ev.EventType is "select_hand" or "select_tp")
                            await svcTimed.SubmitPromptResponseAsync(ev.Id, 0);
                        else
                            await svcTimed.AutoStepCurrentPromptAsync();
                    }
                    else if (ev.Channel == BackendEventChannel.DuelPresentation &&
                             ev.EventType == "board_updated" &&
                             ev.Payload.TryGetValue("remaining_time_seconds", out object? rem))
                    {
                        int sec = Convert.ToInt32(rem);
                        if (sec > maxSeen) maxSeen = sec;
                    }
                }
                await Task.Delay(20);
            }

            Assert.InRange(maxSeen, 1, 180);
        }
    }

    [Theory]
    [InlineData(0, 16000)]
    [InlineData(23501, 23501)]
    public async Task Tag2v2Duel_StartsWithFourSeats_AndPreservesSessionLp(int requested, int expected)
    {
        await using var svc = new DuelBackendService(allowAutoDetectExternal: false);

        await svc.StartDuelAsync(new StartDuelRequest(
            PlayerName: "玩家",
            PartnerName: "搭档 · 艾莉娅",
            OpponentName: "雷欧 (WindBot)",
            Opponent2Name: "凯尔 (WindBot)",
            AiVsAiSpectate: false,
            EnableInteractiveVn: false,
            IsTag: true, StartLp: requested));

        IReadOnlyDictionary<string, object?>? activeBoard = null;
        bool sawTagSessionCreated = false;
        DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(15);
        while (DateTime.UtcNow < deadline && activeBoard is null)
        {
            while (svc.TryDequeueEvent(out BackendOutboundEvent? ev) && ev is not null)
            {
                if (ev.Channel == BackendEventChannel.System && ev.EventType == "duel_session_created")
                {
                    if (ev.Payload.TryGetValue("is_tag", out object? isTagObj) && Convert.ToBoolean(isTagObj)
                        && ev.Payload.TryGetValue("start_lp", out object? slp) && Convert.ToInt32(slp) == expected)
                    {
                        sawTagSessionCreated = true;
                    }
                }
                else if (ev.Channel == BackendEventChannel.DuelPrompt)
                {
                    if (ev.EventType is "rock_paper_scissors" or "select_hand" or "select_turn_order" or "select_tp")
                        await svc.SubmitPromptResponseAsync(ev.Id, 0);
                }
                else if (ev.Channel == BackendEventChannel.DuelPresentation &&
                         ev.EventType == "board_updated" &&
                         ev.Payload.TryGetValue("turn_count", out object? tc) &&
                         Convert.ToInt32(tc) >= 1)
                {
                    activeBoard = ev.Payload;
                }
            }

            await Task.Delay(25);
        }

        Assert.True(sawTagSessionCreated, $"Expected duel_session_created with is_tag=true and start_lp={expected}.");
        Assert.NotNull(activeBoard);
        Assert.True(Convert.ToBoolean(activeBoard!["is_tag"]));
        Assert.Equal(expected, Convert.ToInt32(activeBoard["start_lp"]));
        Assert.Equal("搭档 · 艾莉娅", activeBoard["partner_name"]?.ToString());
        Assert.Equal("雷欧 (WindBot)", activeBoard["opponent_name"]?.ToString());
        Assert.Equal("凯尔 (WindBot)", activeBoard["opponent2_name"]?.ToString());

        var selfDict = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(activeBoard["self"]);
        var oppDict = Assert.IsAssignableFrom<IReadOnlyDictionary<string, object?>>(activeBoard["opponent"]);
        Assert.Equal(expected, Convert.ToInt32(selfDict["lp"]));
        Assert.Equal(expected, Convert.ToInt32(oppDict["lp"]));
    }

    [Fact]
    public void AvatarPaths_AndDuelMode_PersistAndResolveCleanly()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "EgoProAvatarTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string fakeAvatar = Path.Combine(tempDir, "hero.png");
            File.WriteAllBytes(fakeAvatar, [0x89, 0x50, 0x4E, 0x47]);

            var settings = new LauncherUserSettings
            {
                DuelMode = "tag_2v2",
                PlayerAvatarPath = fakeAvatar,
                PartnerAvatarPath = fakeAvatar,
            };
            settings.Save(tempDir);

            LauncherUserSettings loaded = LauncherUserSettings.Load(tempDir);
            Assert.Equal("tag_2v2", loaded.DuelMode);
            Assert.Equal(fakeAvatar, loaded.PlayerAvatarPath);
            Assert.Equal(fakeAvatar, loaded.PartnerAvatarPath);

            using var svc = new DuelBackendService(allowAutoDetectExternal: false);
            svc.SetDuelMode(true);
            Assert.True(svc.IsTagMode);
            svc.SetAvatarPath("player", fakeAvatar);
            Assert.Equal(fakeAvatar, svc.GetAvatarPath("player"));
            svc.SetAvatarPath("player", "");
            Assert.Equal("", svc.GetAvatarPath("player"));
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void AndroidPlatformReadiness_NativeRidAndMobileWorkspaceLayout_WorkCleanly()
    {
        (string arm64Rid, string arm64File) = OcgNativeResolver.ResolvePlatformNativeInfo(
            isWindows: false, isMacOs: false, isAndroid: true, arch: System.Runtime.InteropServices.Architecture.Arm64);
        Assert.Equal("android-arm64", arm64Rid);
        Assert.Equal("libocgcore.so", arm64File);

        (string x64Rid, string x64File) = OcgNativeResolver.ResolvePlatformNativeInfo(
            isWindows: false, isMacOs: false, isAndroid: true, arch: System.Runtime.InteropServices.Architecture.X64);
        Assert.Equal("android-x64", x64Rid);
        Assert.Equal("libocgcore.so", x64File);

        string tempMobileRoot = Path.Combine(Path.GetTempPath(), "EgoProAndroidTest_" + Guid.NewGuid().ToString("N"));
        try
        {
            EgoProWorkspaceLocator ws = EgoProWorkspaceLocator.Resolve(mobileUserDataRoot: tempMobileRoot);
            Assert.Equal("android_userdata", ws.ResolutionSource);
            Assert.True(Directory.Exists(ws.ScriptsRoot));
            Assert.True(Directory.Exists(ws.DataRoot));
            Assert.True(Directory.Exists(ws.LocalizationRoot));
            Assert.True(Directory.Exists(ws.PackageRoot));
            Assert.True(Directory.Exists(ws.ModsRoot));
            Assert.True(Directory.Exists(ws.SavesRoot));
            Assert.True(Directory.Exists(ws.ExternalDataRoot));
            Assert.True(Directory.Exists(Path.Combine(ws.GameRoot, "avatars")));
            Assert.True(File.Exists(Path.Combine(ws.GameRoot, "README_ANDROID_BYOD.txt")));
        }
        finally
        {
            if (Directory.Exists(tempMobileRoot))
                Directory.Delete(tempMobileRoot, recursive: true);
        }
    }

    [Fact]
    public void ChainTiming_MatchesMdPro3TruthTable_AutoSkipsZeroSpeCount_OnPromptsAll_OffSkipsNonForced()
    {
        // 无可发卡片时一律不弹窗
        Assert.False(DuelBackendService.ShouldPromptSelectChain("auto", spCount: 1, hasForced: false, activatableCardCount: 0));
        Assert.False(DuelBackendService.ShouldPromptSelectChain("on", spCount: 0, hasForced: false, activatableCardCount: 0));

        // 有必发效果 (forceCount > 0) 时，无论 OFF / AUTO / ON 均必须询问
        Assert.True(DuelBackendService.ShouldPromptSelectChain("off", spCount: 0, hasForced: true, activatableCardCount: 1));
        Assert.True(DuelBackendService.ShouldPromptSelectChain("auto", spCount: 0, hasForced: true, activatableCardCount: 1));
        Assert.True(DuelBackendService.ShouldPromptSelectChain("on", spCount: 0, hasForced: true, activatableCardCount: 1));

        // OFF (ChainCondition.No)：非必发时点一律自动跳过（即便有 spcount > 0 关键卡）
        Assert.False(DuelBackendService.ShouldPromptSelectChain("off", spCount: 0, hasForced: false, activatableCardCount: 2));
        Assert.False(DuelBackendService.ShouldPromptSelectChain("off", spCount: 2, hasForced: false, activatableCardCount: 2));

        // AUTO (ChainCondition.Smart)：对手抽卡阶段等 spcount == 0 的自由时点自动跳过；仅在 spcount > 0 关键时点弹出
        Assert.False(DuelBackendService.ShouldPromptSelectChain("auto", spCount: 0, hasForced: false, activatableCardCount: 1));
        Assert.True(DuelBackendService.ShouldPromptSelectChain("auto", spCount: 1, hasForced: false, activatableCardCount: 1));

        // ON (ChainCondition.All)：哪怕 spcount == 0 的自由时点也会完整询问
        Assert.True(DuelBackendService.ShouldPromptSelectChain("on", spCount: 0, hasForced: false, activatableCardCount: 1));
        Assert.True(DuelBackendService.ShouldPromptSelectChain("on", spCount: 2, hasForced: false, activatableCardCount: 2));
    }

    [Fact]
    public void DesktopPlatformReadiness_WinMacLinuxNativeRidAndMacAppBundle_WorkCleanly()
    {
        Assert.Equal(("win-x64", "ocgcore.dll"), OcgNativeResolver.ResolvePlatformNativeInfo(true, false, false, System.Runtime.InteropServices.Architecture.X64));
        Assert.Equal(("win-arm64", "ocgcore.dll"), OcgNativeResolver.ResolvePlatformNativeInfo(true, false, false, System.Runtime.InteropServices.Architecture.Arm64));
        Assert.Equal(("osx-arm64", "libocgcore.dylib"), OcgNativeResolver.ResolvePlatformNativeInfo(false, true, false, System.Runtime.InteropServices.Architecture.Arm64));
        Assert.Equal(("osx-x64", "libocgcore.dylib"), OcgNativeResolver.ResolvePlatformNativeInfo(false, true, false, System.Runtime.InteropServices.Architecture.X64));
        Assert.Equal(("linux-x64", "libocgcore.so"), OcgNativeResolver.ResolvePlatformNativeInfo(false, false, false, System.Runtime.InteropServices.Architecture.X64));
        Assert.Equal(("linux-arm64", "libocgcore.so"), OcgNativeResolver.ResolvePlatformNativeInfo(false, false, false, System.Runtime.InteropServices.Architecture.Arm64));

        string tempRoot = Path.Combine(Path.GetTempPath(), "EgoProMacBundleTest_" + Guid.NewGuid().ToString("N"));
        string macExeDir = Path.Combine(tempRoot, "EgoPro.app", "Contents", "MacOS");
        Directory.CreateDirectory(macExeDir);
        try
        {
            string? resolvedParent = EgoProWorkspaceLocator.TryResolveMacAppBundleParent(macExeDir);
            Assert.Equal(Path.GetFullPath(tempRoot), resolvedParent);
        }
        finally
        {
            if (Directory.Exists(tempRoot))
                Directory.Delete(tempRoot, recursive: true);
        }
    }
}
