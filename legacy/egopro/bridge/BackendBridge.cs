using EgoPro.Backend;
using EgoPro.Backend.AlterSphere;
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
	private EgoPro.GodotBridge.Spine.GodotSpineAssetService? _spineService;
	private EgoProWorkspaceLocator? _workspace;
	private LauncherUserSettings _userSettings = new();
	private YGOProSharp.Core.YdkDeckData? _stagedSolitaireDeck;
	private readonly HashSet<string> _mountedPckPaths = new(StringComparer.OrdinalIgnoreCase);
	private int _lastAckSeqId;
	private int _externalReloadInFlight;
	private bool _androidDeferredMountScheduled;
	private bool _androidStartupPermissionPromptedThisSession;
	private volatile bool _exitingTree;

	public DuelBackendService? Service
	{
		get
		{
			EnsureBackendInitialized();
			return _service;
		}
	}

	public EgoProWorkspaceLocator? Workspace
	{
		get
		{
			EnsureBackendInitialized();
			return _workspace;
		}
	}

	public LauncherUserSettings UserSettings
	{
		get
		{
			EnsureBackendInitialized();
			return _userSettings;
		}
	}

	public EgoPro.GodotBridge.Spine.GodotSpineAssetService? SpineService
	{
		get
		{
			EnsureBackendInitialized();
			if (_spineService is null && _service is not null)
				_spineService = new EgoPro.GodotBridge.Spine.GodotSpineAssetService(_service.Mount.SpineCatalog, IsAndroidPlatform());
			return _spineService;
		}
	}

	public IReadOnlyCollection<string> MountedPackages => _mountedPckPaths;

	public override void _Ready()
	{
		EnsureBackendInitialized();
	}

	public override void _Process(double delta)
	{
		_spineService?.PumpMainThreadUploads(IsAndroidPlatform() ? 1 : 2);

		if (_service is null)
			return;

		SyncUiContent();
		CheckDuelProgress(delta);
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
					if (ev.EventType == "project_hot_reloaded" && _workspace is not null)
					{
						MountWorkspacePackages(_workspace);
						_service.Mount.ScanAdditionalSpineRoot(_workspace.GameRoot);
						ExplorationSnapshotChanged?.Invoke(_service.RpgWorld.GetExplorationSnapshot());
						AlterSphereSnapshotChanged?.Invoke(_service.AlterSphere.GetSnapshot());
					}
					EmitSignal(SignalName.SystemEventEmitted, ev.EventType, gdPayload);
					break;
			}
		}
	}

	public override void _Notification(int what)
	{
		base._Notification(what);
		if (what == (int)NotificationApplicationResumed || what == (int)NotificationApplicationFocusIn)
		{
			if (IsAndroidPlatform() && HasAndroidAllFilesAccess())
				TryPromoteAndroidWorkspaceToPublicRoot();
		}
	}

	public override void _ExitTree()
	{
		_exitingTree = true;
		EgoPro.GodotBridge.UI.ViewText.Clear(_uiContent);
		EgoPro.GodotBridge.UI.EgoProThemes.PersistThemeCallback = null;
		EgoPro.GodotBridge.UI.EgoProThemes.PersistReducedMotionCallback = null;
		_spineService?.Dispose();
		_spineService = null;
		DuelBackendService? svc = _service;
		_service = null;
		if (svc is not null)
		{
			try { svc.Dispose(); } catch { }
		}
	}
}
