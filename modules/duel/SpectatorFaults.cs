using System.Collections.Immutable;

namespace EgoPro.Duel;

/// <summary>本局连接在可信终场前关闭。不要将传输异常内容传给界面。</summary>
public sealed class DuelDisconnectedException : IOException
{
    internal DuelDisconnectedException() : base("对局在终场前断线") { }
}

/// <summary>仅描述最后一次等待，协议内容、原始异常和本机路径不离开房间。</summary>
public sealed class SpectatorTimeoutException : TimeoutException
{
    public ImmutableArray<int> WaitingSeats { get; }
    public TimeSpan WaitTime { get; }

    internal SpectatorTimeoutException(SpectatorProgress progress, string stage, int turn)
        : base($"session={progress.Session} stage={stage} turn={turn} " +
               $"waiting=[{string.Join(",", progress.WaitingSeats)}] waitMs={(long)progress.WaitTime.TotalMilliseconds}")
    {
        WaitingSeats = progress.WaitingSeats;
        WaitTime = progress.WaitTime;
    }
}

public sealed class SpectatorBotException : InvalidOperationException
{
    public int Seat { get; }

    internal SpectatorBotException(int seat) : base($"AI 席位 {seat} 异常退出") => Seat = seat;
}
