using YGOProSharp.NativeApi.Kcg;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>隔离 Kcg 原生 API 的卡片类型、查询选项与会话生命周期。</summary>
internal sealed class KcgCore : IModernCore
{
    private readonly KcgDuelSession _session;

    public KcgCore(CoreSetup setup, Func<uint, uint>? readCardOt)
    {
        var team = new KcgPlayerOptions(setup.Lp, setup.Hand, setup.Draw);
        _session = KcgDuelSession.Create(new KcgDuelOptions
        {
            Team1 = team, Team2 = team, Seed = setup.Seed,
            Flags = KcgDuelFlags.ModeMr5 | (setup.NoShuffle ? KcgDuelFlags.PseudoShuffle : 0),
            EnableLuaHardening = setup.Options.EnableLuaHardening,
            ScriptReader = setup.Script,
            LogHandler = (message, type) => { if (type == KcgLogType.Error) setup.Report(message); },
            CardReader = id => ReadCard(setup, id, readCardOt)
        });
    }

    private static KcgCardData? ReadCard(CoreSetup setup, uint id, Func<uint, uint>? readCardOt)
    {
        if (!setup.Options.CardDataProvider.TryGetCardData(id, out var data)) return null;
        return new KcgCardData
        {
            Code = data.Code, Alias = data.Alias, SetCodes = CoreSetup.SetCodes(data), Ot = readCardOt?.Invoke(data.Code) ?? 0,
            Type = (KcgCardType)data.Type, Level = unchecked((int)data.Level), Attribute = (KcgAttribute)data.Attribute,
            Race = (KcgRace)data.Race, Attack = data.Attack, Defense = data.Defense,
            LScale = data.LScale, RScale = data.RScale, LinkMarker = data.LinkMarker
        };
    }

    public void Add(uint id, byte owner, uint location, byte duelist) =>
        _session.AddCard(id, owner, owner, (KcgLocation)location, duelist: duelist);

    public void Start() => _session.Start();
    public CoreStep Process() => (CoreStep)_session.Process();
    public byte[] ReadMessages() => _session.GetMessageBytes();
    public void Reply(ReadOnlySpan<byte> response) => _session.SetResponse(response);
    public bool Load(string name, byte[] bytes) => _session.LoadScript(name, bytes);
    public int Count(byte team, uint location) => checked((int)_session.QueryCount(team, (KcgLocation)location));
    public byte[] Field() => _session.QueryField();
    public byte[] Zone(byte team, uint location, uint flags) =>
        _session.QueryLocation(Query(team, location, 0, flags));
    public byte[] Single(byte team, uint location, uint sequence, uint flags) =>
        _session.QueryCard(Query(team, location, sequence, flags));

    private static KcgQueryInfo Query(byte team, uint location, uint sequence, uint flags) => new()
    {
        Controller = team, Location = (KcgLocation)location, Sequence = sequence,
        Flags = (KcgQueryFlags)flags | KcgQueryFlags.IsHidden
    };

    public void Dispose() => _session.Dispose();
}
