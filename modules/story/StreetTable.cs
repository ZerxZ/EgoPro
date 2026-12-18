using EgoPro.Cards;
using EgoPro.Decks;
using EgoPro.Domain;
using EgoPro.World;

namespace EgoPro.Journey;

/// <summary>借组与自组使用同一位宿敌。自组总是取本档已保存的配方，含本地卡时另验当前卡库。</summary>
public sealed class StreetTable
{
    internal enum Entry { Loan, Personal, Local }

    private readonly Campaign _campaign;
    private readonly Guid _profile;
    private readonly Deck _starter;
    public StreetChallenge Task { get; }
    public Rival Rival { get; }
    public Deck Loan { get; }
    public Deck Personal => Recipe(Owner());
    public DraftPool PersonalPool { get; private set; }
    public Deck Opponent { get; }
    public int? Earned { get; private set; }
    public Round? Active { get; private set; }

    internal StreetTable(StoryPack pack, StreetChallenge task, Campaign campaign)
    {
        var player = campaign.Current ?? throw new CampaignException("error.no_profile");
        _campaign = campaign;
        _profile = player.Id;
        _starter = pack.Decks.Single(d => d.Id == player.DeckId);
        PersonalPool = StoryStock.RestorePool(campaign.StoryCards, player.StoryDeck);
        Task = task;
        Rival = pack.Rivals.Single(r => r.Id == task.RivalId);
        Loan = pack.FreeDecks.Single(d => d.Id == task.DeckId);
        Opponent = pack.Decks.Single(d => d.Id == player.RivalDecks[Rival.Id]);
    }

    public static DraftPool BuildPool(CardBook cards) =>
        new(CardCatalog.InDeckOrder(cards.All.Where(c => c.AddonId == null)).Select((card, index) =>
            new DraftCard(card.Id, card.Name, card.Limit, CardBook.IsExtra(card), card.AlsoCode, index)));

    private Duelist Owner() => _campaign.Current is { } player && player.Id == _profile
        ? player : throw new CampaignException("error.stale");

    private Deck Recipe(Duelist player) => StoryStock.Recipe(_starter, player);

    public DeckDraft EditPersonal() => Edit(PersonalPool, verify: false);

    public DeckDraft EditPersonal(DraftPool pool) => Edit(pool, verify: true);

    private DeckDraft Edit(DraftPool pool, bool verify)
    {
        if (Active != null) throw new CampaignException("error.intent");
        var player = Owner();
        if (verify)
        {
            if (player.StoryDeck is not { } deck) StoryStock.RequireBase(_campaign.StoryCards, pool);
            else if (StoryStock.Check(new SavedDeck(_starter.Id, _starter.Main, _starter.Extra),
                player, deck, _campaign.StoryCards, pool) is { } problem) throw new CampaignException(problem);
        }
        return new DeckDraft(Recipe(player), pool,
            player.StoryDeck?.Side, player.StoryDeck?.Pickups, arrangePreset: player.StoryDeck == null);
    }

    public void SavePersonal(DeckDraft draft) => SavePersonal(draft, _campaign.StoryCards);

    public void SavePersonal(DeckDraft draft, DraftPool pool)
    {
        if (Active != null) throw new CampaignException("error.intent");
        var saved = _campaign.SaveStoryDeck(_profile, draft, pool);
        PersonalPool = StoryStock.RestorePool(_campaign.StoryCards, saved.StoryDeck);
        draft.MarkSaved(Recipe(saved));
    }

    public void Borrow() => Begin(Loan, Entry.Loan);

    public void StartPersonal() => StartPersonal(_campaign.StoryCards);

    public void StartPersonal(DraftPool pool)
    {
        var draft = EditPersonal(pool);
        if (!StoryStock.For(_starter, Owner(), draft).CanPlay) throw new CampaignException("error.story_missing");
        Begin(draft.Source, draft.HasExternal ? Entry.Local : Entry.Personal);
    }

    private void Begin(Deck player, Entry entry)
    {
        if (Active != null) throw new CampaignException("error.intent");
        Owner();
        Earned = null;
        Active = new Round(this, player, entry);
    }

    public void Return() => Active = null;

    /// <summary>每次开局单独持有终场回执。写入失败时只能重试原结果。</summary>
    public sealed class Round
    {
        private readonly StreetTable _table;
        private readonly Entry _entry;
        private (string Session, ChallengeOutcome Outcome, int Turns)? _result;
        public Deck Player { get; }
        public bool Personal => _entry != Entry.Loan;
        public bool Local => _entry == Entry.Local;
        internal Round(StreetTable table, Deck player, Entry entry)
        {
            _table = table;
            Player = player;
            _entry = entry;
        }
        public bool Ended => _result.HasValue;
        public bool NeedsSave => _table.Active == this && Ended && !_table.Earned.HasValue;
        public bool Matches(string player, string opponent) =>
            _table.Active == this && !Ended && player == Player.Id && opponent == _table.Opponent.Id;

        public void Finish(string session, ChallengeOutcome outcome, int turns)
        {
            if (_table.Active != this || Ended) throw new CampaignException("error.stale");
            _result = (session, outcome, turns);
            Save();
        }

        public void Save()
        {
            if (_result is not { } result || !NeedsSave) throw new CampaignException("error.intent");
            var campaign = _table._campaign;
            var player = campaign.Current ?? throw new CampaignException("error.no_profile");
            var saved = campaign.RecordChallenge(_table._profile, _table.Task.Id,
                result.Session, result.Outcome, result.Turns, Personal, Local, _table.Rival.Id);
            _table.Earned = saved.Dp - player.Dp;
        }
    }
}
