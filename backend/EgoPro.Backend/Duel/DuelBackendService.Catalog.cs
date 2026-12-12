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
	public IReadOnlyDictionary<string, object?> GetCatalogSnapshot()
	{
		return new Dictionary<string, object?>
		{
			["has_external_data"] = _mount.HasExternalData,
			["mounted_root"] = _mount.MountedRoot ?? "",
			["mounted_roots"] = _mount.MountedRoots.Cast<object?>().ToList(),
			["external_sources"] = _mount.MountedSources.Select(static s => (object?)new Dictionary<string, object?>
			{
				["id"] = s.Id,
				["path"] = s.Path,
				["kind"] = s.Kind,
				["label"] = s.Label,
				["detected_kind"] = s.DetectedKind,
				["enabled"] = s.Enabled,
				["available"] = s.IsAvailable,
				["db_count"] = s.DatabaseCount,
				["script_count"] = s.ScriptSourceCount,
				["art_count"] = s.ArtSourceCount,
				["deck_count"] = s.DeckCount,
				["status_note"] = s.StatusNote,
			}).ToList(),
			["external_source_count"] = _mount.MountedSources.Count(static s => s.Enabled && s.IsAvailable),
			["external_client_kind"] = _mount.DetectedClientKind,
			["external_load_warning"] = _externalLoadWarning,
			["external_db_count"] = _mount.DatabasePaths.Count,
			["external_archive_count"] = _mount.ScriptArchives.Count,
			["external_script_dir_count"] = _mount.ScriptDirectories.Count,
			["external_art_dir_count"] = _mount.ArtDirectories.Count,
			["external_field_art_dir_count"] = _mount.FieldArtDirectories.Count,
			["external_archive_art_count"] = _mount.ArchiveArtEntryCount,
			["external_sound_dir_count"] = _mount.SoundDirectories.Count,
			["external_audio_sfx_count"] = _mount.Audio.SfxCount,
			["external_audio_bgm_count"] = _mount.Audio.BgmCount,
			["external_single_puzzle_count"] = _mount.SinglePuzzleCount,
			["external_pack_deck_count"] = _mount.PackDeckCount,
			["card_back_path"] = _mount.CardBackPath ?? "",
			["opp_card_back_path"] = _mount.Skin.OpponentCardBackPath ?? _mount.CardBackPath ?? "",
			["skin_name"] = _mount.Skin.SkinName,
			["skin_source"] = _mount.Skin.SourceKind,
			["skin_mat_path"] = _mount.Skin.MatTexturePath ?? "",
			["skin_field_overlay_path"] = _mount.Skin.FieldOverlayPath ?? "",
			["skin_phase_orb_path"] = _mount.Skin.PhaseOrbTexturePath ?? "",
			["audio_sfx"] = _mount.Audio.SfxPaths.ToDictionary(static kv => kv.Key, static kv => (object?)kv.Value),
			["audio_bgm"] = _mount.Audio.BgmByMood.ToDictionary(static kv => kv.Key, static kv => (object?)kv.Value.Cast<object?>().ToList()),
			["total_card_count"] = _namedCards.GetAllCards().Count,
			["aria_favor"] = _cutinEngine.CurrentAriaFavor,
			["player_name"] = _playerProfile.Name,
			["player_gender"] = _playerProfile.Gender.ToKey(),
			["player_gender_label"] = _playerProfile.Gender.ToDisplayName(),
			["turn_timer_seconds"] = _turnTimerSeconds,
			["is_tag"] = _isTagMode,
			["duel_mode"] = _isTagMode ? "tag_2v2" : "single_1v1",
			["developer_mode"] = _developerMode,
			["ocg_engine"] = OcgEngine,
			["ocg_engine_label"] = FormatOcgEngineLabel(OcgEngine),
			["avatars"] = GetResolvedAvatarMap(),
			["default_monster_gender"] = EraGenderRules.DefaultMonsterGender.ToKey(),
			["default_monster_gender_label"] = EraGenderRules.DefaultMonsterGender.ToDisplayName(),
			["monster_gender_override_count"] = _monsterGenders.OverrideCount,
			["has_external_era_script"] = _cutinEngine.HasExternalScriptLoaded,
			["loaded_scripts_count"] = _cutinEngine.LoadedScriptCount,
			["hot_reload_enabled"] = IsHotReloadEnabled,
			["hot_reload_count"] = HotReloadCount,
			["scripts_count"] = _workspace?.EnumerateEraScriptFiles().Count ?? _cutinEngine.LoadedScriptCount,
			["data_count"] = _workspace?.EnumerateDataFiles().Count ?? 0,
			["localization_count"] = _localization.LoadedSourceCount,
			["localization_zip_count"] = _localization.ZipPackCount,
			["localization_entries_count"] = _localization.TotalEntryCount,
			["locale"] = _localization.ActiveLocale,
			["available_locales"] = _localization.GetAvailableLocales().Cast<object?>().ToList(),
			["package_count"] = _workspace?.EnumeratePackagePckFiles().Count ?? 0,
			["mods_count"] = _workspace?.EnumerateModDirectories().Count ?? 0,
			["launcher_notice"] = EraGenderRules.LauncherComplianceNotice,
			["player_decks"] = _deckWorkspace.GetLocalDeckOptions()
				.Concat(_mount.PlayerDecks)
				.Select(d =>
				{
					(int m, int e, int s, int[] pickups) = DeckWorkspaceService.QuickInspectDeckOption(d, _mount, forBot: false);
					return (object?)new Dictionary<string, object?>
					{
						["id"] = d.Id,
						["name"] = d.DisplayName,
						["source"] = d.SourceKind,
						["main_count"] = m,
						["extra_count"] = e,
						["side_count"] = s,
						["pickup_codes"] = pickups.Select(static c => (object?)c).ToList(),
					};
				}).ToList(),
			["bot_decks"] = _mount.BotDecks.Select(d =>
			{
				(int m, int e, int s, int[] pickups) = DeckWorkspaceService.QuickInspectDeckOption(d, _mount, forBot: true);
				return (object?)new Dictionary<string, object?>
				{
					["id"] = d.Id,
					["name"] = d.DisplayName,
					["source"] = d.SourceKind,
					["main_count"] = m,
					["extra_count"] = e,
					["side_count"] = s,
					["pickup_codes"] = pickups.Select(static c => (object?)c).ToList(),
				};
			}).ToList(),
			["local_decks_root"] = _deckWorkspace.LocalDecksRoot,
			["banlist_count"] = _banlists.Summaries.Count,
			["setcode_count"] = _setcodes.SetnameCount,
		};
	}

	public IReadOnlyDictionary<string, object?> GetCardDetail(int code)
	{
		if (code <= 0 || !_namedCards.TryGetCard(code, out NamedCard? card))
		{
			return new Dictionary<string, object?>
			{
				["code"] = code,
				["found"] = false,
				["name"] = code > 0 ? $"Card #{code}" : "里侧表示卡片",
				["desc"] = code > 0 ? "未在当前挂载卡库中找到该卡文本。" : "当前处于里侧/未知状态。",
			};
		}

		return BuildCardMetadataDict(card);
	}
}
