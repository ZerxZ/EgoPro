using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private string ComputeDuelistRankTitleLocked(int reputation)
	{
		if (_worldScriptEngine is not null &&
			_worldScriptEngine.TryInvokeString("calc_duelist_rank_title", out string scriptedTitle, reputation) &&
			!string.IsNullOrWhiteSpace(scriptedTitle))
		{
			return scriptedTitle;
		}
		return _worldContent.UiText("world.map.duelist");
	}

	private IReadOnlyList<string> BuildPlayerTalentsLocked(int unlockedSpirits, int reputation)
	{
		var list = new List<string>(8)
		{
			_worldContent.UiText("world.talent.duelist"),
			_worldContent.FormatText("world.talent.gender", ("gender", FormatGenderLabel(CurrentPlayerProfile.Gender))),
			_worldContent.UiText("world.talent.shop"),
		};
		if (_state.GameMode == EraWorldGameMode.Free) list.Add(_worldContent.UiText("world.talent.free"));
		else list.Add(_worldContent.UiText("world.talent.story"));
		if (unlockedSpirits > 0) list.Add(_worldContent.FormatText("world.talent.spirit", ("unlockedSpirits", unlockedSpirits)));
		if (_state.TotalDuelsWon >= 3) list.Add(_worldContent.UiText("world.talent.streak"));
		if (reputation >= 50) list.Add(_worldContent.UiText("world.talent.famous"));
		if (_openWorld.GetCities().Count >= 3) list.Add(_worldContent.UiText("world.talent.traveler"));
		return list;
	}

	string IEraWorldScriptHost.FocusedCharacterId
	{
		get { lock (_sync) return ResolveTargetInternal(null)?.Id ?? ""; }
	}

	bool IEraWorldScriptHost.CharaExists(string charaId)
	{
		lock (_sync)
			return _state.Npcs.Any(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
	}

	IReadOnlyList<EraCharaDef> IEraWorldScriptHost.GetAllCharacters()
	{
		lock (_sync)
		{
			// 创建新剧场或沙箱时使用当前语言，保留玩家改名。仅脚本说话人不进入世界名册。
			var actors = _state.Npcs.ToLookup(n => n.Id, StringComparer.OrdinalIgnoreCase);
			return _openWorld.GetCharacters().Select(ch =>
			{
				var npc = actors[ch.Id].FirstOrDefault();
				return ch with
				{
					Name = npc is null ? _worldContent.UiText($"chara.{ch.Id}.name", ch.Name) : CharacterName(npc),
					ShortName = npc is null ? _worldContent.UiText($"chara.{ch.Id}.short_name", ch.ShortName) : CharacterShortName(npc),
				};
			}).ToArray();
		}
	}

	string IEraWorldScriptHost.GetCharaName(string charaId)
	{
		lock (_sync)
			return CharacterNameById(charaId);
	}

	string IEraWorldScriptHost.GetCharaShortName(string charaId)
	{
		lock (_sync)
		{
			return CharacterNameById(charaId, shortName: true);
		}
	}

	string IEraWorldScriptHost.GetCharaArchetype(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.PersonalityArchetype ?? "energetic";
	}

	int IEraWorldScriptHost.GetCharaFavor(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.Favorability ?? 0;
	}

	int IEraWorldScriptHost.AddCharaFavor(string charaId, int delta)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.Favorability = Math.Clamp(npc.Favorability + delta, 0, 999);
			_snapshotRevision++;
			return npc.Favorability;
		}
	}

	int IEraWorldScriptHost.GetCharaMood(string charaId)
	{
		lock (_sync)
			return (int)MathF.Round(_state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.Mood ?? 0f);
	}

	int IEraWorldScriptHost.AddCharaMood(string charaId, int delta)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.Mood = Math.Clamp(npc.Mood + delta, 0f, 100f);
			_snapshotRevision++;
			return (int)MathF.Round(npc.Mood);
		}
	}

	int IEraWorldScriptHost.GetCharaTalkStage(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.TalkStage ?? 0;
	}

	int IEraWorldScriptHost.AdvanceCharaTalkStage(string charaId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.TalkStage++;
			_snapshotRevision++;
			return npc.TalkStage;
		}
	}

	int IEraWorldScriptHost.GetCharaDuelDrive(string charaId)
	{
		lock (_sync)
			return (int)MathF.Round(_state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.DuelDrive ?? 0f);
	}

	int IEraWorldScriptHost.AddCharaDuelDrive(string charaId, int delta)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			npc.DuelDrive = Math.Clamp(npc.DuelDrive + delta, 12f, 100f);
			_snapshotRevision++;
			return (int)MathF.Round(npc.DuelDrive);
		}
	}

	int IEraWorldScriptHost.IncrementCharaDuelsFought(string charaId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return 0;
			return ++npc.DuelsFought;
		}
	}

	string IEraWorldScriptHost.GetCharaRoom(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.CurrentRoomId ?? "";
	}

	bool IEraWorldScriptHost.MoveCharaToRoom(string charaId, string roomId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null || !_roomsById.ContainsKey(roomId)) return false;
			npc.CurrentRoomId = roomId;
			_snapshotRevision++;
			return true;
		}
	}

	bool IEraWorldScriptHost.SummonCharaSpirit(string charaId) => SummonSpiritToCurrentRoomTyped(charaId).Success;

	bool IEraWorldScriptHost.UnlockCharaSpirit(string charaId)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return false;
			npc.IsUnlocked = true;
			_snapshotRevision++;
			return true;
		}
	}

	string IEraWorldScriptHost.AwakenNextLockedSpirit(string reason)
	{
		lock (_sync)
		{
			RpgNpcState? lockedSpirit = _state.Npcs.FirstOrDefault(static n => n.IsCardSpirit && !n.IsUnlocked);
			if (lockedSpirit is null) return "";
			UnlockSpiritInternal(lockedSpirit, reason);
			return lockedSpirit.Id;
		}
	}

	bool IEraWorldScriptHost.IsCharaFollowing(string charaId)
	{
		lock (_sync)
			return _state.Npcs.FirstOrDefault(n => n.Id.Equals(charaId, StringComparison.OrdinalIgnoreCase))?.IsFollowingPlayer ?? false;
	}

	private List<RpgNpcState> GetOrderedRoomNpcsLocked(string roomId)
	{
		string rid = string.IsNullOrWhiteSpace(roomId) ? GetCurrentRoomInternal().Id : roomId.Trim();
		return _state.Npcs
			.Where(n => string.Equals(n.CurrentRoomId, rid, StringComparison.Ordinal))
			.OrderByDescending(static n => n.IsFollowingPlayer)
			.ThenBy(static n => n.CompanionOrder)
			.ToList();
	}

	int IEraWorldScriptHost.GetInteractionCount()
	{
		lock (_sync) return InteractionIdsLocked().Length;
	}

	string IEraWorldScriptHost.GetInteractionIdAt(int index)
	{
		lock (_sync) return index < 0 ? "" : InteractionIdsLocked().ElementAtOrDefault(index) ?? "";
	}

	string IEraWorldScriptHost.GetInteractionNames()
	{
		lock (_sync)
		{
			var ids = InteractionIdsLocked();
			var names = ids.Take(4).Select(id => CharacterNameById(id, shortName: true));
			return string.Join("、", names) + (ids.Length > 4 ? _worldContent.FormatText("world.story.group", ("idsLength", ids.Length)) : "");
		}
	}

	int IEraWorldScriptHost.GetRoomNpcCount(string roomId)
	{
		lock (_sync)
			return GetOrderedRoomNpcsLocked(roomId).Count;
	}

	string IEraWorldScriptHost.GetRoomNpcIdAt(int index, string roomId)
	{
		lock (_sync)
		{
			List<RpgNpcState> list = GetOrderedRoomNpcsLocked(roomId);
			return (index >= 0 && index < list.Count) ? list[index].Id : "";
		}
	}

	string IEraWorldScriptHost.GetRoomNpcNamesSummary(string roomId)
	{
		lock (_sync)
		{
			List<RpgNpcState> list = GetOrderedRoomNpcsLocked(roomId);
			if (list.Count <= 4)
				return string.Join("、", list.Select(n => CharacterShortName(n)));
			return _worldContent.FormatText("world.story.names", ("names", string.Join("、", list.Take(3).Select(n => CharacterShortName(n)))), ("listCount", list.Count));
		}
	}

	bool IEraWorldScriptHost.TryCompanionInterject(string targetId, string roomId)
	{
		lock (_sync)
		{
			string rid = string.IsNullOrWhiteSpace(roomId) ? GetCurrentRoomInternal().Id : roomId.Trim();
			RpgNpcState? target = _state.Npcs.FirstOrDefault(n => n.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase));
			RpgNpcState? witness = _state.Npcs.FirstOrDefault(n =>
				n.IsFollowingPlayer &&
				!n.Id.Equals(targetId, StringComparison.OrdinalIgnoreCase) &&
				string.Equals(n.CurrentRoomId, rid, StringComparison.Ordinal));
			if (witness is null)
				return false;

			witness.Favorability = Math.Clamp(witness.Favorability + 5, 0, 999);
			string targetShort = target is null ? targetId : CharacterShortName(target);
			AppendNpcSpeechEntry(witness, _worldContent.FormatText("world.story.interjection", ("targetShort", targetShort), ("player", CurrentPlayerProfile.Name)));
			_snapshotRevision++;
			return true;
		}
	}
}
