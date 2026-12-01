using EgoPro.Backend;
using Godot;

/// <summary>
/// Layer 2: Godot C# 极薄桥接单例（Autoload: <c>BackendBridge</c>）。
/// 严格仅负责主线程事件队列派发（<c>_Process</c>）与 GDScript 命令异步转发，不含任何 OCG/Era 业务计算。
/// </summary>
public partial class BackendBridge : Node
{
	[Signal]
	public delegate void EraViewUpdatedEventHandler(string eventType, Godot.Collections.Dictionary payload);

	[Signal]
	public delegate void DuelPresentationEmittedEventHandler(int seqId, string eventType, Godot.Collections.Dictionary payload);

	[Signal]
	public delegate void DuelPromptRequestedEventHandler(int promptId, string promptType, Godot.Collections.Dictionary payload);

	[Signal]
	public delegate void SystemEventEmittedEventHandler(string eventType, Godot.Collections.Dictionary payload);

	private DuelBackendService? _service;
	private int _lastAckSeqId;

	public override void _Ready()
	{
		EnsureBackendInitialized();
	}

	public override void _Process(double delta)
	{
		if (_service is null)
			return;

		// 每帧按上限在主线程安全消费后台队列，防止高并发连锁阻塞渲染帧
		const int maxPerFrame = 32;
		for (int i = 0; i < maxPerFrame && _service.TryDequeueEvent(out BackendOutboundEvent? ev); i++)
		{
			if (ev is null)
				continue;

			Godot.Collections.Dictionary gdPayload = ToGodotDict(ev.Payload);
			switch (ev.Channel)
			{
				case BackendEventChannel.EraView:
					EmitSignal(SignalName.EraViewUpdated, ev.EventType, gdPayload);
					break;
				case BackendEventChannel.DuelPresentation:
					EmitSignal(SignalName.DuelPresentationEmitted, ev.Id, ev.EventType, gdPayload);
					break;
				case BackendEventChannel.DuelPrompt:
					EmitSignal(SignalName.DuelPromptRequested, ev.Id, ev.EventType, gdPayload);
					break;
				case BackendEventChannel.System:
					EmitSignal(SignalName.SystemEventEmitted, ev.EventType, gdPayload);
					break;
			}
		}
	}

	public override void _ExitTree()
	{
		DuelBackendService? svc = _service;
		_service = null;
		svc?.Dispose();
	}

	// ---------------- GDScript 面向接口（统一 snake_case 契约） ----------------

	public Godot.Collections.Dictionary get_catalog_snapshot()
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.GetCatalogSnapshot());
	}

	public Godot.Collections.Dictionary get_card_detail(int code)
	{
		EnsureBackendInitialized();
		return ToGodotDict(_service!.GetCardDetail(code));
	}

	public void start_duel(Godot.Collections.Dictionary options)
	{
		EnsureBackendInitialized();
		DuelBackendService svc = _service!;

		string playerName = ReadString(options, "player_name", "Player");
		string playerDeckId = ReadString(options, "player_deck_id", "");
		string botDeckId = ReadString(options, "bot_deck_id", "");
		string opponentName = ReadString(options, "opponent_name", "雷欧 (WindBot)");
		string chainMode = ReadString(options, "chain_mode", "auto");
		bool spectate = ReadBool(options, "spectate", false);

		var req = new StartDuelRequest(
			PlayerName: playerName,
			PlayerDeckId: string.IsNullOrWhiteSpace(playerDeckId) ? null : playerDeckId,
			BotDeckId: string.IsNullOrWhiteSpace(botDeckId) ? null : botDeckId,
			OpponentName: opponentName,
			ChainMode: chainMode,
			AiVsAiSpectate: spectate);

		_ = Task.Run(async () =>
		{
			try
			{
				await svc.StartDuelAsync(req).ConfigureAwait(false);
			}
			catch (Exception ex)
			{
				GD.PushError($"[BackendBridge] Failed to start duel: {ex}");
			}
		});
	}

	public void submit_duel_response(int promptId, Godot.Collections.Dictionary response)
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		int? actionIndex = null;
		if (response.ContainsKey("action_index"))
		{
			Variant v = response["action_index"];
			if (v.VariantType != Variant.Type.Nil)
				actionIndex = v.AsInt32();
		}

		List<int>? multiIndices = null;
		if (response.ContainsKey("indices") && response["indices"].VariantType == Variant.Type.Array)
		{
			Godot.Collections.Array arr = response["indices"].AsGodotArray();
			multiIndices = new List<int>(arr.Count);
			foreach (Variant item in arr)
				multiIndices.Add(item.AsInt32());
		}

		_ = Task.Run(async () =>
		{
			await svc.SubmitPromptResponseAsync(promptId, actionIndex, multiIndices).ConfigureAwait(false);
		});
	}

	public void auto_step_duel()
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () => await svc.AutoStepCurrentPromptAsync().ConfigureAwait(false));
	}

	public void set_chain_mode(string mode)
	{
		_service?.SetChainMode(mode);
	}

	public void surrender_duel()
	{
		_service?.Surrender();
	}

	public void stop_duel()
	{
		if (_service is null)
			return;

		DuelBackendService svc = _service;
		_ = Task.Run(async () => await svc.StopDuelAsync().ConfigureAwait(false));
	}

	public void ack_duel_presentation(int seqId)
	{
		if (seqId > _lastAckSeqId)
			_lastAckSeqId = seqId;
	}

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

	private void EnsureBackendInitialized()
	{
		if (_service is not null)
			return;

		string kojoGlobalPath = ProjectSettings.GlobalizePath("res://content/kojo/aria/duel_cutin.erk");
		_service = new DuelBackendService(explicitExternalRoot: null, kojoFilePath: kojoGlobalPath, locale: "zh-CN");
	}

	private static string ReadString(Godot.Collections.Dictionary dict, string key, string fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsString();
	}

	private static bool ReadBool(Godot.Collections.Dictionary dict, string key, bool fallback)
	{
		if (!dict.ContainsKey(key))
			return fallback;
		Variant v = dict[key];
		return v.VariantType == Variant.Type.Nil ? fallback : v.AsBool();
	}

	private static Godot.Collections.Dictionary ToGodotDict(IReadOnlyDictionary<string, object?> src)
	{
		var dst = new Godot.Collections.Dictionary();
		foreach (KeyValuePair<string, object?> kv in src)
			dst[kv.Key] = ToVariant(kv.Value);
		return dst;
	}

	private static Variant ToVariant(object? value)
	{
		return value switch
		{
			null => default,
			bool b => b,
			int i => i,
			long l => l,
			float f => f,
			double d => d,
			string s => s,
			IReadOnlyDictionary<string, object?> dict => ToGodotDict(dict),
			System.Collections.IEnumerable seq => ToGodotArray(seq),
			_ => value.ToString() ?? string.Empty,
		};
	}

	private static Godot.Collections.Array ToGodotArray(System.Collections.IEnumerable seq)
	{
		var arr = new Godot.Collections.Array();
		foreach (object? item in seq)
			arr.Add(ToVariant(item));
		return arr;
	}
}
