using System.Threading.Channels;
using YGOProSharp.Protocol;

namespace EgoPro.Duel.Room;

/// <summary>真人思考不设时限。任一连接关闭只唤醒读票，胜负仍由房间按收包顺序核对。</summary>
internal sealed class PlayerInput : IDisposable
{
    private readonly CancellationTokenSource _closed = new();
    private readonly List<INetworkTransport> _links = [];
    public bool Closed => _closed.IsCancellationRequested;

    public void Watch(INetworkTransport wire)
    {
        _links.Add(wire);
        wire.Disconnected += Wake;
        if (!wire.IsConnected) Wake(null);
    }

    private void Wake(Exception? error) => _closed.Cancel();

    public async ValueTask<int[]?> ReadAsync(ChannelReader<PlayerReply> replies, string session, long ticket,
        CancellationToken token)
    {
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(token, _closed.Token);
        try
        {
            while (!Closed)
            {
                var reply = await replies.ReadAsync(waiting.Token);
                if (reply.Session == session && reply.PromptId == ticket && !Closed)
                    return [.. reply.Indices];
            }
        }
        catch (OperationCanceledException) when (Closed && !token.IsCancellationRequested) { }
        token.ThrowIfCancellationRequested();
        return null;
    }

    public void Dispose()
    {
        foreach (var wire in _links) wire.Disconnected -= Wake;
        _closed.Dispose();
    }
}
