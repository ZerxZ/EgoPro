using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public PlayerPortraitCatalog GetPlayerPortraitCatalog()
	{
		EnsureBackendInitialized();
		return _service!.PlayerPortraits;
	}

	public CgGallerySnapshot GetCgGallerySnapshot()
	{
		EnsureBackendInitialized();
		return _service!.CgGallery.GetSnapshot();
	}

	public (bool Found, bool NewlyUnlocked, EraCgViewEntry? Entry) UnlockCg(string cgId)
	{
		EnsureBackendInitialized();
		var res = _service!.CgGallery.UnlockCg(cgId);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public int UnlockAllCgs()
	{
		EnsureBackendInitialized();
		int unlocked = _service!.CgGallery.UnlockAll();
		PushExplorationSnapshotIfReady();
		return unlocked;
	}

	public (bool Found, bool IsFavorite) ToggleCgFavorite(string cgId)
	{
		EnsureBackendInitialized();
		var res = _service!.CgGallery.ToggleFavorite(cgId);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public (bool Shown, bool NewlyUnlocked, EraCgViewEntry? Entry) ShowEventCg(string cgId, string caption = "")
	{
		EnsureBackendInitialized();
		var res = _service!.CgGallery.ShowEventCg(cgId, caption);
		PushExplorationSnapshotIfReady();
		return res;
	}

	public bool HideEventCg()
	{
		EnsureBackendInitialized();
		bool hidden = _service!.CgGallery.HideEventCg();
		if (hidden)
			PushExplorationSnapshotIfReady();
		return hidden;
	}

	public void SetPlayerPortrait(string portraitId)
	{
		EnsureBackendInitialized();
		if (string.IsNullOrWhiteSpace(portraitId))
			return;
		string clean = portraitId.Trim();
		_userSettings.PlayerPortraitId = clean;
		_service!.SetPlayerPortrait(clean);
		SaveUserSettingsSafe();
		PushExplorationSnapshotIfReady();
	}

	public (bool Success, string Message, PlayerPortraitOption? Option) ImportCustomPlayerPortrait(string sourceFilePath, string? genderTag = null)
	{
		EnsureBackendInitialized();
		var res = _service!.PlayerPortraits.ImportCustomPortrait(sourceFilePath, genderTag);
		if (res.Success && res.Option is not null)
		{
			EgoPro.GodotBridge.UI.PlayerPortraitTextureLoader.ClearCache();
			SetPlayerPortrait(res.Option.Id);
		}
		return res;
	}

	public void notify_deck_catalog_updated()
	{
		EnsureBackendInitialized();
		EmitSignal(SignalName.SystemEventEmitted, "deck_catalog_updated", get_catalog_snapshot());
	}
}
