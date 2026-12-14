using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	private static string NormalizeSummonCutinMode(string? mode) => (mode ?? "ace").Trim().ToLowerInvariant() switch
	{
		"all" => "all",
		"off" => "off",
		_ => "ace",
	};

	public void set_summon_cutin_mode(string mode)
	{
		EnsureBackendInitialized();
		_userSettings.SummonCutinMode = NormalizeSummonCutinMode(mode);
		SaveUserSettingsSafe();
	}

	public void set_smart_auto_select(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.SmartAutoSelect = enabled;
		SaveUserSettingsSafe();
	}

	public void set_auto_place_zone(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.AutoPlaceZone = enabled;
		SaveUserSettingsSafe();
	}

	public void set_ui_font_scale(float scale)
	{
		EnsureBackendInitialized();
		_userSettings.UiFontScale = scale <= 0.05f ? 0f : Math.Clamp(scale, 0.85f, EgoPro.GodotBridge.UI.EgoGuiCanvasHost.MaxAccessibleFontScale);
		SaveUserSettingsSafe();
	}

	public string get_ui_theme()
	{
		EnsureBackendInitialized();
		return EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(_userSettings.UiTheme);
	}

	public void set_ui_theme(string themeId)
	{
		EnsureBackendInitialized();
		string norm = EgoPro.GodotBridge.UI.EgoProThemes.NormalizeId(themeId);
		bool wasDifferent = !string.Equals(EgoPro.GodotBridge.UI.EgoProThemes.ActiveId, norm, StringComparison.OrdinalIgnoreCase);
		_userSettings.UiTheme = norm;
		EgoPro.GodotBridge.UI.EgoProThemes.SetActive(norm, showToast: wasDifferent, persist: false);
		SaveUserSettingsSafe();
	}

	public void set_confirm_hold_pause(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.ConfirmHoldPause = enabled;
		SaveUserSettingsSafe();
	}

	public bool get_reduced_motion()
	{
		EnsureBackendInitialized();
		return _userSettings.ReducedMotion;
	}

	public void set_reduced_motion(bool enabled)
	{
		EnsureBackendInitialized();
		bool wasDifferent = _userSettings.ReducedMotion != enabled;
		_userSettings.ReducedMotion = enabled;
		EgoPro.GodotBridge.UI.EgoProThemes.SetReducedMotion(enabled, showToast: wasDifferent, persist: false);
		SaveUserSettingsSafe();
	}

	public bool get_onboarding_completed()
	{
		EnsureBackendInitialized();
		return _userSettings.OnboardingCompleted;
	}

	public void set_onboarding_completed(bool completed)
	{
		EnsureBackendInitialized();
		if (_userSettings.OnboardingCompleted == completed)
			return;
		_userSettings.OnboardingCompleted = completed;
		SaveUserSettingsSafe();
	}
}
