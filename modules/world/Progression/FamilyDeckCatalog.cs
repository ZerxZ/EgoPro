using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Globalization;
using EgoPro.Decks;
using EgoPro.Domain;

namespace EgoPro.World;

internal sealed record FamilyDeckPlan(
    Deck Original,
    Deck Suggested,
    IReadOnlyList<int> Hand,
    int OutCode,
    int InCode);

internal sealed class FamilyDeckCatalog
{
    private const int MainSize = 40;
    private const int ExtraLimit = 15;
    private const int GroupLimit = 3;
    private const int SampleHandSize = 5;

    private readonly record struct CardRule(int Id, string NameKey, int Limit, bool Extra, int AlsoCode);

    private readonly Dictionary<int, CardRule> _cards = [];
    private readonly Deck[] _presets;
    private readonly Dictionary<int, int> _presetFrequency = [];
    private readonly int[] _orderedMainPool;
    private readonly Deck _fallbackMeta;
    private readonly string _originalId;
    private readonly string _suggestedId;
    private readonly ConcurrentDictionary<int, FamilyDeckPlan?> _cache = new();

    public FamilyDeckCatalog(StoryPack pack, DraftPool? storyCards, FrozenSet<int> fallbackMainCards)
    {
        if (storyCards != null)
        {
            foreach (var card in storyCards.PackageCards)
            {
                if (card.Id <= 0 || card.AlsoCode < 0 || card.AlsoCode == card.Id) continue;
                string nameKey = string.IsNullOrWhiteSpace(card.Name)
                    ? $"#{card.Id}"
                    : card.Name.Trim().Normalize();
                int limit = Math.Clamp(card.Limit, 0, GroupLimit);
                _cards[card.Id] = new CardRule(card.Id, nameKey, limit, card.Extra, card.AlsoCode);
            }
        }
        else
        {
            var blockedExtra = new HashSet<int>();
            foreach (var deck in pack.PlayDecks)
                if (deck?.Extra != null) blockedExtra.UnionWith(deck.Extra);

            foreach (var deck in pack.ShopDecks)
            {
                if (deck?.Extra == null) continue;
                foreach (int id in deck.Extra)
                {
                    if (id > 0 && !fallbackMainCards.Contains(id))
                        _cards.TryAdd(id, new CardRule(id, id.ToString(CultureInfo.InvariantCulture), GroupLimit, Extra: true, 0));
                }
            }

            foreach (int id in fallbackMainCards)
            {
                if (id > 0 && !blockedExtra.Contains(id))
                    _cards.TryAdd(id, new CardRule(id, id.ToString(CultureInfo.InvariantCulture), GroupLimit, Extra: false, 0));
            }
        }

        _presets = pack.ShopDecks.Concat(pack.PlayDecks)
            .Where(d => d is { Main: not null, Extra: not null })
            .DistinctBy(d => d.Id, StringComparer.Ordinal)
            .Where(d => IsLegalDeck(d.Main, d.Extra))
            .ToArray();

        foreach (var preset in _presets)
        {
            foreach (int id in preset.Main.Distinct())
                _presetFrequency[id] = _presetFrequency.GetValueOrDefault(id) + 1;
        }

        _orderedMainPool = _cards.Values
            .Where(c => !c.Extra && c.Limit >= 1)
            .Select(c => c.Id)
            .OrderByDescending(id => _presetFrequency.GetValueOrDefault(id))
            .ThenBy(id => id)
            .ToArray();

        _fallbackMeta = _presets.FirstOrDefault()
            ?? pack.Decks.FirstOrDefault(d => d != null)
            ?? new Deck("family", "Family", "", "", "#38BDF8", 0, [], [], []);

        var reserved = pack.PlayDecks
            .Where(d => !string.IsNullOrWhiteSpace(d?.Id))
            .Select(d => d.Id)
            .ToHashSet(StringComparer.Ordinal);
        _originalId = UniqueAsciiId("family:original", reserved);
        reserved.Add(_originalId);
        _suggestedId = UniqueAsciiId("family:suggested", reserved);
    }

    public FamilyDeckPlan? Resolve(int keepsake) =>
        keepsake > 0 ? _cache.GetOrAdd(keepsake, Build) : null;

    private FamilyDeckPlan? Build(int keepsake)
    {
        if (!_cards.TryGetValue(keepsake, out var keepsakeRule) || keepsakeRule.Extra || keepsakeRule.Limit < 1)
            return null;

        var matchingPresets = _presets
            .Select((deck, index) => (Deck: deck, Index: index, Copies: deck.Main.Count(c => c == keepsake)))
            .Where(x => x.Copies > 0)
            .OrderByDescending(x => x.Deck.Cover == keepsake)
            .ThenByDescending(x => x.Copies)
            .ThenBy(x => x.Index);

        foreach (var (preset, _, _) in matchingPresets)
        {
            int[] originalMain = [.. preset.Main];
            int[] extra = [.. preset.Extra];
            if (TryFindSwap(originalMain, extra, keepsake, preset.Cover, out var suggestedMain, out int outCode, out int inCode))
                return CreatePlan(preset, originalMain, extra, suggestedMain, keepsake, outCode, inCode);
        }

        foreach (var preset in _presets)
        {
            if (TryAdaptPreset(preset, keepsake, out var plan))
                return plan;
        }

        return SynthesizeFromPool(keepsake, keepsakeRule);
    }

    private bool TryAdaptPreset(Deck preset, int keepsake, out FamilyDeckPlan? plan)
    {
        plan = null;
        uint seed = ComputeSeed(preset.Main, keepsake);
        var counts = CountByCode(preset.Main);
        int[] replaceCandidates = counts.Keys
            .Where(c => c != keepsake)
            .OrderBy(c => c == preset.Cover)
            .ThenBy(c => counts[c])
            .ThenBy(c => Mix(seed ^ (uint)c))
            .ThenBy(c => c)
            .ToArray();

        int[] extra = [.. preset.Extra];
        foreach (int replaceCode in replaceCandidates)
        {
            int replaceIndex = Array.LastIndexOf(preset.Main, replaceCode);
            if (replaceIndex < 0) continue;

            int[] adaptedMain = [.. preset.Main];
            adaptedMain[replaceIndex] = keepsake;
            if (!IsLegalDeck(adaptedMain, extra)) continue;

            if (TryFindSwap(adaptedMain, extra, keepsake, preset.Cover, out var suggestedMain, out int outCode, out int inCode))
            {
                plan = CreatePlan(preset, adaptedMain, extra, suggestedMain, keepsake, outCode, inCode);
                return true;
            }
        }

        return false;
    }

    private FamilyDeckPlan? SynthesizeFromPool(int keepsake, CardRule keepsakeRule)
    {
        if (_orderedMainPool.Length == 0) return null;

        var quota = new DeckQuota();
        if (!quota.TryAdd(keepsakeRule)) return null;

        var main = new List<int>(MainSize) { keepsake };
        uint seed = Mix(0x9e3779b9u ^ (uint)keepsake);
        int[] candidates = _orderedMainPool
            .Where(id => id != keepsake)
            .OrderByDescending(id => _presetFrequency.GetValueOrDefault(id))
            .ThenBy(id => Mix(seed ^ (uint)id))
            .ThenBy(id => id)
            .ToArray();

        for (int pass = 0; pass < GroupLimit && main.Count < MainSize; pass++)
        {
            foreach (int id in candidates)
            {
                if (!quota.TryAdd(_cards[id])) continue;
                main.Add(id);
                if (main.Count == MainSize) break;
            }
        }

        while (main.Count < MainSize && quota.TryAdd(keepsakeRule))
            main.Add(keepsake);

        if (main.Count != MainSize) return null;

        int[] originalMain = [.. main];
        int[] extra = [];
        if (!IsLegalDeck(originalMain, extra)) return null;

        return TryFindSwap(originalMain, extra, keepsake, keepsake, out var suggestedMain, out int outCode, out int inCode)
            ? CreatePlan(_fallbackMeta, originalMain, extra, suggestedMain, keepsake, outCode, inCode)
            : null;
    }

    private bool TryFindSwap(
        int[] main,
        int[] extra,
        int keepsake,
        int preferredCover,
        out int[] suggestedMain,
        out int outCode,
        out int inCode)
    {
        uint seed = ComputeSeed(main, keepsake);
        var mainCounts = CountByCode(main);

        int[] outCandidates = mainCounts.Keys
            .Where(code => code != keepsake)
            .OrderBy(code => mainCounts[code])
            .ThenBy(code => code == preferredCover)
            .ThenBy(code => Mix(seed ^ (uint)code))
            .ThenBy(code => code)
            .ToArray();

        uint inSeed = seed ^ 0x85ebca6bu;
        int[] inCandidates = _orderedMainPool
            .OrderBy(code => code == keepsake)
            .ThenBy(code => mainCounts.GetValueOrDefault(code))
            .ThenByDescending(code => _presetFrequency.GetValueOrDefault(code))
            .ThenBy(code => Mix(inSeed ^ (uint)code))
            .ThenBy(code => code)
            .ToArray();

        foreach (int candidateOut in outCandidates)
        {
            int swapIndex = Array.LastIndexOf(main, candidateOut);
            if (swapIndex < 0) continue;

            foreach (int candidateIn in inCandidates)
            {
                if (candidateIn == candidateOut) continue;

                int[] nextMain = [.. main];
                nextMain[swapIndex] = candidateIn;
                if (!IsLegalDeck(nextMain, extra)) continue;

                suggestedMain = nextMain;
                outCode = candidateOut;
                inCode = candidateIn;
                return true;
            }
        }

        suggestedMain = [];
        outCode = 0;
        inCode = 0;
        return false;
    }

    private FamilyDeckPlan CreatePlan(
        Deck template,
        int[] originalMain,
        int[] extra,
        int[] suggestedMain,
        int keepsake,
        int outCode,
        int inCode)
    {
        var original = template with
        {
            Id = _originalId,
            Cover = keepsake,
            Main = originalMain,
            Extra = extra,
            RivalDeckIds = []
        };
        var suggested = template with
        {
            Id = _suggestedId,
            Cover = keepsake,
            Main = suggestedMain,
            Extra = [.. extra],
            RivalDeckIds = []
        };
        var hand = BuildSampleHand(originalMain, keepsake, outCode);
        return new FamilyDeckPlan(original, suggested, hand, outCode, inCode);
    }

    private static IReadOnlyList<int> BuildSampleHand(int[] main, int keepsake, int outCode)
    {
        uint seed = ComputeSeed(main, keepsake ^ outCode);
        var others = main
            .Where(code => code != keepsake && code != outCode)
            .Distinct()
            .OrderBy(code => Mix(seed ^ (uint)code))
            .ThenBy(code => code)
            .ToList();

        var hand = new List<int>(SampleHandSize) { keepsake, outCode };
        foreach (int code in others)
        {
            hand.Add(code);
            if (hand.Count == SampleHandSize) break;
        }
        return Array.AsReadOnly(hand.ToArray());
    }

    private bool IsLegalDeck(IReadOnlyList<int> main, IReadOnlyList<int> extra)
    {
        if (main.Count != MainSize || extra.Count > ExtraLimit) return false;
        var quota = new DeckQuota();
        foreach (int id in main)
        {
            if (!_cards.TryGetValue(id, out var rule) || rule.Extra || !quota.TryAdd(rule))
                return false;
        }
        foreach (int id in extra)
        {
            if (!_cards.TryGetValue(id, out var rule) || !rule.Extra || !quota.TryAdd(rule))
                return false;
        }
        return true;
    }

    private sealed class DeckQuota
    {
        private readonly Dictionary<int, int> _copies = [];
        private readonly Dictionary<int, int> _codes = [];
        private readonly Dictionary<string, int> _names = new(StringComparer.OrdinalIgnoreCase);

        public bool TryAdd(CardRule rule)
        {
            if (rule.Limit < 1) return false;
            int nextCopies = _copies.GetValueOrDefault(rule.Id) + 1;
            if (nextCopies > rule.Limit) return false;

            int nextCode = _codes.GetValueOrDefault(rule.Id) + 1;
            if (nextCode > GroupLimit) return false;

            int nextAlso = 0;
            if (rule.AlsoCode > 0)
            {
                nextAlso = _codes.GetValueOrDefault(rule.AlsoCode) + 1;
                if (nextAlso > GroupLimit) return false;
            }

            int nextName = _names.GetValueOrDefault(rule.NameKey) + 1;
            if (nextName > GroupLimit) return false;

            _copies[rule.Id] = nextCopies;
            _codes[rule.Id] = nextCode;
            if (rule.AlsoCode > 0) _codes[rule.AlsoCode] = nextAlso;
            _names[rule.NameKey] = nextName;
            return true;
        }
    }

    private static Dictionary<int, int> CountByCode(IReadOnlyList<int> cards)
    {
        var counts = new Dictionary<int, int>();
        foreach (int code in cards)
            counts[code] = counts.GetValueOrDefault(code) + 1;
        return counts;
    }

    private static string UniqueAsciiId(string preferred, IReadOnlySet<string> reserved)
    {
        if (!reserved.Contains(preferred)) return preferred;
        for (int suffix = 2; ; suffix++)
        {
            string candidate = $"{preferred}_{suffix.ToString(CultureInfo.InvariantCulture)}";
            if (!reserved.Contains(candidate)) return candidate;
        }
    }

    private static uint ComputeSeed(IReadOnlyList<int> cards, int salt)
    {
        uint seed = Mix(0x9e3779b9u ^ (uint)salt);
        foreach (int card in cards)
            seed = Mix(seed ^ (uint)card);
        return seed;
    }

    private static uint Mix(uint value)
    {
        value ^= value >> 16;
        value *= 0x7feb352du;
        value ^= value >> 15;
        value *= 0x846ca68bu;
        value ^= value >> 16;
        return value;
    }
}
