using System.Collections.Immutable;
using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Lobby;

namespace EgoPro.Game;

/// <summary>主线程启停。每局只向自己的播放缓冲区投递公开数据，不访问 Godot 或个人档案。</summary>
internal sealed class ArenaFeed : IDisposable
{
    private readonly Dictionary<string, string> _files;
    private readonly Deck[] _decks;
    private readonly TimeProvider _clock;
    private Match? _active;
    private bool _disposed;

    public ArenaFeed(IReadOnlyDictionary<string, string> files, Deck[] decks, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        _files = files.Where(p => p.Key.StartsWith("data/cards/", StringComparison.Ordinal) ||
                                  p.Key.StartsWith("scripts/cards/", StringComparison.Ordinal))
            .ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        _decks = decks.Select(deck => deck with
        {
            Main = [.. deck.Main], Extra = [.. deck.Extra], RivalDeckIds = [.. deck.RivalDeckIds]
        }).ToArray();
    }

    public ArenaStatus? Status
    {
        get
        {
            if (_active is not { } match) return null;
            if (match.Playback.TryExpire()) _ = match.RequestCancellation();
            return match.Playback.Status;
        }
    }
    private ImmutableArray<SeatCards> _hands = [];
    internal ImmutableArray<SeatCards> Hands => _active?.Playback.Interrupted == false ? _hands : [];
    internal Deck[] Recipes { get; private set; } = [];

    public ArenaUpdate? Read()
    {
        var next = _active?.Playback.Read();
        if (next != null)
        {
            _hands = next.Hands.IsDefault ? [] : next.Hands;
            if (next.Frame == null) Recipes = [];
        }
        return next;
    }

    public void Start(ImmutableArray<ArenaSeat> seats, bool open = false)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        Stop();
        if (open) Recipes = [.. seats.Select(s => _decks.Single(d => d.Id == s.DeckId))];
        _active = new Match(seats, _clock);
        var playback = _active.Playback;
        var token = _active.Cancellation.Token;
        _active.Worker = Task.Run(async () =>
        {
            try
            {
                token.ThrowIfCancellationRequested();
                var arena = new NativeArena(_files, _decks, _clock);
                var lineup = seats.Select(s => s.DeckId).ToArray();
                var result = open
                    ? await arena.WatchLocalAsync(lineup, playback.PublishLocal, token, playback.Progress).ConfigureAwait(false)
                    : await arena.WatchAsync(lineup, token, playback.Publish, playback.Progress).ConfigureAwait(false);
                if (!token.IsCancellationRequested) playback.Finish(result);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception ex) { playback.Fail(ex); }
        });
    }

    public void Stop()
    {
        var previous = _active;
        _active = null;
        _hands = [];
        Recipes = [];
        if (previous is not null) _ = previous.CancelAsync();
    }

    public void Dispose()
    {
        _disposed = true;
        Stop();
    }

    private sealed class Match(ImmutableArray<ArenaSeat> seats, TimeProvider clock)
    {
        public readonly ArenaPlayback Playback = new(seats, clock);
        public readonly CancellationTokenSource Cancellation = new();
        public Task Worker = Task.CompletedTask;
        private Task? _cancel;

        public Task RequestCancellation() => _cancel ??= Cancellation.CancelAsync();

        public async Task CancelAsync()
        {
            try
            {
                await RequestCancellation().ConfigureAwait(false);
                await Worker.ConfigureAwait(false);
            }
            finally { Cancellation.Dispose(); }
        }
    }
}
