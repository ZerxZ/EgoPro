using System.Collections.Concurrent;
using EgoPro.Backend.AlterSphere;
using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using WindBot;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.AgentBridge;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;
using YGOProSharp.NativeApi;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;
using YGOProSharp.Server;
using YGOProSharp.Server.Addons;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public bool IsSolitaireHandTest => _activeDuel?.IsSolitaire ?? false;
	public bool IsMatchMode => _isMatchMode;
	public bool IsActiveDuelMatch => _activeDuel?.IsMatch ?? false;
	public string ExternalLoadWarning => _externalLoadWarning;
	public EraMonsterGenderRegistry MonsterGenders => _monsterGenders;
	public ExternalLocalizationManager Localization => _localization;
	public EraPlayerProfile PlayerProfile => _playerProfile;
	public string SelectedPlayerDeckId => _selectedPlayerDeckId;

	public void SetSelectedPlayerDeckId(string? deckId)
	{
		_selectedPlayerDeckId = string.IsNullOrWhiteSpace(deckId) ? _eraContent.PlayerDeckId : deckId.Trim();
	}
	public int TurnTimerSeconds => _turnTimerSeconds;
	public bool IsTagMode => _isTagMode;
	public bool DeveloperMode => _developerMode;
	public string OcgEngine => _developerMode ? _ocgEngine : "native";
	public string OcgEngineLabel => FormatOcgEngineLabel(OcgEngine);
	public string ActiveLocale => _localization.ActiveLocale;
	public bool HasExternalEraScript => _cutinEngine.HasExternalScriptLoaded;
	public void SetTurnTimerSeconds(int seconds)
	{
		_turnTimerSeconds = Math.Clamp(seconds, 0, 3600);
		EnqueueSystem("turn_timer_changed", new Dictionary<string, object?>
		{
			["turn_timer_seconds"] = _turnTimerSeconds,
		});
	}

	public void SetDuelMode(bool isTag)
	{
		_isTagMode = isTag;
		if (isTag) _isMatchMode = false;
		EnqueueSystem("duel_mode_changed", new Dictionary<string, object?>
		{
			["is_tag"] = _isTagMode,
			["is_match"] = _isMatchMode,
			["duel_mode"] = _isTagMode ? "tag_2v2" : (_isMatchMode ? "match_bo3" : "single_1v1"),
			["ocg_engine"] = _ocgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(_ocgEngine),
			["start_lp"] = _eraContent.DuelDefaults.Resolve(_isTagMode).Lp,
		});
	}

	public void SetMatchMode(bool isMatch)
	{
		_isMatchMode = isMatch;
		if (isMatch) _isTagMode = false;
		EnqueueSystem("duel_mode_changed", new Dictionary<string, object?>
		{
			["is_tag"] = _isTagMode,
			["is_match"] = _isMatchMode,
			["duel_mode"] = _isTagMode ? "tag_2v2" : (_isMatchMode ? "match_bo3" : "single_1v1"),
			["ocg_engine"] = _ocgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(_ocgEngine),
			["start_lp"] = _eraContent.DuelDefaults.Resolve(_isTagMode).Lp,
		});
	}

	public static string NormalizeOcgEngine(string? raw) => (raw ?? "native").Trim().ToLowerInvariant() switch
	{
		"ego_ocg" or "egoocg" or "ego" or "csharp" or "managed" => "ego_ocg",
		_ => "native",
	};

	public static string FormatOcgEngineLabel(string? engine) =>
		NormalizeOcgEngine(engine) == "ego_ocg"
			? "EgoOCG [实验性] (纯 C# 规则引擎)"
			: "OCGCore (原生 C++)";

	public void SetDeveloperMode(bool enabled)
	{
		_developerMode = enabled;
		if (!_developerMode && _ocgEngine != "native")
		{
			_ocgEngine = "native";
			EnqueueSystem("ocg_engine_changed", new Dictionary<string, object?>
			{
				["ocg_engine"] = _ocgEngine,
				["ocg_engine_label"] = FormatOcgEngineLabel(_ocgEngine),
			});
		}
		EnqueueSystem("developer_mode_changed", new Dictionary<string, object?>
		{
			["developer_mode"] = _developerMode,
			["ocg_engine"] = OcgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(OcgEngine),
		});
	}

	public void SetOcgEngine(string? engine, bool requireDeveloperMode = false)
	{
		string normalized = NormalizeOcgEngine(engine);
		if (requireDeveloperMode && !_developerMode && normalized == "ego_ocg")
			normalized = "native";
		_ocgEngine = normalized;
		EnqueueSystem("ocg_engine_changed", new Dictionary<string, object?>
		{
			["ocg_engine"] = OcgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(OcgEngine),
		});
	}

	public static string NormalizeAvatarSlot(string? slot) => (slot ?? "").Trim().ToLowerInvariant() switch
	{
		"player" or "self" or "p0" => "player",
		"partner" or "teammate" or "p1" => "partner",
		"opp1" or "opponent" or "opponent1" or "p2" => "opp1",
		"opp2" or "opponent2" or "p3" => "opp2",
		_ => "player",
	};

	public void SetAvatarPath(string slot, string? filePath, bool emitEvent = true)
	{
		string normSlot = NormalizeAvatarSlot(slot);
		string clean = string.IsNullOrWhiteSpace(filePath) ? "" : filePath.Trim();
		if (clean.Length > 0 && !File.Exists(clean))
			clean = "";

		if (clean.Length == 0)
			_avatarPaths.Remove(normSlot);
		else
			_avatarPaths[normSlot] = clean;

		if (emitEvent)
		{
			EnqueueSystem("avatar_changed", new Dictionary<string, object?>
			{
				["slot"] = normSlot,
				["path"] = GetAvatarPath(normSlot),
				["avatars"] = GetResolvedAvatarMap(),
			});
		}
	}

	public string GetAvatarPath(string slot)
	{
		string normSlot = NormalizeAvatarSlot(slot);
		if (_avatarPaths.TryGetValue(normSlot, out string? explicitPath) &&
			!string.IsNullOrWhiteSpace(explicitPath) &&
			File.Exists(explicitPath))
		{
			return explicitPath;
		}

		// Optional BYOD auto-discovery: workspace avatars/, external_data/avatars/, or any mounted BYOD source avatars/
		var searchRoots = new List<string>();
		if (!string.IsNullOrWhiteSpace(_workspace?.GameRoot)) searchRoots.Add(_workspace!.GameRoot);
		if (!string.IsNullOrWhiteSpace(_workspace?.ExternalDataRoot)) searchRoots.Add(_workspace!.ExternalDataRoot);
		foreach (string r in _mount.MountedRoots)
		{
			if (!string.IsNullOrWhiteSpace(r))
				searchRoots.Add(r);
		}
		string[] exts = [".png", ".jpg", ".jpeg", ".webp"];
		foreach (string root in searchRoots)
		{
			if (string.IsNullOrWhiteSpace(root)) continue;
			string dir = Path.Combine(root, "avatars");
			if (!Directory.Exists(dir)) continue;
			foreach (string ext in exts)
			{
				string candidate = Path.Combine(dir, normSlot + ext);
				if (File.Exists(candidate))
					return candidate;
			}
		}

		return "";
	}

	public Dictionary<string, object?> GetResolvedAvatarMap() => new()
	{
		["player"] = GetAvatarPath("player"),
		["partner"] = GetAvatarPath("partner"),
		["opp1"] = GetAvatarPath("opp1"),
		["opp2"] = GetAvatarPath("opp2"),
	};

	public void SetPlayerProfile(string? name, EraGender gender, string? portraitId = null)
	{
		string cleanName = string.IsNullOrWhiteSpace(name) ? EraGenderRules.DefaultPlayerName : name.Trim();
		string resolvedPortrait = !string.IsNullOrWhiteSpace(portraitId)
			? portraitId.Trim()
			: (!string.IsNullOrWhiteSpace(_playerProfile.PortraitId)
				? _playerProfile.PortraitId
				: PlayerPortraitCatalog.ResolveDefaultPortraitId(gender));
		_playerProfile = new EraPlayerProfile(cleanName, gender, resolvedPortrait);
		_cutinEngine.SetPlayerProfile(cleanName, gender);
		_worldSaves?.SyncActiveCharacterProfileFromPlayer();
		EnqueueSystem("player_profile_changed", new Dictionary<string, object?>
		{
			["player_name"] = cleanName,
			["player_gender"] = gender.ToKey(),
			["player_gender_label"] = gender.ToDisplayName(),
			["player_portrait_id"] = resolvedPortrait,
		});
	}

	public void SetPlayerPortrait(string portraitId)
	{
		if (string.IsNullOrWhiteSpace(portraitId))
			return;
		SetPlayerProfile(_playerProfile.Name, _playerProfile.Gender, portraitId.Trim());
	}

	public bool TryDequeueEvent(out BackendOutboundEvent? ev) => _outbound.TryDequeue(out ev);
}
