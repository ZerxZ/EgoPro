using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
using Godot;

public partial class BackendBridge
{
	public void trigger_era_talk(string eventName = "duel_talk")
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;
		string ev = string.IsNullOrWhiteSpace(eventName) ? "duel_talk" : eventName;
		_ = Task.Run(async () =>
		{
			try
			{
				await svc.TriggerInteractiveVnAsync(ev).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] TriggerInteractiveVn failed: {ex}");
			}
		});
	}

	public void trigger_era_story_preview(string eventName, int selfLp = 8000, int turn = 1)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;
		string ev = string.IsNullOrWhiteSpace(eventName) ? "duel_talk" : eventName.Trim();
		var simCtx = new DuelEraContext(
			Turn: Math.Max(1, turn),
			SelfLp: Math.Clamp(selfLp, 100, 99999),
			OppLp: 6800,
			Phase: "Main1",
			HandCount: 5,
			TalkCount: 1);

		_ = Task.Run(async () =>
		{
			try
			{
				bool played = await svc.TriggerInteractiveVnWithContextAsync(ev, simCtx).ConfigureAwait(false);
				if (!played)
				{
					Callable.From(() =>
					{
						if (_exitingTree) return;
						EmitSignal(SignalName.SystemEventEmitted, "story_playtest_empty", new Godot.Collections.Dictionary
						{
							["event"] = ev,
							["message"] = $"未在已加载的 EraScript 中找到可播放的 @EVENT(\"{ev}\") 事件（请先保存剧本并确认无语法错误）。",
						});
					}).CallDeferred();
				}
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] trigger_era_story_preview failed: {ex}");
				Callable.From(() =>
				{
					if (_exitingTree) return;
					EmitSignal(SignalName.SystemEventEmitted, "story_playtest_empty", new Godot.Collections.Dictionary
					{
						["event"] = ev,
						["message"] = $"剧情试玩执行异常：{ex.GetBaseException().Message}",
					});
				}).CallDeferred();
			}
		});
	}

	public void advance_era_vn()
	{
		_service?.AdvanceEraVn();
	}

	public void submit_era_vn_choice(string choiceId)
	{
		_service?.SubmitEraVnChoice(choiceId);
	}

	public void skip_era_vn()
	{
		_service?.SkipEraVn();
	}
}
