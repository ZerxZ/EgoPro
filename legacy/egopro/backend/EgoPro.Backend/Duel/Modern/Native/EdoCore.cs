using YGOProSharp.NativeApi.Edo;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>隔离 Edo 原生 API 的卡片类型、查询选项与会话生命周期。</summary>
internal sealed class EdoCore : IModernCore
{
    private readonly EdoDuelSession _session;

    public EdoCore(CoreSetup setup)
    {
        var team = new EdoPlayerOptions(setup.Lp, setup.Hand, setup.Draw);
        _session = EdoDuelSession.Create(new EdoDuelOptions
        {
            Team1 = team, Team2 = team, Seed = setup.Seed,
            Flags = EdoDuelFlags.ModeMr5 | (setup.NoShuffle ? EdoDuelFlags.PseudoShuffle : 0),
            EnableLuaHardening = setup.Options.EnableLuaHardening,
            ScriptReader = setup.Script,
            LogHandler = (message, type) => { if (type == EdoLogType.Error) setup.Report(message); },
            CardReader = id => ReadCard(setup, id)
        });
    }

    private static EdoCardData? ReadCard(CoreSetup setup, uint id)
    {
        if (!setup.Options.CardDataProvider.TryGetCardData(id, out var data)) return null;
        return new EdoCardData
        {
            Code = data.Code, Alias = data.Alias, SetCodes = CoreSetup.SetCodes(data),
            Type = (EdoCardType)data.Type, Level = data.Level, Attribute = (EdoAttribute)data.Attribute,
            Race = (EdoRace)data.Race, Attack = data.Attack, Defense = data.Defense,
            LScale = data.LScale, RScale = data.RScale, LinkMarker = data.LinkMarker
        };
    }

    public void Add(uint id, byte owner, uint location, byte duelist) =>
        _session.AddCard(id, owner, owner, (EdoLocation)location, duelist: duelist);

    public void Start() => _session.Start();
    public CoreStep Process() => (CoreStep)_session.Process();
    public byte[] ReadMessages() => _session.GetMessageBytes();
    public void Reply(ReadOnlySpan<byte> response) => _session.SetResponse(response);
    public bool Load(string name, byte[] bytes) => _session.LoadScript(name, bytes);
    public int Count(byte team, uint location) => checked((int)_session.QueryCount(team, (EdoLocation)location));
    public byte[] Field() => _session.QueryField();
    public byte[] Zone(byte team, uint location, uint flags) =>
        _session.QueryLocation(Query(team, location, 0, flags));
    public byte[] Single(byte team, uint location, uint sequence, uint flags) =>
        _session.QueryCard(Query(team, location, sequence, flags));

    private static EdoQueryInfo Query(byte team, uint location, uint sequence, uint flags) => new()
    {
        Controller = team, Location = (EdoLocation)location, Sequence = sequence,
        Flags = (EdoQueryFlags)flags | EdoQueryFlags.IsHidden
    };

    public void Dispose() => _session.Dispose();
}
