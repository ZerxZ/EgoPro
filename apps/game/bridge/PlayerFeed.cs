using System.Threading.Channels;
using EgoPro.Domain;
using EgoPro.Duel;

namespace EgoPro.Game;

// 每场只有一位本地操作者。旧局留下的命令、面板和队列都不能进入下一局。
internal sealed class PlayerFeed : IDisposable
{
    internal sealed record Update(PlayerFrame? Frame = null, DuelReport? Result = null, PlayerFault? Fault = null,
        string? Waiting = null);
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<PlayerReply> _answers = Channel.CreateUnbounded<PlayerReply>();
    private readonly Channel<Update> _frames = Channel.CreateBounded<Update>(new BoundedChannelOptions(160)
    {
        SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest
    });
    private readonly Task _worker;
    private (string Session, PlayerPrompt Prompt)? _pending;
    private volatile SpectatorProgress? _progress;
    private volatile PlayerFault? _fault;
    private bool _ended, _disposed;
    private string? _lastWait;

    private SeatCards? _partner;
    private readonly Deck? _recipe;
    internal SeatCards? Partner => _ended || _fault != null ? null : _partner;
    internal Deck? Recipe => _ended || _fault != null ? null : _recipe;

    internal PlayerFeed(IReadOnlyDictionary<string,string> files, Deck[] decks, string mine, string opponent,
        TimeProvider? clock = null, Action<SpectatorFrame>? observer = null, LocalDuelSource? localTrial = null)
        : this(files, decks, [mine, opponent], PartnerMode.Independent, clock, observer, localTrial) { }

    internal PlayerFeed(IReadOnlyDictionary<string,string> files, Deck[] decks, string[] lineup, PartnerMode mode,
        TimeProvider? clock = null, Action<SpectatorFrame>? observer = null, LocalDuelSource? localTrial = null,
        LocalDuelSource? freeSource = null)
    {
        if (lineup.Length == 4 && mode != PartnerMode.Independent)
            _recipe = decks.Single(d => d.Id == lineup[1]);
        _worker = Task.Run(async () =>
        {
            PlayerFrame? last = null;
            try
            {
                _stop.Token.ThrowIfCancellationRequested();
                var arena = freeSource == null ? new NativeArena(files, decks, clock, localTrial)
                    : NativeArena.ForFreePlay(files, decks, freeSource, clock);
                void Publish(PlayerFrame frame)
                {
                    last = frame;
                    _frames.Writer.TryWrite(new(Frame: frame));
                }
                void Progress(SpectatorProgress progress) => _progress = progress;
                var result = lineup.Length == 4
                    ? await arena.PlayTagAsync(lineup, mode, _answers.Reader, Publish, _stop.Token, Progress).ConfigureAwait(false)
                    : await arena.PlayAsync(lineup[0], lineup[1], _answers.Reader, Publish, _stop.Token, Progress, observer).ConfigureAwait(false);
                _frames.Writer.TryWrite(new(Result: result));
            }
            catch (OperationCanceledException) when (_stop.IsCancellationRequested) { }
            catch (Exception ex)
            {
                if (!_stop.IsCancellationRequested) _fault = PlayerFault.Capture(ex, last);
            }
            finally
            {
                last = null;
                _answers.Writer.TryComplete();
                _frames.Writer.TryComplete();
            }
        });
    }

    // 查牌、对话框和逐段播放期间也能轮询故障。仅主线程出队，正常结果仍排在演出之后。
    internal Update? ReadFault()
    {
        if (_ended || _fault is not { } fault) return null;
        _ended = true;
        _pending = null;
        _partner = null;
        while (_frames.Reader.TryRead(out _)) { }
        return new(Fault: fault);
    }

    internal Update? Read()
    {
        if (_ended) return null;
        if (ReadFault() is { } fault) return fault;
        if (!_frames.Reader.TryRead(out var update))
        {
            // 等真人选择时即使对方也被询问，仍保留本席票据与多选内容。
            if (_pending != null || _frames.Reader.Completion.IsCompleted) return null;
            string wait = Waiting();
            if (_lastWait == wait) return null;
            _lastWait = wait;
            return new(Waiting: wait);
        }
        _ended = update.Result != null;
        _partner = update.Frame?.Partner;
        _pending = update.Frame is { Prompt: { } ask } state ? (state.Board.Session, ask) : null;
        _lastWait = update.Frame is { Prompt: null } ? Waiting() : null;
        return update with { Waiting = _lastWait };
    }

    private string Waiting()
    {
        if (_frames.Reader.TryPeek(out _)) return "duel.playback";
        var progress = _progress;
        if (progress == null) return "duel.wait";
        return progress.WaitingSeats.Any(index => index > 0) ? "duel.thinking" : "duel.protocol";
    }

    private PlayerPrompt? Current(string session, long id) =>
        !_ended && _fault == null && _pending is { } p && p.Session == session && p.Prompt.Id == id ? p.Prompt : null;

    internal MaterialSelection? Preview(string session, long id, int[] picks) =>
        Current(session, id) is { Sum: not null } ask ? ask.AnalyzeSum(picks) : null;

    internal bool Respond(PlayerReply answer)
    {
        if (Current(answer.Session, answer.PromptId) is null || !_answers.Writer.TryWrite(answer)) return false;
        _pending = null;
        return true;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = _ended = true;
        _pending = null;
        _partner = null;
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
