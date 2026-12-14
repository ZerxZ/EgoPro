using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.EgoOcg.Engine;
using YGOProSharp.EgoOcg.Scripting;

namespace EgoPro.Backend;

/// <summary>
/// EgoOcg 托管运行时的协议兼容包装器：
/// 当某张卡在单次 <c>Duel.Step()</c> 批量出队期间已从场上离场（例如通常魔法结算完直接送墓）时，
/// <c>GameAnalyser.OnMove</c> 仍会按出队顺序调用 <c>Game.RefreshSingle(player, SpellZone, seq)</c>；
/// 上游 <c>EgoZoneManager.QueryCard</c> 对空槽返回 4 字节 <c>QUERY_EMPTY</c> (<c>[4,0,0,0]</c>)，
/// 而 <c>YGOProSharp.Server.Game.RefreshSingle</c> 仅过滤 <c>length &lt; 4</c>，会导致向 WindBot 发送不含 flag 字段的 4 字节
/// <c>MSG_UPDATE_CARD</c>，触发 <c>ClientCard.Update</c> 抛出 <c>EndOfStreamException</c> 断线。
/// 此包装器仅在单卡查询 <c>QueryCard</c> 返回 <c>&lt;= 4</c> 字节（空槽）时折叠为 <c>0</c>，保留 <c>QueryFieldCard</c> 整区查询语义不变。
/// </summary>
internal sealed class EgoOcgCompatRuntime : IOcgRuntime, IDuelFactory
{
    private readonly EgoOcgRuntime _inner;

    public EgoOcgCompatRuntime()
    {
        _inner = new EgoOcgRuntime();
        EgoBuiltInCardScripts.RegisterAll(_inner.ScriptRegistry);
    }

    public EgoScriptRegistry ScriptRegistry => _inner.ScriptRegistry;
    public IDuelFactory DuelFactory => this;

    public void Initialize(OcgRuntimeOptions options) => _inner.Initialize(options);

    public IDuelSession Create(uint seed) => new CompatDuelSession(_inner.Create(seed));

    public IDuelSession Create(ReadOnlySpan<uint> seedSequence) => new CompatDuelSession(_inner.Create(seedSequence));

    public IDuelSession CreateLegacy(uint seed) => new CompatDuelSession(_inner.CreateLegacy(seed));

    public void Dispose() => _inner.Dispose();

    private sealed class CompatDuelSession(IDuelSession inner) : IDuelSession
    {
        public void SetAnalyzer(DuelMessageAnalyzer analyzer) => inner.SetAnalyzer(analyzer);
        public void SetErrorHandler(Action<string> errorHandler) => inner.SetErrorHandler(errorHandler);
        public void InitPlayers(int startLp, int startHand, int drawCount) => inner.InitPlayers(startLp, startHand, drawCount);
        public void AddCard(int cardId, int owner, CardLocation location) => inner.AddCard(cardId, owner, location);
        public void AddTagCard(int cardId, int owner, CardLocation location) => inner.AddTagCard(cardId, owner, location);
        public void Start(int options) => inner.Start(options);
        public int Process() => inner.Process();
        public void SetResponse(int response) => inner.SetResponse(response);
        public void SetResponse(ReadOnlySpan<byte> response) => inner.SetResponse(response);
        public int QueryFieldCount(int player, CardLocation location) => inner.QueryFieldCount(player, location);
        public int QueryFieldCard(int player, CardLocation location, Span<byte> destination, int flag = 0xFFFFFF & ~(int)Query.ReasonCard, bool useCache = false) =>
            inner.QueryFieldCard(player, location, destination, flag, useCache);

        public int QueryCard(int player, int location, int sequence, Span<byte> destination, int flag = 0xFFFFFF & ~(int)Query.ReasonCard, bool useCache = false)
        {
            int len = inner.QueryCard(player, location, sequence, destination, flag, useCache);
            // 空槽返回 4 字节长度头（不含 flag int32）时折叠为 0，避免 Game.RefreshSingle 发出截断的 MSG_UPDATE_CARD 导致客户端 EndOfStreamException
            return len <= sizeof(int) ? 0 : len;
        }

        public int QueryFieldInfo(Span<byte> destination) => inner.QueryFieldInfo(destination);
        public int PreloadScript(string scriptName) => inner.PreloadScript(scriptName);
        public void End() => inner.End();
        public void Dispose() => inner.Dispose();
    }
}
