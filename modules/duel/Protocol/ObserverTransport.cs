using System.Net;
using YGOProSharp.Protocol;
using YGOProSharp.Protocol.Enums;

namespace EgoPro.Duel.Protocol;

/// <summary>观众只发送入座握手。过滤发生在 AgentDuelSession 之前，避免误收询问时自动回复。</summary>
internal sealed class ObserverTransport : INetworkTransport
{
    private readonly InMemoryNetworkTransport _connection;
    private readonly SpectatorTrace _trace;

    public ObserverTransport(InMemoryNetworkTransport connection, SpectatorTrace trace)
    {
        _connection = connection;
        _trace = trace;
        connection.DataReceived += Receive;
    }

    public event Action? Connected
    {
        add => _connection.Connected += value;
        remove => _connection.Connected -= value;
    }

    public event Action<Exception?>? Disconnected
    {
        add => _connection.Disconnected += value;
        remove => _connection.Disconnected -= value;
    }

    public event Action<byte[]>? DataReceived;
    public bool IsConnected => _connection.IsConnected;
    public IPAddress RemoteIPAddress => _connection.RemoteIPAddress;
    public bool IsMessageFramed => true;
    public void BeginReceive() => _connection.BeginReceive();
    public void Close(Exception? error = null) => _connection.Close(error);

    public void BeginSend(byte[] data)
    {
        RequireHandshake(data);
        _connection.BeginSend(data);
    }

    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        RequireHandshake(data.Span);
        return _connection.SendAsync(data, cancellationToken);
    }

    private static void RequireHandshake(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty || (CtosMessage)data[0] is not
            (CtosMessage.PlayerInfo or CtosMessage.JoinGame or CtosMessage.HsToObserver))
            throw new InvalidOperationException("观战连接不能提交操作");
    }

    private void Receive(byte[] packet)
    {
        if (_trace.Accept(packet)) DataReceived?.Invoke(packet);
    }

    public void Dispose()
    {
        _connection.DataReceived -= Receive;
        _connection.Dispose();
    }
}
