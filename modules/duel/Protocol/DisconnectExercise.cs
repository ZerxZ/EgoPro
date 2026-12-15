#if DEBUG
namespace EgoPro.Duel.Protocol;

/// <summary>仅调试构建。限定在一次启动的异步上下文内，不记录协议、卡牌或待答内容。</summary>
public sealed class DisconnectExercise
{
    private static readonly AsyncLocal<DisconnectExercise?> Launch = new();
    private ObserverTransport? _link;
    private volatile bool _cut, _released;

    public void Start(Action start)
    {
        var previous = Launch.Value;
        Launch.Value = this;
        try { start(); }
        finally { Launch.Value = previous; }
    }

    internal static DisconnectExercise? Attach(ObserverTransport link)
    {
        var exercise = Launch.Value;
        if (exercise == null || Interlocked.CompareExchange(ref exercise._link, link, null) != null) return null;
        return exercise;
    }

    // AI 后台可先于玩家看牌完成整局。在第三回合切断实际连接，仅暂留通知，绝不阻塞服务端。
    internal void OnVoice(SpectatorVoice? voice)
    {
        if (voice is not { Turn: 3, Kind: "draw" }) return;
        _cut = true;
        _link!.Close();
    }

    internal bool HoldClose => _cut && !_released;

    public bool Release(bool spectator)
    {
        var link = Volatile.Read(ref _link);
        if (link == null) return false;
        if (!spectator)
        {
            if (!link.IsConnected) return false;
            link.Close();
        }
        _released = true;
        return true;
    }
}
#endif
