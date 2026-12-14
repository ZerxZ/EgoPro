using System.Text.Json;
using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class LobbyProgressionService
{
	private bool _hasActiveSave;
	private object _slotSync = new();
	private Action? _onRewardCommitted;
	private readonly Func<bool>? _hasExternalContent;
	private string _resumeRequired = "";
	private LobbyRewardClaimResult NoSave => new(false, 0, 0, 0, 0, _resumeRequired);

	public bool HasActiveSave
	{
		get { lock (_sync) return _hasActiveSave; }
	}

	internal LobbyProgressionService(PlayerCardShopService cardShop, EraGameContentSnapshot initialContent,
		Func<bool>? hasExternalContent = null)
	{
		_cardShop = cardShop;
		_hasExternalContent = hasExternalContent;
		ReloadFromContent(initialContent);
	}

	internal void BindWorldSlots(object slotSync, Action rewardCommitted)
	{
		_slotSync = slotSync;
		_onRewardCommitted = rewardCommitted;
		ClearActiveSave();
	}

	public void CancelPendingSoloNode()
	{
		lock (_sync)
		{
			_state.PendingActiveSoloNodeId = "";
			_state.PracticeCountedOnLaunch = false;
		}
	}

	internal void ClearActiveSave()
	{
		lock (_sync)
		{
			_state = new();
			_hasActiveSave = false;
		}
	}

	internal void RestoreProgress(LobbyProgressionSaveData? data)
	{
		lock (_sync)
		{
			_state = CopyProgress(data);
			SeedInitialMissionProgressLocked();
			if (_hasExternalContent?.Invoke() == true)
				_state.MissionProgress["byod_mount"] = Math.Max(1, _state.MissionProgress.GetValueOrDefault("byod_mount"));
			_hasActiveSave = true;
		}
	}

	internal LobbyProgressionSaveData? ExportProgress()
	{
		lock (_sync) return _hasActiveSave ? CopyProgress(_state) : null;
	}

	// 进行中的对局和未显示的提示只属于当前会话。读档不能用另一场决斗补领首通。
	private static LobbyProgressionSaveData CopyProgress(LobbyProgressionSaveData? data)
	{
		var copy = new LobbyProgressionSaveData();
		if (data is null) return copy;
		copy.CompletedSoloNodeIds.UnionWith(data.CompletedSoloNodeIds ?? []);
		copy.ClaimedMissionIds.UnionWith(data.ClaimedMissionIds ?? []);
		foreach ((string id, int value) in data.MissionProgress ?? [])
			copy.MissionProgress[id] = Math.Max(value, copy.MissionProgress.GetValueOrDefault(id));
		copy.LastPlayedSoloGateId = data.LastPlayedSoloGateId ?? "";
		return copy;
	}

	internal static LobbyProgressionSaveData? ReadProgressionFile(string path)
	{
		try
		{
			return File.Exists(path)
				? JsonSerializer.Deserialize<LobbyProgressionSaveData>(File.ReadAllText(path), s_jsonOptions)
				: null;
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
		{
			return null;
		}
	}

	private LobbyRewardClaimResult? WithRewards(Func<LobbyRewardClaimResult?> run)
	{
		// 领取标记、发放卡片和自动保存共用存读档锁，期间不得切换角色。
		lock (_slotSync)
		{
			if (!HasActiveSave) return null;
			var result = run();
			if (result is { Success: true }) _onRewardCommitted?.Invoke();
			return result;
		}
	}
}
