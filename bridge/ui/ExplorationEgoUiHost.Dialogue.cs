using EgoGui.Widgets;
using EgoPro.Backend;
using EgoPro.Backend.Scripting;
using Godot;

namespace EgoPro.GodotBridge.UI;

public partial class ExplorationEgoUiHost
{
	private void RestoreDialogueOrOpening()
	{
		if (_vnEngine?.SavedCheckpoint is { } saved)
			StartVnTheater(saved.EventName, instantFirstLine: true, checkpoint: saved);
		else if (_bridge?.GetTushanOnboardingStage() is "pending_intro" or "crisis_active")
			StartOpening();
	}

	private void StartOpening(bool preview = false)
	{
		string? key = _bridge?.Service?.RpgWorld.GetOpeningSceneKey();
		if (!string.IsNullOrWhiteSpace(key))
			StartVnTheater(key, instantFirstLine: preview, waitSynchronously: preview);
	}

	private void BindVnTheaterEngine(EraVnTheaterEngine engine)
	{
		if (ReferenceEquals(_vnEngine, engine) && _subscribedToVnEngine)
			return;
		if (_vnEngine is not null && _subscribedToVnEngine)
		{
			_vnEngine.StateChanged -= OnEraVnStateChanged;
			_vnEngine.StageCueEmitted -= OnEraVnStageCueEmitted;
			_vnEngine.SessionEnded -= OnEraVnSessionEnded;
		}
		_vnEngine = engine;
		_vnEngine.StateChanged += OnEraVnStateChanged;
		_vnEngine.StageCueEmitted += OnEraVnStageCueEmitted;
		_vnEngine.SessionEnded += OnEraVnSessionEnded;
		_subscribedToVnEngine = true;
	}

	private void DrainVnMainThreadQueue()
	{
		bool changed = false;
		while (_vnMainThreadQueue.TryDequeue(out Action? action))
		{
			action();
			changed = true;
		}
		if (changed)
			QueueRedraw();
	}

	private void OnEraVnStateChanged(EraVnLineState vnLine)
	{
		_vnMainThreadQueue.Enqueue(() => ApplyEraVnLineOnMainThread(vnLine));
	}

	private void OnEraVnStageCueEmitted(EraVnStageCue cue)
	{
		_vnMainThreadQueue.Enqueue(() => ApplyEraVnStageCueOnMainThread(cue));
	}

	private void OnEraVnSessionEnded()
	{
		_vnMainThreadQueue.Enqueue(HandleEraVnSessionEndedOnMainThread);
	}

	private void ApplyEraVnLineOnMainThread(EraVnLineState vnLine)
	{
		if (!_state.VnTheaterActive)
			return;

		// Track active VN stage cast strictly from speakers participating in this scene (never unrelated room bystanders!)
		RegisterVnStageSpeaker(vnLine.SpeakerKey, updateLastSpeaker: true);
		if (vnLine.ConcurrentLines is { Count: > 0 })
		{
			for (int i = 0; i < vnLine.ConcurrentLines.Count; i++)
				RegisterVnStageSpeaker(vnLine.ConcurrentLines[i].SpeakerKey, updateLastSpeaker: false);
		}

		EgoDialogueLine line = EgoVnDialogueHostBridge.ToEgoDialogueLine(vnLine, _state.VnLastLineId);
		_state.VnLastLineId = line.Id;
		bool instant = vnLine.IsChoicePromptUpdate || _vnInstantNextLine;
		_vnInstantNextLine = false;
		_state.VnDialogue.SetLine(line, instant: instant);

		if (_bridge is not null)
			_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
	}

	private void RegisterVnStageSpeaker(string? speakerKey, bool updateLastSpeaker)
	{
		if (string.IsNullOrWhiteSpace(speakerKey) ||
			string.Equals(speakerKey, "player", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(speakerKey, "narrator", StringComparison.OrdinalIgnoreCase) ||
			string.Equals(speakerKey, "system", StringComparison.OrdinalIgnoreCase))
		{
			return;
		}

		if (updateLastSpeaker)
			_state.VnLastSpeakerNpcId = speakerKey;

		if (!_state.VnStageCastIds.Any(id => string.Equals(id, speakerKey, StringComparison.OrdinalIgnoreCase)) &&
			_state.VnStageCastIds.Count < 4)
		{
			_state.VnStageCastIds.Add(speakerKey);
		}
	}

	private void ApplyEraVnStageCueOnMainThread(EraVnStageCue cue)
	{
		if (!_state.VnTheaterActive) return;
		switch (cue.Kind.ToLowerInvariant())
		{
			case "stage_cast":
				if (_bridge?.Service?.ResolveDialogueScene(cue.Value) is { Cast.Count: > 0 } scene)
				{
					_state.VnStageCastIds.Clear();
					_state.VnStageCastIds.AddRange(scene.Cast);
					_state.VnLastSpeakerNpcId = "";
				}
				break;
			case "bg":
				SetStageBackground(cue.Value);
				break;
			case "bgm":
				SetStageMusic(cue.Value);
				break;
			case "camera_zoom":
				_state.VnZoomTarget = double.IsFinite(cue.NumericArg) ? (float)Math.Clamp(cue.NumericArg, 1d, 1.65d) : 1f;
				break;
			case "show_cg" or "hide_cg":
				if (_bridge is not null) _state.ApplySnapshot(_bridge.GetExplorationSnapshot());
				break;
			case "toast" when !string.IsNullOrWhiteSpace(cue.Value):
				_state.ShowToast(cue.Value, 3.0f);
				break;
			case "sfx" or "se":
				EmitSfx(string.IsNullOrWhiteSpace(cue.Value) ? "button" : cue.Value);
				break;
		}
	}

	private void HandleEraVnSessionEndedOnMainThread()
	{
		if (!_state.VnTheaterActive)
			return;

		StopVnTheater(stopEngine: false);
		if (_bridge is not null)
			_state.ApplySnapshot(_bridge.GetExplorationSnapshot());
		if (_vnEngine?.TakeCompletedDuel() is { } launch)
		{
			_state.CloseAllOverlays();
			_state.PendingWagerLaunch = launch;
			SyncDuelInvitation();
			return;
		}
		_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.handle_era_vn_session_ended_on_main_thread"), 2.2f);
	}

	private void OnToggleVnTheater()
	{
		_state.ActionDockExpanded = false;
		if (_state.VnTheaterActive)
			StopVnTheater();
		else
			StartVnTheater("vn_theater");
		EmitSfx("button");
		QueueRedraw();
	}

	private void StartVnTheater(
		string eventName = "vn_theater",
		bool instantFirstLine = false,
		bool waitSynchronously = false,
		EraVnCheckpoint? checkpoint = null)
	{
		if (_vnEngine is null && _bridge?.Service is { } svc)
			BindVnTheaterEngine(svc.VnTheater);

		if (_vnEngine is null)
		{
			_state.ShowToast(ViewText.Get("ui.hosts.exploration_ego_ui.start_vn_theater"), 2.4f);
			return;
		}

		var service = _bridge!.Service!;
		var scene = checkpoint is null
			? service.ResolveDialogueScene(eventName, waitSynchronously ? null : _state.Snapshot?.FocusedTarget)
			: service.ResolveSavedDialogueScene(checkpoint.EventName, checkpoint.ScriptKey);
		string effectiveEvent = checkpoint?.EventName ?? scene.Entry;
		string? path = service.ResolveVnTheaterScriptPath(checkpoint?.ScriptKey ?? scene.Script, checkpoint is not null);
		if (path is null)
		{
			_state.ShowToast(ViewText.Get("vn.script_missing"), 3.5f);
			return;
		}
		_vnMainThreadQueue.Clear();
		_state.VnTheaterActive = true;
		_state.VnLastLineId = "";
		_state.VnActiveEventKey = effectiveEvent;
		_state.VnLastSpeakerNpcId = "";
		_state.VnStageCastIds.Clear();
		_state.VnStageCastIds.AddRange(scene.Cast);
		if (scene.Cast.Count == 1) _state.VnLastSpeakerNpcId = scene.Cast[0];
		_state.ClearPendingGalKojoBeats();
		_state.ShowBacklogHistory = false;
		_state.VnDialogue.UiHidden = false;
		_state.VnDialogue.NvlPageLines.Clear();
		_vnInstantNextLine = instantFirstLine;

		Task<EraVnLineState?> startTask = checkpoint is null
			? _vnEngine.StartEventAsync(path, effectiveEvent)
			: service.ResumeDialogueOrOpeningAsync(checkpoint);
		if (waitSynchronously)
		{
			try
			{
				startTask.Wait(TimeSpan.FromSeconds(5));
			}
			catch
			{
				// Handled below via LastError / DrainVnMainThreadQueue
			}
			DrainVnMainThreadQueue();
			if (!_vnEngine.IsActive && _state.VnDialogue.CurrentLine is null)
			{
				string err = _vnEngine.LastError;
				HandleEraVnSessionEndedOnMainThread();
				if (!string.IsNullOrWhiteSpace(err))
					_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.start_vn_theater.2", ("err", err)), 3.5f);
			}
			return;
		}

		_ = startTask.ContinueWith(t =>
		{
			if (t.IsFaulted || (t.IsCompletedSuccessfully && t.Result is null))
			{
				string err = t.Exception?.GetBaseException().Message ?? _vnEngine.LastError;
				_vnMainThreadQueue.Enqueue(() =>
				{
					if (_state.VnTheaterActive && !_vnEngine.IsActive)
					{
						HandleEraVnSessionEndedOnMainThread();
						if (!string.IsNullOrWhiteSpace(err))
							_state.ShowToast(ViewText.Format("ui.hosts.exploration_ego_ui.start_vn_theater.2", ("err", err)), 3.5f);
					}
				});
			}
		}, TaskScheduler.Default);
	}

	private void AdvanceVnTheaterOnceForPreview()
	{
		if (_vnEngine is null || !_vnEngine.IsActive)
			return;
		try
		{
			_vnInstantNextLine = true;
			_vnEngine.AdvanceAsync().Wait(TimeSpan.FromSeconds(3));
			DrainVnMainThreadQueue();
			_state.VnDialogue.SkipTyping();
		}
		catch
		{
			// Preview helper best-effort
		}
	}

	private void AdvanceVnTheaterToChoicesForPreview()
	{
		if (_vnEngine is null || !_vnEngine.IsActive)
			return;
		for (int guard = 0; guard < 6 && _vnEngine.IsActive; guard++)
		{
			if (_vnEngine.CurrentLine is { Choices.Count: > 0 })
				break;
			AdvanceVnTheaterOnceForPreview();
		}
		DrainVnMainThreadQueue();
		_state.VnDialogue.SkipTyping();
	}

	private void StopVnTheater(bool stopEngine = true)
	{
		if (stopEngine)
			_vnEngine?.Stop();

		ResetStagePresentation();
		_state.VnTheaterActive = false;
		_state.VnLastLineId = "";
		_state.VnActiveEventKey = "";
		_state.VnLastSpeakerNpcId = "";
		_state.VnStageCastIds.Clear();
		_vnInstantNextLine = false;
		_bridge?.HideEventCg();
		if (_state.VnDialogue.BalloonStyle == EgoDialogueBalloonStyle.NvlFullscreen)
			_state.VnDialogue.BalloonStyle = EgoDialogueBalloonStyle.GalgameClassic;
		if (_state.Snapshot is not null)
			_state.SyncLatestNarrativeToVn(_state.Snapshot, forceInstant: true);
	}

	private void OnVnDialogueAdvanceRequested(string nextId)
	{
		if (!_state.VnTheaterActive || _vnEngine is null || !_vnEngine.IsActive)
		{
			if (_state.GalDialogueVisible)
			{
				if (_state.TryAdvancePendingGalKojoBeat())
				{
					EmitSfx("button");
					QueueRedraw();
					return;
				}
				_state.GalDialogueVisible = false;
				EmitSfx("button");
				QueueRedraw();
			}
			return;
		}

		EmitSfx("button");
		_ = _vnEngine.AdvanceAsync();
	}

	private void OnVnResponseSelected(EgoDialogueResponse response)
	{
		if (!_state.VnTheaterActive || _vnEngine is null || !_vnEngine.IsActive)
			return;

		EmitSfx("button");
		_ = _vnEngine.SelectChoiceAsync(response.Id);
	}
}
