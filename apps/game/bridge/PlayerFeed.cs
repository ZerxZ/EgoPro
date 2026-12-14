using System.Threading.Channels;
using EgoPro.Domain;
using EgoPro.Duel;

namespace EgoPro.Game;

// 每场只有一位本地操作者。旧局留下的命令、面板和队列都不能进入下一局。
internal sealed class PlayerFeed : IDisposable
{
    internal sealed record Update(PlayerFrame? Frame = null, DuelReport? Result = null, string? Error = null,
        string? Waiting = null);
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<PlayerReply> _answers = Channel.CreateUnbounded<PlayerReply>();
    private readonly Channel<Update> _frames = Channel.CreateBounded<Update>(new BoundedChannelOptions(160)
    {
        SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest
    });
    private readonly Task _worker;
    private (string Session, long Id)? _pending;
    private volatile SpectatorProgress? _progress;
    private string? _lastWait;

    internal PlayerFeed(IReadOnlyDictionary<string,string> files, Deck[] decks, string mine, string opponent)
    {
        _worker = Task.Run(async () =>
        {
            try
            {
                _stop.Token.ThrowIfCancellationRequested();
                var arena = new NativeArena(files, decks);
                var result = await arena.PlayAsync(mine, opponent, _answers.Reader,
                    frame => _frames.Writer.TryWrite(new(Frame: frame)), _stop.Token,
                    progress => _progress = progress).ConfigureAwait(false);
                _frames.Writer.TryWrite(new(Result: result));
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            catch (Exception ex)
            {
                _frames.Writer.TryWrite(new(Error: ex switch
                {
                    SpectatorTimeoutException { WaitingSeats.IsEmpty: false } => "duel.timeout",
                    TimeoutException => "error.arena_protocol_timeout",
                    _ => "duel.interrupted"
                }));
            }
            finally { _frames.Writer.TryComplete(); }
        });
    }

    internal Update? Read()
    {
        if (!_frames.Reader.TryRead(out var update))
        {
            // 等真人选择时即使对方也被询问，仍保留本席票据与多选内容。
            if (_pending != null || _frames.Reader.Completion.IsCompleted) return null;
            string wait = Waiting();
            if (_lastWait == wait) return null;
            _lastWait = wait;
            return new(Waiting: wait);
        }
        _pending = update.Frame is { Prompt: { } ask } state ? (state.Board.Session, ask.Id) : null;
        _lastWait = update.Frame is { Prompt: null } ? Waiting() : null;
        return update with { Waiting = _lastWait };
    }

    private string Waiting()
    {
        if (_frames.Reader.TryPeek(out _)) return "duel.playback";
        var progress = _progress;
        if (progress == null) return "duel.wait";
        return progress.WaitingSeats.Contains(1) ? "duel.thinking" : "duel.protocol";
    }

    internal bool Respond(PlayerReply answer)
    {
        if (_pending != (answer.Session, answer.PromptId) || !_answers.Writer.TryWrite(answer)) return false;
        _pending = null;
        return true;
    }

    public void Dispose()
    {
        _pending = null;
        _ = DrainAsync();
    }

    private async Task DrainAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        _answers.Writer.TryComplete();
        await _worker.ConfigureAwait(false);
        _stop.Dispose();
    }
}
