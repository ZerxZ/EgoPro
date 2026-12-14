using EgoPro.Backend.Content;

namespace EgoPro.Backend.Scripting;

/// <summary>每个剧场会话独立的宿主。所有带副作用的脚本 API 均经播放记录校验，包括奖励、事件和 CG。</summary>
internal sealed class EraVnPlaybackHost(IEraWorldScriptHost live, EraVnPlayback playback) : IEraWorldScriptHost
{

    public string CurrentCityId => playback.Capture(nameof(CurrentCityId), () => live.CurrentCityId);
    public string CurrentDistrictId => playback.Capture(nameof(CurrentDistrictId), () => live.CurrentDistrictId);
    public string CurrentRoomId => playback.Capture(nameof(CurrentRoomId), () => live.CurrentRoomId);
    public string CurrentRoomName => playback.Capture(nameof(CurrentRoomName), () => live.CurrentRoomName);
    public string CurrentRoomPoi => playback.Capture(nameof(CurrentRoomPoi), () => live.CurrentRoomPoi);
    public bool CanSleepInCurrentRoom => playback.Capture(nameof(CanSleepInCurrentRoom), () => live.CanSleepInCurrentRoom);
    public int CurrentDay => playback.Capture(nameof(CurrentDay), () => live.CurrentDay);
    public string CurrentTimeSlot => playback.Capture(nameof(CurrentTimeSlot), () => live.CurrentTimeSlot);
    public int PlayerDp => playback.Capture(nameof(PlayerDp), () => live.PlayerDp);
    public int PlayerReputation => playback.Capture(nameof(PlayerReputation), () => live.PlayerReputation);
    public string PlayerName => playback.Capture(nameof(PlayerName), () => live.PlayerName);
    public string PlayerGenderKey => playback.Capture(nameof(PlayerGenderKey), () => live.PlayerGenderKey);
    public int PlayerStamina => playback.Capture(nameof(PlayerStamina), () => live.PlayerStamina);
    public int PlayerMaxStamina => playback.Capture(nameof(PlayerMaxStamina), () => live.PlayerMaxStamina);
    public int PlayerSpirit => playback.Capture(nameof(PlayerSpirit), () => live.PlayerSpirit);
    public int PlayerMaxSpirit => playback.Capture(nameof(PlayerMaxSpirit), () => live.PlayerMaxSpirit);
    public int PlayerMood => playback.Capture(nameof(PlayerMood), () => live.PlayerMood);
    public int PartyCount => playback.Capture(nameof(PartyCount), () => live.PartyCount);
    public bool IsGroupMode => playback.Capture(nameof(IsGroupMode), () => live.IsGroupMode);
    public int ShopStaffCount => playback.Capture(nameof(ShopStaffCount), () => live.ShopStaffCount);
    public int TotalDuelsWon => playback.Capture(nameof(TotalDuelsWon), () => live.TotalDuelsWon);
    public int OpenWorldCityCount => playback.Capture(nameof(OpenWorldCityCount), () => live.OpenWorldCityCount);
    public string GameModeKey => playback.Capture(nameof(GameModeKey), () => live.GameModeKey);

    public int AddDp(int delta, string reason) => playback.Capture(nameof(AddDp), () => live.AddDp(delta, reason));
    public bool TrySpendDp(int amount, string reason) => playback.Capture(nameof(TrySpendDp), () => live.TrySpendDp(amount, reason));
    public int AddReputation(int delta, string reason) => playback.Capture(nameof(AddReputation), () => live.AddReputation(delta, reason));
    public void GrantReward(int dp, int rep, int cardCode, string rarity, string reason) => playback.Execute(nameof(GrantReward), () => live.GrantReward(dp, rep, cardCode, rarity, reason));
    public int AddStamina(int delta) => playback.Capture(nameof(AddStamina), () => live.AddStamina(delta));
    public int AddSpirit(int delta) => playback.Capture(nameof(AddSpirit), () => live.AddSpirit(delta));
    public int AddMood(int delta) => playback.Capture(nameof(AddMood), () => live.AddMood(delta));
    public int SetMood(int value) => playback.Capture(nameof(SetMood), () => live.SetMood(value));
    public void AdvanceTime(int minutes) => playback.Execute(nameof(AdvanceTime), () => live.AdvanceTime(minutes));
    public void EnsureSleepBedroom() => playback.Execute(nameof(EnsureSleepBedroom), () => live.EnsureSleepBedroom());
    public int AdvanceNextMorning(int moodGain, int minMorningMood, int staffFavorBonus) => playback.Capture(nameof(AdvanceNextMorning), () => live.AdvanceNextMorning(moodGain, minMorningMood, staffFavorBonus));
    public int IncrementExplorations() => playback.Capture(nameof(IncrementExplorations), () => live.IncrementExplorations());
    public int RecordDuelStats(bool playerWon) => playback.Capture(nameof(RecordDuelStats), () => live.RecordDuelStats(playerWon));
    public string RevealDistrictIntel(string districtId) => playback.Capture(nameof(RevealDistrictIntel), () => live.RevealDistrictIntel(districtId));
    public string TriggerStorytellerNow(string districtId) => playback.Capture(nameof(TriggerStorytellerNow), () => live.TriggerStorytellerNow(districtId));
    public int RollRandomEgoCard() => playback.Capture(nameof(RollRandomEgoCard), () => live.RollRandomEgoCard());
    public int NextRand(int maxExclusive) => playback.Capture(nameof(NextRand), () => live.NextRand(maxExclusive));

    public bool TravelCity(string cityId) => playback.Capture(nameof(TravelCity), () => live.TravelCity(cityId));
    public bool TravelDistrict(string districtId) => playback.Capture(nameof(TravelDistrict), () => live.TravelDistrict(districtId));
    public bool MoveToRoom(string roomId) => playback.Capture(nameof(MoveToRoom), () => live.MoveToRoom(roomId));

    public string GetFlag(string key) => playback.Capture(nameof(GetFlag), () => live.GetFlag(key));
    public void SetFlag(string key, string value) => playback.Execute(nameof(SetFlag), () => live.SetFlag(key, value));
    public bool HasFlag(string key) => playback.Capture(nameof(HasFlag), () => live.HasFlag(key));
    public bool AttendedYesterday(string ruleId, string npcId) =>
        playback.Capture(nameof(AttendedYesterday), () => live.AttendedYesterday(ruleId, npcId));

    public string GetOnboardingStage() => playback.Capture(nameof(GetOnboardingStage), () => live.GetOnboardingStage());
    public bool CompleteDuelistRegistration() => playback.Capture(nameof(CompleteDuelistRegistration), () => live.CompleteDuelistRegistration());
    public string AdoptCrisisStarterDeck(string deckId) => playback.Capture(nameof(AdoptCrisisStarterDeck), () => live.AdoptCrisisStarterDeck(deckId));
    public bool HasPendingMonthlyBill() => playback.Capture(nameof(HasPendingMonthlyBill), live.HasPendingMonthlyBill);
    public string ResolveMonthlyDebtBill(string reliefKey) => playback.Capture(nameof(ResolveMonthlyDebtBill), () => live.ResolveMonthlyDebtBill(reliefKey));

    public bool RegisterDynamicCity(EraCityDef city) => playback.Capture(nameof(RegisterDynamicCity), () => live.RegisterDynamicCity(city));
    public bool RegisterDynamicDistrict(EraDistrictDef district) => playback.Capture(nameof(RegisterDynamicDistrict), () => live.RegisterDynamicDistrict(district));
    public bool RegisterDynamicRoom(EraRoomDef room) => playback.Capture(nameof(RegisterDynamicRoom), () => live.RegisterDynamicRoom(room));
    public bool ConnectCities(string cityA, string cityB) => playback.Capture(nameof(ConnectCities), () => live.ConnectCities(cityA, cityB));
    public bool ConnectDistricts(string districtA, string districtB) => playback.Capture(nameof(ConnectDistricts), () => live.ConnectDistricts(districtA, districtB));
    public bool ConnectRooms(string roomA, string roomB) => playback.Capture(nameof(ConnectRooms), () => live.ConnectRooms(roomA, roomB));

    public bool RegisterCommandCategory(EraCommandCategoryDef category) => playback.Capture(nameof(RegisterCommandCategory), () => live.RegisterCommandCategory(category));
    public bool RegisterCommand(EraCommandDef command) => playback.Capture(nameof(RegisterCommand), () => live.RegisterCommand(command));
    public bool RegisterStoryteller(EraStorytellerDef storyteller) => playback.Capture(nameof(RegisterStoryteller), () => live.RegisterStoryteller(storyteller));
    public bool RegisterIncidentTemplate(EraIncidentTemplateDef template) => playback.Capture(nameof(RegisterIncidentTemplate), () => live.RegisterIncidentTemplate(template));
    public bool SetStoryteller(string storytellerId) => playback.Capture(nameof(SetStoryteller), () => live.SetStoryteller(storytellerId));
    public bool PushIncidentTemplate(string templateId) => playback.Capture(nameof(PushIncidentTemplate), () => live.PushIncidentTemplate(templateId));

    public string FocusedCharacterId => playback.Capture(nameof(FocusedCharacterId), () => live.FocusedCharacterId);
    public string DefaultBotDeckId => playback.Capture(nameof(DefaultBotDeckId), () => live.DefaultBotDeckId);
    public string ResolveStoryText(string key) => playback.Capture(nameof(ResolveStoryText), () => live.ResolveStoryText(key));
    public bool CharaExists(string charaId) => playback.Capture(nameof(CharaExists), () => live.CharaExists(charaId));
    public IReadOnlyList<EraCharaDef> GetAllCharacters() => live.GetAllCharacters();
    public string GetCharaName(string charaId) => playback.Capture(nameof(GetCharaName), () => live.GetCharaName(charaId));
    public string GetCharaShortName(string charaId) => playback.Capture(nameof(GetCharaShortName), () => live.GetCharaShortName(charaId));
    public string GetCharaArchetype(string charaId) => playback.Capture(nameof(GetCharaArchetype), () => live.GetCharaArchetype(charaId));
    public int GetCharaFavor(string charaId) => playback.Capture(nameof(GetCharaFavor), () => live.GetCharaFavor(charaId));
    public int AddCharaFavor(string charaId, int delta) => playback.Capture(nameof(AddCharaFavor), () => live.AddCharaFavor(charaId, delta));
    public int GetCharaMood(string charaId) => playback.Capture(nameof(GetCharaMood), () => live.GetCharaMood(charaId));
    public int AddCharaMood(string charaId, int delta) => playback.Capture(nameof(AddCharaMood), () => live.AddCharaMood(charaId, delta));
    public int GetCharaTalkStage(string charaId) => playback.Capture(nameof(GetCharaTalkStage), () => live.GetCharaTalkStage(charaId));
    public int AdvanceCharaTalkStage(string charaId) => playback.Capture(nameof(AdvanceCharaTalkStage), () => live.AdvanceCharaTalkStage(charaId));
    public int GetCharaDuelDrive(string charaId) => playback.Capture(nameof(GetCharaDuelDrive), () => live.GetCharaDuelDrive(charaId));
    public int AddCharaDuelDrive(string charaId, int delta) => playback.Capture(nameof(AddCharaDuelDrive), () => live.AddCharaDuelDrive(charaId, delta));
    public int IncrementCharaDuelsFought(string charaId) => playback.Capture(nameof(IncrementCharaDuelsFought), () => live.IncrementCharaDuelsFought(charaId));
    public string GetCharaRoom(string charaId) => playback.Capture(nameof(GetCharaRoom), () => live.GetCharaRoom(charaId));
    public bool MoveCharaToRoom(string charaId, string roomId) => playback.Capture(nameof(MoveCharaToRoom), () => live.MoveCharaToRoom(charaId, roomId));
    public bool SummonCharaSpirit(string charaId) => playback.Capture(nameof(SummonCharaSpirit), () => live.SummonCharaSpirit(charaId));
    public bool UnlockCharaSpirit(string charaId) => playback.Capture(nameof(UnlockCharaSpirit), () => live.UnlockCharaSpirit(charaId));
    public string AwakenNextLockedSpirit(string reason) => playback.Capture(nameof(AwakenNextLockedSpirit), () => live.AwakenNextLockedSpirit(reason));
    public bool IsCharaFollowing(string charaId) => playback.Capture(nameof(IsCharaFollowing), () => live.IsCharaFollowing(charaId));
    public bool InviteCharaCompanion(string charaId) => playback.Capture(nameof(InviteCharaCompanion), () => live.InviteCharaCompanion(charaId));
    public int GetInteractionCount() => playback.Capture(nameof(GetInteractionCount), () => live.GetInteractionCount());
    public string GetInteractionIdAt(int index) => playback.Capture(nameof(GetInteractionIdAt), () => live.GetInteractionIdAt(index));
    public string GetInteractionNames() => playback.Capture(nameof(GetInteractionNames), () => live.GetInteractionNames());
    public int GetRoomNpcCount(string roomId) => playback.Capture(nameof(GetRoomNpcCount), () => live.GetRoomNpcCount(roomId));
    public string GetRoomNpcIdAt(int index, string roomId) => playback.Capture(nameof(GetRoomNpcIdAt), () => live.GetRoomNpcIdAt(index, roomId));
    public string GetRoomNpcNamesSummary(string roomId) => playback.Capture(nameof(GetRoomNpcNamesSummary), () => live.GetRoomNpcNamesSummary(roomId));
    public bool TryCompanionInterject(string targetId, string roomId) => playback.Capture(nameof(TryCompanionInterject), () => live.TryCompanionInterject(targetId, roomId));

    public void EmitStorySay(string speakerId, string text) => playback.Execute(nameof(EmitStorySay), () => live.EmitStorySay(speakerId, text));
    public void EmitStoryPlayerSay(string text) => playback.Execute(nameof(EmitStoryPlayerSay), () => live.EmitStoryPlayerSay(text));
    public void EmitStoryNarration(string text) => playback.Execute(nameof(EmitStoryNarration), () => live.EmitStoryNarration(text));
    public void EmitStoryNarrationQuote(string text, string highlightQuote) => playback.Execute(nameof(EmitStoryNarrationQuote), () => live.EmitStoryNarrationQuote(text, highlightQuote));
    public void EmitStoryThought(string text) => playback.Execute(nameof(EmitStoryThought), () => live.EmitStoryThought(text));
    public void EmitStoryIncidentLog(string title, string text, string accentHex) => playback.Execute(nameof(EmitStoryIncidentLog), () => live.EmitStoryIncidentLog(title, text, accentHex));
    public void EmitStorySystemLog(string text) => playback.Execute(nameof(EmitStorySystemLog), () => live.EmitStorySystemLog(text));
    public void EmitStoryToast(string text) => playback.Execute(nameof(EmitStoryToast), () => live.EmitStoryToast(text));
    public void SetStatusMessage(string statusMessage) => playback.Execute(nameof(SetStatusMessage), () => live.SetStatusMessage(statusMessage));
    internal PendingExplorationDuelLaunch? Duel { get; private set; }

    public bool QueueStoryDuel(string npcId, string deckId, string wagerKind)
    {
        if (live is not EraRpgWorldService world)
            return playback.Capture(nameof(QueueStoryDuel), () => live.QueueStoryDuel(npcId, deckId, wagerKind));

        // 读档回放只恢复请求，不发送。由当前世界重新核对目标，保留原来的 bool 回放格式。
        var launch = world.PrepareStoryDuel(npcId, deckId, wagerKind);
        bool accepted = playback.Capture(nameof(QueueStoryDuel), () => launch is not null);
        if (accepted) Duel = launch;
        return accepted;
    }
    public bool ShowStoryCg(string cgId, string caption) => playback.Capture(nameof(ShowStoryCg), () => live.ShowStoryCg(cgId, caption));
    public void HideStoryCg() => playback.Execute(nameof(HideStoryCg), () => live.HideStoryCg());
    public bool UnlockStoryCg(string cgId) => playback.Capture(nameof(UnlockStoryCg), () => live.UnlockStoryCg(cgId));
    public bool HasStoryCg(string cgId) => playback.Capture(nameof(HasStoryCg), () => live.HasStoryCg(cgId));

    public bool GrantCardToPlayer(int cardCode, string rarity) => playback.Capture(nameof(GrantCardToPlayer), () => live.GrantCardToPlayer(cardCode, rarity));
    public string GetCardName(int cardCode) => playback.Capture(nameof(GetCardName), () => live.GetCardName(cardCode));
    public string GetMonsterGenderKey(int cardCode) => playback.Capture(nameof(GetMonsterGenderKey), () => live.GetMonsterGenderKey(cardCode));
    public bool SetMonsterGenderKey(int cardCode, string genderKey) => playback.Capture(nameof(SetMonsterGenderKey), () => live.SetMonsterGenderKey(cardCode, genderKey));
}
