using YGOProSharp.AgentBridge;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
	public async Task StopDuelAsync(string expectedSessionId = "")
	{
		Task enter;
		lock (_sessionLifetime)
		{
			if (_disposed) return;
			enter = _sessionGate.WaitAsync();
		}
		await enter.ConfigureAwait(false);
		try
		{
			if (!string.IsNullOrEmpty(expectedSessionId) && _activeDuel?.Session.SessionId != expectedSessionId)
				return;
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
			_lobbyProgression.CancelPendingSoloNode();
		}
		finally
		{
			_sessionGate.Release();
		}
	}

	/// <summary>
	/// 供无头测试直接读取当前人类/观战会话快照。
	/// </summary>
	public AgentObservation? GetCurrentObservation() =>
		_activeDuel?.Session.GetObservation(AgentObservationDetail.Standard);

	private async Task StopActiveDuelUnsafeAsync()
	{
		_cutinEngine.SkipVn();
		ActiveDuelInstance? prev = Interlocked.Exchange(ref _activeDuel, null);
		if (prev is null)
			return;

		await prev.DisposeAsync().ConfigureAwait(false);
	}

	public void Dispose() => DisposeAsync().AsTask().GetAwaiter().GetResult();

	public ValueTask DisposeAsync()
	{
		lock (_sessionLifetime)
		{
			if (_shutdown is not null) return new ValueTask(_shutdown);
			_disposed = true;
			_shutdown = ShutdownAsync();
			return new ValueTask(_shutdown);
		}
	}

	private async Task ShutdownAsync()
	{
		// 先取消开局，再等最后一个已登记操作交还门闩。超时强拆会使开局线程访问已释放的卡库。
		await _lifetimeCts.CancelAsync().ConfigureAwait(false);
		await _sessionGate.WaitAsync().ConfigureAwait(false);
		try
		{
			if (_hotReloader is not null)
			{
				_hotReloader.Reloaded -= OnHotReloadCompleted;
				_hotReloader.Dispose();
			}
			await StopActiveDuelUnsafeAsync().ConfigureAwait(false);
			_cutinEngine.VnEventEmitted -= EnqueueEraView;
			_vnTheater.Dispose();
			_alterSphere.Dispose();
			_cutinEngine.Dispose();
			_duelBridge.RulesEngine.Dispose();
			_cardShop.RulesEngine.Dispose();
			_dungeon.RulesEngine.Dispose();
			_rpgWorld.WorldScriptEngine?.Dispose();
			_mount.Dispose();
		}
		finally
		{
			_lifetimeCts.Dispose();
			_sessionGate.Dispose();
		}
	}
}
