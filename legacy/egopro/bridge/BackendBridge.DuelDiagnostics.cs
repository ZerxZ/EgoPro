using EgoPro.Backend;
using Godot;

public partial class BackendBridge
{
	private double _diagnosticsDelay;
	private string? _reportedSession;
	private string? _reportedWait;

	// 诊断只读后端的计数器快照。即使房间线程停止推进，也不阻塞 Godot 主线程。
	public string get_duel_diagnostics() => _service?.GetDuelProgress()?.Describe() ?? "";

	private void CheckDuelProgress(double delta)
	{
		_diagnosticsDelay -= delta;
		if (_diagnosticsDelay > 0) return;
		_diagnosticsDelay = 1;
		DuelProgress? progress = _service?.GetDuelProgress();
		if (progress is null || (!progress.IsStalled && !progress.IsPlaybackDelayed))
		{
			_reportedSession = null;
			_reportedWait = null;
			return;
		}
		string reason = progress.IsStalled ? progress.WaitingFor : "playback";
		if (_reportedSession == progress.SessionId && _reportedWait == reason) return;
		_reportedSession = progress.SessionId;
		_reportedWait = reason;
		if (progress.IsStalled)
			GD.PushWarning($"[duel.progress] {progress.Describe()}");
		else
			GD.Print($"[duel.playback] {progress.Describe()}");
	}
}
