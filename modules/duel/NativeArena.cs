using EgoPro.Domain;
using EgoPro.Duel.Cards;
using EgoPro.Duel.Room;
using System.Threading.Channels;
using YGOProSharp.NativeApi;

namespace EgoPro.Duel;

/// <summary>原生 OCGCore 本地对战。每次调用创建独立房间、席位及旁观者。</summary>
public sealed class NativeArena
{
    // WindBot 的执行器和卡片库是进程级配置。不同包、并发调用也必须按场次串行。
    private static readonly SemaphoreSlim RuntimeGate = new(1, 1);
    private readonly Dictionary<string, Deck> _decks = new(StringComparer.Ordinal);
    private readonly ArenaCatalog _catalog;
    private readonly TimeProvider _clock;
    public IReadOnlyCollection<string> DeckIds => _decks.Keys;
    public int CardCount => _catalog.Named.GetAllCards().Count;

    public NativeArena(IReadOnlyDictionary<string,string> files, IEnumerable<Deck> decks, TimeProvider? clock = null)
    {
        _clock = clock ?? TimeProvider.System;
        foreach (Deck deck in decks)
        {
            if (string.IsNullOrWhiteSpace(deck.Id) || !Deck.ValidDuelSize(deck.Main, deck.Extra) ||
                !Deck.ValidCopies(deck.Main, deck.Extra) || !_decks.TryAdd(deck.Id,
                    deck with { Main = [.. deck.Main], Extra = [.. deck.Extra] }))
                throw new InvalidDataException($"卡组重复或构筑不合法 {deck.Id}");
        }
        if (_decks.Count == 0) throw new InvalidDataException("未找到可用卡组");
        _catalog = new ArenaCatalog(files, _decks.Values);
    }

    /// <summary>按席位顺序提交卡组 ID。双打前两席为 A 队，后两席为 B 队。</summary>
    public Task<DuelReport> WatchAsync(IReadOnlyList<string> seats, CancellationToken token = default,
        Action<SpectatorFrame>? publish = null, Action<SpectatorProgress>? progress = null) =>
        RunAsync(seats, publish, null, token, progress);

    public Task<DuelReport> WatchLocalAsync(IReadOnlyList<string> seats, Action<LocalWatchFrame> publish,
        CancellationToken token = default, Action<SpectatorProgress>? progress = null) =>
        RunAsync(seats, null, null, token, progress, publish ?? throw new ArgumentNullException(nameof(publish)));

    public Task<DuelReport> PlayTagAsync(IReadOnlyList<string> seats, PartnerMode mode,
        ChannelReader<PlayerReply> replies, Action<PlayerFrame> publish, CancellationToken token = default,
        Action<SpectatorProgress>? progress = null)
    {
        if (seats.Count != 4) throw new ArgumentException("双打需要四席", nameof(seats));
        if (!Enum.IsDefined(mode)) throw new ArgumentOutOfRangeException(nameof(mode));
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(publish);
        return RunAsync(seats, null, new PlayerSeat(replies, publish, mode), token, progress);
    }

    /// <summary>真人对电脑。该局返回的 A 队固定为真人，不随先后攻改变。</summary>
    public Task<DuelReport> PlayAsync(string deckId, string opponentId, ChannelReader<PlayerReply> replies,
        Action<PlayerFrame> publish, CancellationToken token = default, Action<SpectatorProgress>? progress = null)
    {
        ArgumentNullException.ThrowIfNull(replies);
        ArgumentNullException.ThrowIfNull(publish);
        return RunAsync([deckId, opponentId], null, new PlayerSeat(replies, publish), token, progress);
    }

    private async Task<DuelReport> RunAsync(IReadOnlyList<string> seats, Action<SpectatorFrame>? publish,
        PlayerSeat? player, CancellationToken token, Action<SpectatorProgress>? progress,
        Action<LocalWatchFrame>? local = null)
    {
        if (seats.Count is not (2 or 4)) throw new ArgumentException("必须提供两个或四个席位", nameof(seats));
        Deck[] selected = seats.Select(id => _decks.TryGetValue(id, out var deck) ? deck :
            throw new ArgumentException($"未知卡组 {id}", nameof(seats))).ToArray();
        // 上一局清理未完成时，不可提前释放其共享运行时，也不能让新房间无限等待。
        long start = _clock.GetTimestamp();
        var remaining = TimeSpan.FromSeconds(12);
        while (!await RuntimeGate.WaitAsync(remaining, token).ConfigureAwait(false))
        {
            remaining = TimeSpan.FromSeconds(12) - _clock.GetElapsedTime(start);
            if (remaining.TotalMilliseconds < 1) throw new TimeoutException("等待原生对局运行时超时");
        }
        try
        {
            token.ThrowIfCancellationRequested();
            using var scratch = new SeatFiles();
            using var runtime = new NativeOcgRuntime();
            _catalog.Initialize(runtime, scratch.DirectoryPath);
            _catalog.VerifyScripts(runtime.DuelFactory);
            return await new SpectatorRoom(_catalog, selected, scratch, publish, player, progress, _clock, local)
                .RunAsync(runtime.DuelFactory, token).ConfigureAwait(false);
        }
        finally
        {
            RuntimeGate.Release();
        }
    }
}
