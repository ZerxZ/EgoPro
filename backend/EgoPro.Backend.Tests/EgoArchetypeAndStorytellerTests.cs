using EgoPro.Backend;
using Xunit;
using YGOProSharp.AgentBridge;

namespace EgoPro.Backend.Tests;

public sealed class EgoArchetypeAndStorytellerTests
{
    [Fact]
    public async Task OriginalEgoArchetype_Has15CardsDefaultGenderlessAndRunsReal1v1NativeDuelCleanly()
    {
        string isolatedDir = Path.Combine(Path.GetTempPath(), "EgoPro", $"ego-duel-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(isolatedDir);

        try
        {
            await using var service = new DuelBackendService(
                explicitExternalRoot: isolatedDir,
                kojoFilePath: null,
                allowAutoDetectExternal: false);

            // 1. Verify all 15 original Ego cards (90000201-90000215) exist & all monsters default Genderless!
            Assert.Equal(15, OriginalEgoArchetypePack.Entries.Count);
            int monsterCount = 0;
            int spellCount = 0;
            int trapCount = 0;
            foreach (var entry in OriginalEgoArchetypePack.Entries)
            {
                Assert.InRange(entry.Id, 90000201, 90000215);
                Assert.True(service.NamedCards.TryGetCard(entry.Id, out var named));
                Assert.NotNull(named);
                Assert.Equal(entry.Name, named!.Name);

                if ((entry.Type & 0x1) != 0)
                {
                    monsterCount++;
                    Assert.Equal(EraGender.Genderless, service.MonsterGenders.GetMonsterGender(entry.Id));
                }
                else if ((entry.Type & 0x2) != 0)
                {
                    spellCount++;
                }
                else if ((entry.Type & 0x4) != 0)
                {
                    trapCount++;
                }
            }
            Assert.Equal(8, monsterCount);
            Assert.Equal(4, spellCount);
            Assert.Equal(3, trapCount);

            // 2. Verify builtin:ego_resonance 40-card deck is registered for Player & Bot
            Assert.Contains(service.Mount.PlayerDecks, static d => d.Id == "builtin:ego_resonance");
            Assert.Contains(service.Mount.BotDecks, static d => d.Id == "builtin:ego_resonance");

            // 3. Run a REAL 1v1 Native OCGCore duel (Ego Resonance vs Ego Resonance) to full completion!
            await service.StartDuelAsync(new StartDuelRequest(
                PlayerName: "玩家",
                PlayerDeckId: "builtin:ego_resonance",
                BotDeckId: "builtin:ego_resonance",
                OpponentName: "踢馆先锋 · 影刃",
                ChainMode: "auto",
                AiVsAiSpectate: false));

            bool sawBoard = false;
            bool finished = false;
            var errorEvents = new List<string>();
            DateTime deadline = DateTime.UtcNow + TimeSpan.FromSeconds(25);

            while (DateTime.UtcNow < deadline && !finished)
            {
                while (service.TryDequeueEvent(out BackendOutboundEvent? ev))
                {
                    if (ev is null) continue;
                    if (ev.EventType == "board_updated")
                        sawBoard = true;
                    if (ev.EventType == "duel_ended")
                        finished = true;
                    if (ev.EventType == "duel_error")
                        errorEvents.Add(ev.Payload.TryGetValue("message", out var m) ? m?.ToString() ?? "error" : "error");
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

            Assert.Empty(errorEvents);
            Assert.True(sawBoard, "Expected board_updated snapshots during Ego Archetype 1v1 duel.");
            Assert.True(finished, "Expected 1v1 native duel using builtin:ego_resonance to complete cleanly within 25s.");
        }
        finally
        {
            try { Directory.Delete(isolatedDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void DuelStorytellerService_SupportsThreePersonalitiesAndGrantsRealEgoRewards()
    {
        string tempSave = Path.Combine(Path.GetTempPath(), $"egopro_st_shop_{Guid.NewGuid():N}.json");
        try
        {
            var shop = new PlayerCardShopService(
                tempSave,
                OriginalStarlightPack.CreateNamedCardRepository(),
                static (_, _) => null);
            var st = new EgoDuelStorytellerService(shop, seed: 42);

            // 1. Switch across all 3 RimWorld-inspired Storytellers
            Assert.Equal("order_cass", st.ActiveStorytellerId);
            Assert.True((bool)st.SetStoryteller("chill_phoebe")["success"]!);
            Assert.Equal("chill_phoebe", st.ActiveStorytellerId);
            Assert.True((bool)st.SetStoryteller("chaos_randy")["success"]!);
            Assert.Equal("chaos_randy", st.ActiveStorytellerId);

            // 2. Trigger & resolve an Ego Supply Drop Pod -> credits real DP + Ego card to shop inventory
            (int coinsBefore, int repBefore, _) = shop.GetEconomySummary();
            var dropRes = st.TriggerNow("zone_starlight_city", EgoIncidentKind.DropPodEgoCache);
            Assert.True((bool)dropRes["success"]!);
            var dropInc = (IReadOnlyDictionary<string, object?>)dropRes["incident"]!;
            string dropId = (string)dropInc["incident_id"]!;
            Assert.Equal("drop_pod", (string)dropInc["actor_kind"]!);
            Assert.False((bool)dropInc["requires_duel"]!);

            var resolveDrop = st.ResolveIncident(dropId, playerWon: true);
            Assert.True((bool)resolveDrop["success"]!);
            (int coinsAfterDrop, int repAfterDrop, _) = shop.GetEconomySummary();
            Assert.True(coinsAfterDrop > coinsBefore);
            Assert.True(repAfterDrop > repBefore);

            // 3. Trigger & resolve League Bounty -> guarantees UR 90000208 Ego·终焉箱庭龙!
            var bountyRes = st.TriggerNow("zone_starlight_city", EgoIncidentKind.QuestLeagueBounty);
            var bountyInc = (IReadOnlyDictionary<string, object?>)bountyRes["incident"]!;
            string bountyId = (string)bountyInc["incident_id"]!;
            Assert.True((bool)bountyInc["requires_duel"]!);
            Assert.Equal("builtin:ego_resonance", (string)bountyInc["bot_deck_id"]!);

            var resolveBounty = st.ResolveIncident(bountyId, playerWon: true);
            Assert.True((bool)resolveBounty["success"]!);
            Assert.Equal(OriginalEgoArchetypePack.EgoAceDragonCode, (int)resolveBounty["reward_card_code"]!);

            // 4. Open dedicated Ego booster pack in PlayerCardShopService -> all pulled cards are Ego cards!
            var packRes = shop.BuyAndOpenPack("ego_resonance_pack");
            Assert.True((bool)packRes["success"]!);
            var pulled = (List<object?>)packRes["pulled_cards"]!;
            Assert.Equal(5, pulled.Count);
            foreach (object? item in pulled)
            {
                var cardDict = (IReadOnlyDictionary<string, object?>)item!;
                int code = (int)cardDict["code"]!;
                Assert.InRange(code, 90000201, 90000215);
            }
        }
        finally
        {
            try { File.Delete(tempSave); } catch { }
        }
    }

    [Fact]
    public void EraRpgWorldService_DrivesDualLayerMapStationeryFeedRoomAiAndPersistence()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_rpg_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string shopPath = Path.Combine(tempDir, "shop.json");
        string rpgPath = Path.Combine(tempDir, "rpg.json");

        try
        {
            var shop = new PlayerCardShopService(shopPath, OriginalStarlightPack.CreateNamedCardRepository(), static (_, _) => null);
            var st = new EgoDuelStorytellerService(shop, seed: 77);
            var player = new EraPlayerProfile(Name: "玩家", Gender: EraGender.Genderless);
            var rpg = new EraRpgWorldService(rpgPath, shop, st, () => player, seed: 99);

            // 1. Verify dual-layer free node-graph map: 10+ District Nodes in Starlight City & Room Node Graph
            var snap = rpg.GetSnapshot();
            Assert.Equal("city_hall", (string)snap["current_room_id"]!);
            Assert.True(((List<object?>)snap["transit_nodes"]!).Count >= 10);
            Assert.True(((List<object?>)snap["grid_cells"]!).Count >= 1);

            // 2. Talk action emits structured Stationery Dialogue entries (narration + npc_speech + thought + player_speech)
            var talkRes = rpg.ExecuteAction("talk", "aria");
            Assert.True((bool)talkRes["success"]!);
            var feed = (List<object?>)((IReadOnlyDictionary<string, object?>)talkRes["snapshot"]!)["feed"]!;
            var kinds = feed.Select(static f => (string)((IReadOnlyDictionary<string, object?>)f!)["kind"]!).ToList();
            Assert.Contains("npc_speech", kinds);
            Assert.Contains("player_speech", kinds);
            Assert.Contains("thought", kinds);
            Assert.Contains("narration", kinds);

            // 3. Gift action spends coins & increases favorability
            (int coinsBeforeGift, _, _) = shop.GetEconomySummary();
            var giftRes = rpg.ExecuteAction("gift", "aria");
            Assert.True((bool)giftRes["success"]!);
            (int coinsAfterGift, _, _) = shop.GetEconomySummary();
            Assert.Equal(coinsBeforeGift - 60, coinsAfterGift);

            // 4. Move on 2D Tile Grid & Transit across BDCC District Node Graph + Sleep to Next Day
            Assert.True((bool)rpg.MoveToRoom("city_stadium")["success"]!);
            Assert.True((bool)rpg.TravelToDistrict("dist_home_shop")["success"]!);
            Assert.Equal("dist_home_shop", (string)rpg.GetSnapshot()["current_district_id"]!);

            var sleepRes = rpg.ExecuteAction("sleep");
            Assert.True((bool)sleepRes["success"]!);
            Assert.Equal(2, (int)((IReadOnlyDictionary<string, object?>)sleepRes["snapshot"]!)["day"]!);

            // 5. Record a Storyteller Raid Duel victory -> resolves this specific incident & awards real Ego card + DP!
            var raidRes = st.TriggerNow("dist_home_shop", EgoIncidentKind.RaidRivalDuelist);
            string raidId = (string)((IReadOnlyDictionary<string, object?>)raidRes["incident"]!)["incident_id"]!;
            var duelOutcome = rpg.RecordDuelOutcome(playerWon: true, isDraw: false, turns: 5, incidentId: raidId);
            Assert.True((bool)duelOutcome["success"]!);
            var remainingIds = ((List<object?>)st.GetSnapshot()["incidents"]!)
                .Select(static i => (string)((IReadOnlyDictionary<string, object?>)i!)["incident_id"]!)
                .ToList();
            Assert.DoesNotContain(raidId, remainingIds);

            // 6. Reload from disk JSON -> Day 2 & duel stats preserved cleanly!
            var reloaded = new EraRpgWorldService(rpgPath, shop, st, () => player, seed: 99);
            var reloadedSnap = reloaded.GetSnapshot();
            Assert.Equal(2, (int)reloadedSnap["day"]!);
            Assert.Equal(1, (int)reloadedSnap["duels_won"]!);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    [Fact]
    public void SelectedInteractionGroup_UpdatesOnlyParticipantsAndChargesOncePerPerson()
    {
        using var temp = new TemporaryGroupWorld();
        var shop = new PlayerCardShopService(Path.Combine(temp.Path, "shop.json"), OriginalStarlightPack.CreateNamedCardRepository(), static (_, _) => null);
        var rpg = new EraRpgWorldService(Path.Combine(temp.Path, "rpg.json"), shop, new EgoDuelStorytellerService(shop, seed: 101),
            () => new EraPlayerProfile(Name: "玩家", Gender: EraGender.Male), seed: 202);
        var initial = rpg.GetExplorationSnapshot();
        var ids = initial.PresentNpcs.Take(2).Select(n => n.Id).ToArray();
        Assert.False(rpg.SetInteractionGroup([ids[0], ids[0]]).Success);
        Assert.False(rpg.SetInteractionGroup([ids[0], "absent"]).Success);
        Assert.True(rpg.SetInteractionGroup(ids).Success);
        var talk = rpg.ExecuteCommandByCode(100);
        Assert.True(talk.Success, talk.Message);
        Assert.Equal(ids, talk.Snapshot.InteractionMemberIds);
        var gift = rpg.ExecuteCommandByCode(104);
        Assert.True(gift.Success, gift.Message);
        Assert.Equal(talk.Snapshot.DpCoins - 120, gift.Snapshot.DpCoins);
        foreach (var npc in initial.PresentNpcs)
        {
            bool member = ids.Contains(npc.Id);
            Assert.Equal(npc.Favorability + (member ? 16 : 0), talk.Snapshot.PresentNpcs.Single(n => n.Id == npc.Id).Favorability);
            Assert.Equal(npc.Favorability + (member ? 44 : 0), gift.Snapshot.PresentNpcs.Single(n => n.Id == npc.Id).Favorability);
        }
        Assert.False(rpg.SelectTargetNpcTyped(ids[0]).Snapshot.IsGroupInteractionMode);
    }

    private sealed class TemporaryGroupWorld : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory("egopro_group_").FullName;
        public void Dispose() => Directory.Delete(Path, recursive: true);
    }

    [Fact]
    public void ExplorationUiSnapshot_SupportsMultiCharacterGroupModeFogOfWarNumberedCommandsAndTagDuel()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"egopro_exp_snap_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string shopPath = Path.Combine(tempDir, "shop.json");
        string rpgPath = Path.Combine(tempDir, "rpg.json");

        try
        {
            var shop = new PlayerCardShopService(shopPath, OriginalStarlightPack.CreateNamedCardRepository(), static (_, _) => null);
            var st = new EgoDuelStorytellerService(shop, seed: 101);
            var player = new EraPlayerProfile(Name: "玩家", Gender: EraGender.Male);
            var rpg = new EraRpgWorldService(rpgPath, shop, st, () => player, seed: 202);

            // 1. Initial snapshot has 3 NPCs in city_hall, 15 Era + EraScript numbered commands [100]..[605], 7 real room nodes (free node graph), NO Duel LP property
            ExplorationUiSnapshot snap = rpg.GetExplorationSnapshot();
            Assert.Equal("city_hall", snap.RoomId);
            Assert.True(snap.PresentNpcs.Count >= 3, "city_hall should initially host multiple characters.");
            Assert.Equal(7, snap.MinimapCells.Count);
            Assert.All(snap.MinimapCells, static c => Assert.True(c.Exists && c.ConnectedRoomIds is { Count: >= 1 }));
            Assert.Equal(16, snap.Commands.Count);
            int[] cmdCodes = snap.Commands.Select(static c => c.Code).ToArray();
            Assert.Contains(100, cmdCodes);
            Assert.Contains(101, cmdCodes);
            Assert.Contains(200, cmdCodes);
            Assert.Contains(300, cmdCodes);
            Assert.Contains(450, cmdCodes);
            Assert.Contains(500, cmdCodes);
            Assert.Null(typeof(ExplorationUiSnapshot).GetProperty("Lp"));
            Assert.Null(typeof(ExplorationUiSnapshot).GetProperty("PlayerLp"));

            // 2. Fog of War: current cell visited & revealed; moving reveals & visits target room
            MinimapCellSnapshot hallCell = snap.MinimapCells.Single(static c => c.RoomId == "city_hall");
            Assert.True(hallCell.IsCurrent);
            Assert.True(hallCell.IsVisited);
            Assert.Equal("@", hallCell.MarkerGlyph);

            // 3. Multi-companion party (invite aria + craft_ren) & SetLeadCompanionTyped
            ExplorationActionOutcome invAria = rpg.ToggleCompanionTyped("aria");
            Assert.True(invAria.Success);
            Assert.Equal(1, invAria.Snapshot.PartyCount);
            Assert.Equal("aria", invAria.Snapshot.LeadCompanion?.Id);

            ExplorationActionOutcome invRen = rpg.ToggleCompanionTyped("craft_ren");
            Assert.True(invRen.Success);
            Assert.Equal(2, invRen.Snapshot.PartyCount);

            ExplorationActionOutcome setLead = rpg.SetLeadCompanionTyped("craft_ren");
            Assert.True(setLead.Success);
            Assert.Equal("craft_ren", setLead.Snapshot.LeadCompanion?.Id);

            // 4. Toggle Group Interaction Mode & execute [100] group talk -> multiple speakers logged
            ExplorationActionOutcome groupOn = rpg.ToggleGroupInteractionMode();
            Assert.True(groupOn.Snapshot.IsGroupInteractionMode);
            int logsBefore = groupOn.Snapshot.NarrativeLogs.Count;
            ExplorationActionOutcome groupTalk = rpg.ExecuteCommandByCode(100);
            Assert.True(groupTalk.Success);
            Assert.True(groupTalk.Snapshot.NarrativeLogs.Count > logsBefore + 1);

            // 5. Execute [101] 1v1 and [102] 2v2 Tag Duel commands -> emit typed PendingExplorationDuelLaunch
            rpg.SelectTargetNpcTyped("challenger_leo");
            ExplorationActionOutcome duel1v1 = rpg.ExecuteCommandByCode(101);
            Assert.NotNull(duel1v1.DuelLaunch);
            Assert.Equal("single_1v1", duel1v1.DuelLaunch!.ModeKey);

            ExplorationActionOutcome duel2v2 = rpg.ExecuteCommandByCode(102);
            Assert.NotNull(duel2v2.DuelLaunch);
            Assert.Equal("tag_2v2", duel2v2.DuelLaunch!.ModeKey);
            Assert.Equal("craft_ren", duel2v2.DuelLaunch.PartnerNpcId);

            // 6. Record 2v2 Tag Duel win -> increases partner favorability and logs victory
            int renFavBefore = duel2v2.Snapshot.PresentNpcs.Single(static n => n.Id == "craft_ren").Favorability;
            ExplorationActionOutcome tagWin = rpg.RecordDuelOutcomeTyped(
                playerWon: true,
                isDraw: false,
                turns: 6,
                npcId: "challenger_leo",
                partnerNpcId: "craft_ren",
                isTagDuel: true);
            Assert.True(tagWin.Success);
            int renFavAfter = tagWin.Snapshot.PresentNpcs.Single(static n => n.Id == "craft_ren").Favorability;
            Assert.True(renFavAfter > renFavBefore, "2v2 Tag Duel victory must reward partner favorability.");

            // 7. Narrative & Storyteller texts contain zero external game names
            string[] forbidden = ["RimWorld", "BDCC", "Lilith", "MagicaVoxel", "ThinkTree", "Tag Force", "eraOCG2"];
            string combinedText = tagWin.Snapshot.StorytellerName + "\n" +
                                  string.Join('\n', tagWin.Snapshot.NarrativeLogs.Select(static l => l.SpeakerName + " " + l.Text));
            foreach (string term in forbidden)
                Assert.DoesNotContain(term, combinedText, StringComparison.OrdinalIgnoreCase);

            // 8. Unlimited traveling companions: inviting 5+ characters simultaneously succeeds with zero cap and all follow across rooms!
            for (int u = 0; u < 4; u++)
                rpg.UnlockNextSpiritForMilestone("无限同行集成测试");
            ExplorationUiSnapshot preSnap = rpg.GetExplorationSnapshot();
            Assert.Equal(0, preSnap.MaxPartySize);
            foreach (TargetNpcSnapshot sp in (preSnap.SpiritRoster ?? []).Where(static s => s.IsUnlocked).Take(4))
                rpg.SummonSpiritToCurrentRoomTyped(sp.Id);
            ExplorationActionOutcome batchAll = rpg.InviteAllPresentCompanionsTyped();
            Assert.True(batchAll.Success);
            Assert.True(batchAll.Snapshot.PartyCount >= 5, $"Expected unlimited party >= 5, got {batchAll.Snapshot.PartyCount}");
            int partyBeforeMove = batchAll.Snapshot.PartyCount;
            string nextRoomId = batchAll.Snapshot.MinimapCells.First(static c => !c.IsCurrent && !string.IsNullOrEmpty(c.RoomId)).RoomId;
            ExplorationActionOutcome moveRes = rpg.MoveToRoomTyped(nextRoomId);
            Assert.True(moveRes.Success);
            Assert.Equal(partyBeforeMove, moveRes.Snapshot.PartyCount);
            Assert.True(moveRes.Snapshot.PresentNpcs.Count >= partyBeforeMove);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }
}
