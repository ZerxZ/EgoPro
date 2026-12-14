using EgoPro.Content.Schema;
using EgoPro.Domain;
using Lua;

namespace EgoPro.Content;

internal static class DealRule
{
    public const string Path = "scripts/deal.ers";

    public static async Task<Deck[]> AssignAsync(IReadOnlyList<DeckConfig> configs, string source)
    {
        try
        {
            using var vm = ScriptSandbox.Open();
            var (_, result) = await vm.ExecuteAsync(source, Path, strictFileSeparation: true);
            var choose = result.Single().Read<LuaTable>()["rival_index"].Read<LuaFunction>();
            var decks = new Deck[configs.Count];
            for (int selected = 0; selected < configs.Count; selected++)
            {
                var deck = configs[selected];
                var assigned = new HashSet<int> { selected };
                var others = new string[configs.Count - 1];
                for (int seat = 0; seat < others.Length; seat++)
                {
                    var value = (await vm.CallAsync(choose, [selected, seat], Path)).Single();
                    if (!value.TryRead<double>(out var n) || !double.IsInteger(n) || n < 0 ||
                        n >= configs.Count || !assigned.Add((int)n))
                        throw new InvalidDataException($"卡组 {deck.Key} 的宿敌分配越界或重复");
                    others[seat] = configs[(int)n].Key;
                }
                decks[selected] = deck.ToDeck(others);
            }
            return decks;
        }
        catch (Exception e)
        {
            throw new InvalidDataException($"{Path} {e.Message}", e);
        }
    }
}
