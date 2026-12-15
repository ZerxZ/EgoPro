using System.Collections.Frozen;
using EgoPro.Cards;
using YGOProSharp.Abstractions.Ocg;
using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Duel;

/// <summary>仅为本次离线对局重新读取一个已确认客户端。禁止从多个目录拼接脚本和卡片数据。</summary>
public sealed class LocalDuelSource
{
    internal string Client { get; }
    public IReadOnlyList<CardData> Cards { get; }
    public IReadOnlySet<int> Selected { get; }
    public IScriptProvider Scripts { get; }
    private readonly LocalEffectText _effects;
    private readonly IReadOnlyDictionary<int, CardData> _byId;
    public CardData? Card(int id) => _byId.GetValueOrDefault(id);

    private LocalDuelSource(string client, IReadOnlyList<CardData> cards, HashSet<int> selected, IScriptProvider scripts,
        LocalEffectText effects, IReadOnlyDictionary<int, CardData> byId)
    {
        Client = client;
        Cards = cards;
        Selected = selected.ToFrozenSet();
        Scripts = scripts;
        _effects = effects;
        _byId = byId;
    }

    public IReadOnlyList<string> EffectStrings(int code) => _effects.Get(code);

    public static LocalDuelSource Load(string client, string path, IReadOnlyList<CardData> cards,
        IEnumerable<int> selected, CancellationToken token = default, IReadOnlyDictionary<int, long>? series = null)
    {
        token.ThrowIfCancellationRequested();
        var source = LocalClientFiles.Resolve(client, path);
        var ids = new HashSet<int>();
        int count = 0;
        foreach (int id in selected)
        {
            token.ThrowIfCancellationRequested();
            if (++count > 4 * (60 + 15 + 15) || id <= 0) throw new InvalidDataException("本局卡号或张数无效");
            ids.Add(id);
        }

        var effects = new LocalEffectText(ids);
        var pool = LocalCardDatabase.LoadForPlay(source.Database, effects, token);
        var byId = pool.ToDictionary(c => c.Id);
        var mounted = cards.Where(c => ids.Contains(c.Id)).ToDictionary(c => c.Id);
        var required = new HashSet<int>();
        foreach (int id in ids)
        {
            if (!mounted.TryGetValue(id, out var before) || !byId.TryGetValue(id, out var card) ||
                LocalCardDatabase.IsToken(card) || !SameRules(before, card) ||
                card.Setcode != (series?.GetValueOrDefault(id, before.Setcode) ?? before.Setcode))
                throw new InvalidDataException($"卡片 {id} 与所选客户端的卡库不符，请重新加载或调整来源");

            // Native/ygopro-core 以 get_original_code() 注册异画，再按原卡类型判断是否加载脚本。
            int code = card.AlsoCode > 0 ? card.AlsoCode : id;
            if (!byId.TryGetValue(code, out var original) || LocalCardDatabase.IsToken(original) ||
                NeedsScript(card) != NeedsScript(original))
                throw new InvalidDataException($"卡片 {id} 缺少可用的原卡数据");
            if (NeedsScript(card)) required.Add(code);
        }

        var scripts = LocalDuelScripts.Load(source, byId, required, token);
        return new LocalDuelSource(source.Client, pool, ids, scripts, effects, byId);
    }

    internal static bool NeedsScript(CardData card) =>
        (card.Type & (int)CardType.Normal) == 0 || (card.Type & (int)CardType.Pendulum) != 0;

    // 不要求不同语言包卡文逐字相同，但参与规则判断的字段必须一致。
    private static bool SameRules(CardData a, CardData b) =>
        a.AlsoCode == b.AlsoCode && a.Type == b.Type && a.Level == b.Level &&
        a.Race == b.Race && a.Attribute == b.Attribute && a.Atk == b.Atk && a.Def == b.Def &&
        a.LeftScale == b.LeftScale && a.RightScale == b.RightScale && a.LinkMarkers == b.LinkMarkers;
}
