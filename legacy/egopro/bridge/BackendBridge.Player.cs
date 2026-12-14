using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public void dispatch_system_command(string action, Godot.Collections.Dictionary args)
	{
		switch (action)
		{
			case "start_duel":
				start_duel(args);
				break;
			case "surrender":
				surrender_duel();
				break;
			case "stop_duel":
				stop_duel();
				break;
			case "auto_step":
				auto_step_duel();
				break;
			case "set_chain_mode":
				set_chain_mode(ReadString(args, "mode", "auto"));
				break;
		}
	}

	public void set_player_gender(string genderKey)
	{
		EnsureBackendInitialized();
		EraGender parsed = EraGenderRules.Parse(genderKey, EraGenderRules.DefaultPlayerGender);
		_service!.SetPlayerProfile(_service.PlayerProfile.Name, parsed);
		_userSettings.PlayerGender = parsed.ToKey();
		SaveUserSettingsSafe();
	}

	public void set_turn_timer_seconds(int seconds)
	{
		EnsureBackendInitialized();
		int clamped = Math.Clamp(seconds, 0, 3600);
		_service!.SetTurnTimerSeconds(clamped);
		_userSettings.TurnTimerSeconds = clamped;
		SaveUserSettingsSafe();
	}

	public void set_duel_mode(string mode)
	{
		EnsureBackendInitialized();
		string norm = (mode ?? "").Trim().ToLowerInvariant();
		bool isTag = norm is "tag_2v2" or "2v2" or "tag";
		bool isMatch = !isTag && norm is "match_bo3" or "match" or "bo3";
		if (isMatch)
		{
			_service!.SetMatchMode(true);
			_userSettings.DuelMode = "match_bo3";
		}
		else
		{
			_service!.SetMatchMode(false);
			_service!.SetDuelMode(isTag);
			_userSettings.DuelMode = isTag ? "tag_2v2" : "single_1v1";
		}
		SaveUserSettingsSafe();
	}

	public void set_developer_mode(bool enabled)
	{
		EnsureBackendInitialized();
		_userSettings.DeveloperMode = enabled;
		_service!.SetDeveloperMode(enabled);
		_userSettings.OcgEngine = _service.OcgEngine;
		SaveUserSettingsSafe();
	}

	public bool get_developer_mode()
	{
		EnsureBackendInitialized();
		return _userSettings.DeveloperMode;
	}

	public void set_ocg_engine(string engine)
	{
		EnsureBackendInitialized();
		_service!.SetOcgEngine(engine, requireDeveloperMode: true);
		_userSettings.OcgEngine = _service.OcgEngine;
		SaveUserSettingsSafe();
	}

	public string get_ocg_engine()
	{
		EnsureBackendInitialized();
		return _service!.OcgEngine;
	}

	public string get_ocg_engine_label(string engine) =>
		EgoPro.GodotBridge.UI.DuelEngineOptions.Label(engine);

	public void set_avatar_path(string slot, string filePath)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeAvatarSlot(slot);
		string clean = string.IsNullOrWhiteSpace(filePath) ? "" : filePath.Trim();
		if (clean.Length > 0 && !System.IO.File.Exists(clean))
			return;

		// Android 沙箱持久化：将外部选择的头像拷贝至应用专属 avatars/ 目录，避免系统重启后临时 URI 权限失效
		if (clean.Length > 0 && _workspace is not null &&
			(OS.HasFeature("android") || string.Equals(OS.GetName(), "Android", StringComparison.OrdinalIgnoreCase)))
		{
			try
			{
				string avatarsDir = System.IO.Path.Combine(_workspace.GameRoot, "avatars");
				System.IO.Directory.CreateDirectory(avatarsDir);
				string ext = System.IO.Path.GetExtension(clean);
				if (string.IsNullOrWhiteSpace(ext)) ext = ".png";
				string dst = System.IO.Path.Combine(avatarsDir, norm + ext);
				if (!string.Equals(System.IO.Path.GetFullPath(clean), System.IO.Path.GetFullPath(dst), StringComparison.OrdinalIgnoreCase))
					System.IO.File.Copy(clean, dst, overwrite: true);
				clean = dst;
			}
			catch { }
		}

		_service!.SetAvatarPath(norm, clean, emitEvent: true);
		AssignUserAvatarPath(norm, clean);
		SaveUserSettingsSafe();
	}

	public void clear_avatar_path(string slot)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeAvatarSlot(slot);
		_service!.SetAvatarPath(norm, "", emitEvent: true);
		AssignUserAvatarPath(norm, "");
		SaveUserSettingsSafe();
	}

	public void pick_avatar_file_async(string slot)
	{
		EnsureBackendInitialized();
		string norm = DuelBackendService.NormalizeAvatarSlot(slot);
		string existing = _service!.GetAvatarPath(norm);
		string startDir = !string.IsNullOrWhiteSpace(existing) && System.IO.File.Exists(existing)
			? (System.IO.Path.GetDirectoryName(existing) ?? _workspace!.GameRoot)
			: _workspace!.GameRoot;

		string slotLabel = norm switch
		{
			"partner" => "搭档头像",
			"opp1" => "对手1头像",
			"opp2" => "对手2头像",
			_ => "决斗者头像",
		};
		string[] filters = ["*.png,*.jpg,*.jpeg,*.webp ; 头像图片 (*.png, *.jpg, *.webp)"];
		if (DisplayServer.HasFeature(DisplayServer.Feature.NativeDialogFile))
		{
			DisplayServer.FileDialogShow(
				$"选择自定义{slotLabel}（支持 PNG / JPG / WEBP）",
				startDir,
				"",
				false,
				DisplayServer.FileDialogMode.OpenFile,
				filters,
				Callable.From<bool, string[], int>((status, selectedPaths, _) =>
				{
					if (!status || selectedPaths.Length == 0 || string.IsNullOrWhiteSpace(selectedPaths[0]))
						return;
					CallDeferred(MethodName.OnPickedAvatarFile, norm, selectedPaths[0]);
				}));
			return;
		}

		ShowFallbackFileDialog(
			$"选择自定义{slotLabel}",
			startDir,
			FileDialog.FileModeEnum.OpenFile,
			filters,
			path => OnPickedAvatarFile(norm, path));
	}

	private void OnPickedAvatarFile(string slot, string filePath) => set_avatar_path(slot, filePath);

	private void AssignUserAvatarPath(string normSlot, string path)
	{
		switch (normSlot)
		{
			case "partner": _userSettings.PartnerAvatarPath = path; break;
			case "opp1": _userSettings.Opponent1AvatarPath = path; break;
			case "opp2": _userSettings.Opponent2AvatarPath = path; break;
			default: _userSettings.PlayerAvatarPath = path; break;
		}
	}
}
