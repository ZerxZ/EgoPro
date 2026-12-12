using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	private static LauncherUserSettings CloneUserSettings(LauncherUserSettings src) => new()
	{
		ExternalDataRoot = src.ExternalDataRoot,
		ExternalDataSources = src.GetNormalizedExternalSources().Select(static s => s.Clone()).ToList(),
		DisableAutoDetectExternalData = src.DisableAutoDetectExternalData,
		DeveloperMode = src.DeveloperMode,
		AndroidStoragePermissionPrompted = src.AndroidStoragePermissionPrompted,
		Locale = src.Locale,
		PlayerName = src.PlayerName,
		PlayerGender = src.PlayerGender,
		PlayerPortraitId = src.PlayerPortraitId,
		TurnTimerSeconds = src.TurnTimerSeconds,
		DuelMode = src.DuelMode,
		OcgEngine = src.OcgEngine,
		PlayerAvatarPath = src.PlayerAvatarPath,
		PartnerAvatarPath = src.PartnerAvatarPath,
		Opponent1AvatarPath = src.Opponent1AvatarPath,
		Opponent2AvatarPath = src.Opponent2AvatarPath,
		SummonCutinMode = src.SummonCutinMode,
		SmartAutoSelect = src.SmartAutoSelect,
		AutoPlaceZone = src.AutoPlaceZone,
		UiFontScale = src.UiFontScale,
		UiTheme = src.UiTheme,
		LowEffectsMode = src.LowEffectsMode,
		ReducedMotion = src.ReducedMotion,
		OnboardingCompleted = src.OnboardingCompleted,
		ConfirmHoldPause = src.ConfirmHoldPause,
		SelectedPlayerDeckId = src.SelectedPlayerDeckId,
		SelectedBotDeckId = src.SelectedBotDeckId,
		SelectedPartnerDeckId = src.SelectedPartnerDeckId,
		SelectedOpp2DeckId = src.SelectedOpp2DeckId,
		ActiveBanlistId = src.ActiveBanlistId,
	};

	internal void SaveLobbyPortraits(string[] ids)
	{
		_userSettings.LobbyPortraits = ids;
		SaveUserSettingsSafe();
	}

	private void SaveUserSettingsSafe()
	{
		if (_workspace is null)
			return;
		try { _userSettings.Save(_workspace.SavesRoot); }
		catch { }
	}
}
