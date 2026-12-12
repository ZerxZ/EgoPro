using System.Buffers;
using System.Buffers.Binary;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>每个服务器房间独占核心会话、询问上下文和事件队列。</summary>
internal sealed class ModernSession(ModernEngine engine, OcgRuntimeOptions options, ulong[] seed, bool noShuffle,
    Func<uint, uint>? readCardOt)
    : IDuelSession
{
    private IModernCore? _core;
    private readonly ModernPrompts _prompts = new();
    private readonly Queue<byte[]> _frames = new();
    private DuelMessageAnalyzer? _analyze;
    private Action<string>? _report;
    private bool _ended;
    internal ModernRoomEvents? RoomEvents { private get; set; }

    private IModernCore Core => _core ?? throw new InvalidOperationException("No active OCG session.");

    public void SetAnalyzer(DuelMessageAnalyzer analyzer) => _analyze = analyzer;
    public void SetErrorHandler(Action<string> handler) => _report = handler;

    public void InitPlayers(int startLp, int startHand, int drawCount)
    {
        ObjectDisposedException.ThrowIf(_ended, this);
        if (_core is not null) throw new InvalidOperationException("Duel already initialized.");
        var setup = new CoreSetup(options, seed, noShuffle, checked((uint)startLp), checked((uint)startHand),
            checked((uint)drawCount), message => _report?.Invoke(message));
        _core = engine == ModernEngine.Edo ? new EdoCore(setup) : new KcgCore(setup, readCardOt);
        // 现代核心由宿主按顺序加载公共脚本。纯原创牌不要求存在外部脚本目录。
        foreach (string script in new[] { "constant.lua", "utility.lua", "procedure.lua" })
            PreloadScript(script);
    }

    public int PreloadScript(string scriptName) =>
        options.ScriptProvider.TryGetScript(scriptName, out var bytes) && Core.Load(scriptName, bytes) ? 1 : 0;

    public void AddCard(int id, int owner, CardLocation location) =>
        Core.Add(checked((uint)id), checked((byte)owner), (uint)location, 0);
    public void AddTagCard(int id, int owner, CardLocation location) =>
        Core.Add(checked((uint)id), checked((byte)owner), (uint)location, 1);

    public void Start(int options)
    {
        // 传统核心的 0x20 表示双打。现代核心由 AddCard 的 duelist 决定队友，不能原样透传。
        if ((options >> 16) != 5)
            throw new NotSupportedException("Modern OCG rooms require Master Rule 5.");
        Core.Start();
    }

    public int Process()
    {
        // 内存服务器把 0 解释为继续，1 为等待，2 为结束。空连锁可在 Analyse 内同步作答。
        var analyzer = _analyze ?? throw new InvalidOperationException("Missing game analyzer.");
        for (int step = 0; step < 100_000; step++)
        {
            if (_frames.Count == 0)
            {
                if (_ended) return 2;
                var status = Core.Process();
                ModernFrames.Enqueue(Core.ReadMessages(), _frames);
                if (status == CoreStep.End) _ended = true;
                if (_frames.Count == 0 && status == CoreStep.Awaiting)
                    throw new InvalidDataException("Core awaits a response without a prompt.");
            }

            while (_frames.TryDequeue(out var frame))
            {
                if (RoomEvents?.Handle(frame) == true) continue;
                if (!_prompts.TryTranslate(frame, out byte[] message))
                    message = ModernEvents.Translate(frame);
                if (message.Length == 0) continue;
                ReadOnlyMemory<byte> body = message.AsMemory(1);
                var reader = new SequenceReader<byte>(new ReadOnlySequence<byte>(body));
                int result = analyzer((GameMessage)message[0], ref reader, body);
                if (result != 0) return result;
            }
        }
        throw new InvalidDataException("No decision point reached by the modern OCG core.");
    }

    public void SetResponse(int response)
    {
        Span<byte> bytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(bytes, response);
        SetResponse(bytes);
    }

    public void SetResponse(ReadOnlySpan<byte> response) => Core.Reply(_prompts.Reply(response));

    public int QueryFieldCount(int player, CardLocation location) => Core.Count((byte)player, (uint)location);

    public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, int flag, bool useCache) =>
        ModernQueries.Zone(Core.Zone((byte)player, (uint)location, (uint)flag), destination, player, (int)location);

    public int QueryCard(int player, int location, int sequence, Span<byte> destination, int flag, bool useCache)
    {
        int length = ModernQueries.Single(Core.Single((byte)player, (uint)location, (uint)sequence, (uint)flag),
            destination, player, location, sequence);
        // 区域列表保留空槽，单卡更新则必须省略仅含长度的记录。
        return length <= sizeof(int) ? 0 : length;
    }

    public int QueryFieldInfo(Span<byte> destination) => ModernQueries.Field(Core.Field(), destination);

    public void End()
    {
        _ended = true;
        _frames.Clear();
        RoomEvents = null;
        _core?.Dispose();
        _core = null;
    }

    public void Dispose() => End();
}
