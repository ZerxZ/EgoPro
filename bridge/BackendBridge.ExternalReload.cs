using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	private Godot.Collections.Dictionary BuildExternalMountEventPayload(string message, bool restartDuel = false)
	{
		DuelBackendService svc = _service!;
		return new Godot.Collections.Dictionary
		{
			["success"] = true,
			["has_external_data"] = svc.Mount.HasExternalData,
			["mounted_root"] = svc.Mount.MountedRoot ?? "",
			["external_client_kind"] = svc.Mount.DetectedClientKind,
			["external_load_warning"] = svc.ExternalLoadWarning,
			["total_card_count"] = svc.NamedCards.GetAllCards().Count,
			["card_back_path"] = svc.Mount.CardBackPath ?? "",
			["restart_duel"] = restartDuel,
			["message"] = message,
		};
	}

	private static void DisposeServiceInBackground(DuelBackendService? oldSvc)
	{
		if (oldSvc is null)
			return;

		_ = Task.Run(async () =>
		{
			try { await oldSvc.DisposeAsync().ConfigureAwait(false); }
			catch { }
		});
	}

	private bool StartAsyncExternalRebuild(
		string loadingMessage,
		Func<DuelBackendService, (bool Ok, string Message, bool RestartDuel)> onBuilt)
	{
		return StartAsyncExternalRebuild(
			loadingMessage,
			preBuildAction: null,
			onBuilt: (svc, _) => onBuilt(svc),
			enableAutoDetectAfterPreBuild: false);
	}

	private bool StartAsyncExternalRebuild(
		string loadingMessage,
		Func<(bool Ok, string Message)>? preBuildAction,
		Func<DuelBackendService, string, (bool Ok, string Message, bool RestartDuel)> onBuilt,
		bool enableAutoDetectAfterPreBuild)
	{
		if (_workspace is null || _exitingTree)
			return false;
		if (Interlocked.CompareExchange(ref _externalReloadInFlight, 1, 0) != 0)
			return false;

		EgoProWorkspaceLocator ws = _workspace;
		LauncherUserSettings settingsSnapshot = CloneUserSettings(_userSettings);

		EmitSignal(SignalName.SystemEventEmitted, "external_data_loading", new Godot.Collections.Dictionary
		{
			["message"] = loadingMessage,
		});

		_ = Task.Run(() =>
		{
			try
			{
				string preMsg = "";
				if (preBuildAction is not null)
				{
					(bool preOk, string msg) = preBuildAction();
					if (!preOk)
					{
						Callable.From(() =>
						{
							Interlocked.Exchange(ref _externalReloadInFlight, 0);
							if (_exitingTree) return;
							EmitSignal(SignalName.SystemEventEmitted, "external_data_error", new Godot.Collections.Dictionary
							{
								["success"] = false,
								["message"] = msg,
							});
						}).CallDeferred();
						return;
					}
					preMsg = msg;
					if (enableAutoDetectAfterPreBuild)
						settingsSnapshot.DisableAutoDetectExternalData = false;
				}

				DuelBackendService newSvc = CreateConfiguredServiceForWorkspace(ws, settingsSnapshot, skipExternalMount: false);

				Callable.From(() =>
				{
					try
					{
						if (_exitingTree)
						{
							DisposeServiceInBackground(newSvc);
							return;
						}

						if (enableAutoDetectAfterPreBuild)
						{
							_userSettings.DisableAutoDetectExternalData = false;
							SaveUserSettingsSafe();
						}

						DuelBackendService? oldSvc = _service;
						_service = newSvc;
						DisposeServiceInBackground(oldSvc);

						(bool ok, string finalMsg, bool restartDuel) = onBuilt(newSvc, preMsg);
						if (ok)
						{
							Godot.Collections.Dictionary payload = BuildExternalMountEventPayload(finalMsg, restartDuel);
							EmitSignal(SignalName.SystemEventEmitted, "external_data_changed", payload);
						}
						else
						{
							EmitSignal(SignalName.SystemEventEmitted, "external_data_error", new Godot.Collections.Dictionary
							{
								["success"] = false,
								["message"] = finalMsg,
							});
						}
					}
					finally
					{
						Interlocked.Exchange(ref _externalReloadInFlight, 0);
					}
				}).CallDeferred();
			}
			catch (Exception ex)
			{
				string errMsg = $"加载外部素材异常：{ex.GetBaseException().Message}";
				Callable.From(() =>
				{
					Interlocked.Exchange(ref _externalReloadInFlight, 0);
					if (_exitingTree) return;
					EmitSignal(SignalName.SystemEventEmitted, "external_data_error", new Godot.Collections.Dictionary
					{
						["success"] = false,
						["message"] = errMsg,
					});
				}).CallDeferred();
			}
		});

		return true;
	}

	private void ScheduleAndroidDeferredAutoMount(EgoProWorkspaceLocator ws)
	{
		if (_androidDeferredMountScheduled || _exitingTree)
			return;
		// Android 尚未授予所有文件访问权限时，不要在启动期抢跑扫描共享存储目录，避免与权限弹窗/设置页竞态
		if (IsAndroidPlatform() && !HasAndroidAllFilesAccess())
			return;
		_androidDeferredMountScheduled = true;

		LauncherUserSettings settingsSnapshot = CloneUserSettings(_userSettings);
		if (settingsSnapshot.DisableAutoDetectExternalData &&
			string.IsNullOrWhiteSpace(settingsSnapshot.ExternalDataRoot) &&
			settingsSnapshot.ExternalDataSources.Count == 0)
			return;

		_ = Task.Run(() =>
		{
			try
			{
				(string? explicitExt, bool allowAutoDetect, string? extraExpDir, List<ByodExternalSourceEntry> explicitSources) =
					ResolveExternalMountInputs(ws, settingsSnapshot);
				if (!ExternalDataMount.HasReadableExternalCandidate(explicitExt, allowAutoDetect, extraExpDir, explicitSources))
					return;

				if (Interlocked.CompareExchange(ref _externalReloadInFlight, 1, 0) != 0)
					return;

				try
				{
					Callable.From(() =>
					{
						if (_exitingTree) return;
						EmitSignal(SignalName.SystemEventEmitted, "external_data_loading", new Godot.Collections.Dictionary
						{
							["message"] = "检测到本机 YGOMobile / 外部卡库，正在后台加载卡库与卡图...",
						});
					}).CallDeferred();

					DuelBackendService newSvc = CreateConfiguredServiceForWorkspace(ws, settingsSnapshot, skipExternalMount: false);

					Callable.From(() =>
					{
						try
						{
							if (_exitingTree)
							{
								DisposeServiceInBackground(newSvc);
								return;
							}

							if (!newSvc.Mount.HasExternalData)
							{
								DisposeServiceInBackground(newSvc);
								return;
							}

							DuelBackendService? oldSvc = _service;
							_service = newSvc;
							DisposeServiceInBackground(oldSvc);

							string warnSuffix = string.IsNullOrWhiteSpace(newSvc.ExternalLoadWarning) ? "" : $"（{newSvc.ExternalLoadWarning}）";
							string okMsg = $"已自动挂载 {newSvc.Mount.DetectedClientKind}（{newSvc.NamedCards.GetAllCards().Count} 张卡 · 卡图包 {newSvc.Mount.ArchiveArtEntryCount} 张）{warnSuffix}";
							Godot.Collections.Dictionary payload = BuildExternalMountEventPayload(okMsg, restartDuel: true);
							EmitSignal(SignalName.SystemEventEmitted, "external_data_changed", payload);
						}
						finally
						{
							Interlocked.Exchange(ref _externalReloadInFlight, 0);
						}
					}).CallDeferred();
				}
				catch
				{
					Interlocked.Exchange(ref _externalReloadInFlight, 0);
				}
			}
			catch
			{
			}
		});
	}
}
