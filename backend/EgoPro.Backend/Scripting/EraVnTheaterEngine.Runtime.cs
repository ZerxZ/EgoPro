using EraScript;
using EraScript.Kojo;
using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;
using Lua;

namespace EgoPro.Backend.Scripting;

public sealed partial class EraVnTheaterEngine
{
    private EraRuntime BuildSandboxedRuntime(ActiveSession session)
    {
        // Keep MaxSteps safety cap against infinite loops while disabling wall-clock ExecutionTimeout
        // so slow VN readers are never terminated mid-dialogue.
        EraRuntime rt = new EraRuntime()
            .UseCoreStd(rngSeed: session.Playback.Seed)
            .UseSandboxLimits(new EraSandboxLimits(MaxSteps: 80_000, ExecutionTimeout: null));

        // 1. Register EgoPro's four genders + all Roslyn [EraModule] host modules + EraScript stage commands
        EraScriptCatalogRegistrar.ConfigureSharedCatalog(rt.Compiler.Catalog);

        var host = session.Playback.Host;
        new EraWorldApiModule(host).InstallToLua(rt.State);
        new EraCharaApiModule(host).InstallToLua(rt.State);
        new EraStoryApiModule(host, rt).InstallToLua(rt.State);
        new EraCardsApiModule(host).InstallToLua(rt.State);

        // 3. Populate live player + world NPC character objects (auto-discovers ALL roster/Mod NPCs!)
        ExplorationUiSnapshot? snap = _snapshotProvider?.Invoke();
        string playerName = string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName.Trim();
        EraGender playerGender = EraGenderRules.Parse(_host.PlayerGenderKey, EraGenderRules.DefaultPlayerGender);
        var playerTable = CreateCharaTable(
            key: "player",
            name: playerName,
            genderKey: playerGender.ToKey(),
            genderLabel: playerGender.ToDisplayName(),
            favor: 0,
            mood: 100,
            accentHex: "#67E8F9");
        rt.SetCharacter("player", playerTable);
        rt.SetCharacter("self", playerTable);
        session.SpeakerAccents["player"] = "#67E8F9";
        session.SpeakerAccents[playerName] = "#67E8F9";

        var registeredIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "player", "self" };
        var actors = session.Playback.Capture("actors", () =>
            (snap?.AllRosterNpcs ?? snap?.PresentNpcs ?? [])
                .Select(n => new InitialActor(n.Id, n.Favorability, n.Mood)).ToArray());
        var roster = (snap?.AllRosterNpcs ?? snap?.PresentNpcs ?? []).ToLookup(n => n.Id);
        foreach (var actor in actors)
            if (roster[actor.Id].FirstOrDefault() is { } npc)
                RegisterNpcChara(rt, session, registeredIds, npc with { Favorability = actor.Favor, Mood = actor.Mood });

        // 仅脚本说话人也来自当前项目目录，不把任何固定 NPC 绑定为玩家或焦点。
        var cast = _host.GetAllCharacters();
        EraScriptCatalogRegistrar.InstallDefaultCharacterCast(rt, new EraPlayerProfile(playerName, playerGender),
            registeredIds: registeredIds, extraCharacters: cast);
        foreach (var ch in cast)
            session.SpeakerAccents.TryAdd(ch.Id, ch.AccentHex);

        string focusedId = session.Playback.Capture("focus", () => snap?.FocusedTarget?.Id ?? _host.FocusedCharacterId);
        if (EraScriptCatalogRegistrar.IsValidEraIdentifier(focusedId) &&
            rt.GetGlobal(focusedId) is { Type: LuaValueType.Table } focusedVal)
            rt.SetCharacter("target", focusedVal);

        // 4. Register live world convenience globals in both Catalog & Lua Environment
        RegisterWorldGlobalsCatalog(rt.Compiler.Catalog);
        SyncWorldGlobalsToLua(rt, session);

        // 5. Bind native EraScript .erk handlers (say / also_say / wait / cue / nar / ask / toast / bg / bgm / sfx / se / trans / camera_zoom / tr)
        rt.UseSayHandler((req, ct) => HandleSayAsync(session, req, ct));
        rt.RegisterFunction("also_say", (ctx, ct) => HandleAlsoSay(session, ctx));
        rt.RegisterFunction("wait", (ctx, ct) => HandleWaitAsync(session, ctx, ct));
        rt.RegisterFunction("cue", (ctx, ct) => HandleCueMarker(session, ctx));
        rt.RegisterFunction("nar", (ctx, ct) => HandleNarAsync(session, ctx, ct));
        rt.RegisterFunction("ask", (ctx, ct) => HandleAskChoiceAsync(session, ctx, ct));
        rt.RegisterFunction("toast", (ctx, ct) => HandleStageCue(session, "toast", ctx, forwardToast: true));
        rt.RegisterFunction("stage_cast", (ctx, ct) => HandleStageCue(session, "stage_cast", ctx));
        rt.RegisterFunction("bg", (ctx, ct) => HandleStageCue(session, "bg", ctx));
        rt.RegisterFunction("bgm", (ctx, ct) => HandleStageCue(session, "bgm", ctx));
        rt.RegisterFunction("sfx", (ctx, ct) => HandleStageCue(session, "sfx", ctx));
        rt.RegisterFunction("se", (ctx, ct) => HandleStageCue(session, "se", ctx));
        rt.RegisterFunction("trans", (ctx, ct) => HandleStageCue(session, "trans", ctx));
        rt.RegisterFunction("show_cg", (ctx, ct) => HandleShowCgCue(session, ctx));
        rt.RegisterFunction("hide_cg", (ctx, ct) => HandleHideCgCue(session, ctx));
        rt.RegisterFunction("unlock_cg", (ctx, ct) => HandleUnlockCgCue(session, ctx));
        rt.RegisterFunction("has_cg", (ctx, ct) => HandleHasCgCue(session, ctx));
        rt.RegisterFunction("camera_zoom", (ctx, ct) => HandleCameraZoomCue(session, ctx));
        rt.RegisterFunction("tr", HandleTranslateLookup);
        rt.RegisterFunction("t", HandleTranslateLookup);
        rt.RegisterFunction("current_locale", HandleCurrentLocaleLookup);

        return rt;
    }

    private void RegisterNpcChara(
        EraRuntime rt,
        ActiveSession session,
        HashSet<string> registeredIds,
        TargetNpcSnapshot npc)
    {
        if (string.IsNullOrWhiteSpace(npc.Id) || !registeredIds.Add(npc.Id))
            return;

        EraGender g = EraGenderRules.Parse(npc.GenderLabel, EraGender.Genderless);
        var tbl = CreateCharaTable(
            key: npc.Id,
            name: npc.Name,
            genderKey: g.ToKey(),
            genderLabel: string.IsNullOrWhiteSpace(npc.GenderLabel) ? g.ToDisplayName() : npc.GenderLabel,
            favor: npc.Favorability,
            mood: npc.Mood,
            accentHex: npc.AccentHex);
        rt.SetCharacter(npc.Id, tbl);
        session.SpeakerAccents[npc.Id] = npc.AccentHex;
        session.SpeakerAccents[npc.Name] = npc.AccentHex;
        if (!string.IsNullOrWhiteSpace(npc.ShortName))
            session.SpeakerAccents[npc.ShortName] = npc.AccentHex;
    }

    private static LuaTable CreateCharaTable(
        string key,
        string name,
        string genderKey,
        string genderLabel,
        int favor,
        int mood,
        string accentHex) =>
        new()
        {
            ["key"] = key,
            ["name"] = name,
            ["call_name"] = name,
            ["gender"] = genderKey,
            ["gender_label"] = genderLabel,
            ["favor"] = favor,
            ["mood"] = mood,
            ["accent"] = accentHex,
        };

    internal static void RegisterWorldGlobalsCatalog(HostTypeCatalog catalog)
    {
        EraScriptCatalogRegistrar.RegisterSharedGlobals(catalog);
    }

    private sealed record InitialActor(string Id, int Favor, int Mood);
    private sealed record WorldValues(
        string Player, int Dp, int Rep, int Stamina, int Spirit, int Day,
        string Room, string RoomName, string District, string City, string Slot, string TargetId,
        string TargetName, string TargetShort, int Favor, int TalkStage, string Clock);

    private WorldValues ReadWorldValues()
    {
        ExplorationUiSnapshot? snap = _snapshotProvider?.Invoke();
        string playerName = string.IsNullOrWhiteSpace(_host.PlayerName) ? EraGenderRules.DefaultPlayerName : _host.PlayerName.Trim();
        int dp = _host.PlayerDp;
        int rep = _host.PlayerReputation;
        int stamina = snap?.Stamina ?? 100;
        int spirit = snap?.Spirit ?? 100;
        int day = _host.CurrentDay;
        string room = snap?.RoomId ?? _host.CurrentRoomId;
        string roomName = snap?.RoomName ?? _host.CurrentRoomName;
        string district = snap?.DistrictName ?? _host.CurrentDistrictId;
        string city = snap?.CurrentCityName ?? _host.CurrentCityId;
        string slot = _host.CurrentTimeSlot;
        string targetId = snap?.FocusedTarget?.Id ?? _host.FocusedCharacterId;
        string targetName = snap?.FocusedTarget?.Name ?? (_host.CharaExists(targetId) ? _host.GetCharaName(targetId) : targetId);
        string targetShort = snap?.FocusedTarget?.ShortName ?? (_host.CharaExists(targetId) ? _host.GetCharaShortName(targetId) : targetName);
        int favor = snap?.FocusedTarget?.Favorability ?? _host.GetCharaFavor(targetId);
        int talkStage = _host.GetCharaTalkStage(targetId);
        return new(playerName, dp, rep, stamina, spirit, day, room, roomName, district, city, slot,
            targetId, targetName, targetShort, favor, talkStage, snap?.ClockText ?? "");
    }

    private void SyncWorldGlobalsToLua(EraRuntime rt, ActiveSession session)
    {
        var (playerName, dp, rep, stamina, spirit, day, room, roomName, district, city, slot,
            targetId, targetName, targetShort, favor, talkStage, clock) =
            session.Playback.Capture("globals", ReadWorldValues);
        EraGender pGender = EraGenderRules.Parse(_host.PlayerGenderKey, EraGenderRules.DefaultPlayerGender);
        rt.SetGlobal("player_name", playerName);
        EraScriptCatalogRegistrar.SyncPlayerGenderGlobals(rt, pGender);
        rt.SetGlobal("dp", dp);
        rt.SetGlobal("rep", rep);
        rt.SetGlobal("reputation", rep);
        rt.SetGlobal("stamina", stamina);
        rt.SetGlobal("spirit", spirit);
        rt.SetGlobal("day", day);
        rt.SetGlobal("room", room);
        rt.SetGlobal("room_name", roomName);
        rt.SetGlobal("district", district);
        rt.SetGlobal("city", city);
        rt.SetGlobal("time_slot", slot);
        rt.SetGlobal("target_id", targetId);
        rt.SetGlobal("target_name", targetName);
        rt.SetGlobal("target_short_name", targetShort);
        rt.SetGlobal("favor", favor);
        rt.SetGlobal("talk_stage", talkStage);
        session.CurrentClockText = clock;
    }
}
