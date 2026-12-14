using EgoPro.Cards;
using EgoPro.Domain;
using EgoPro.Economy;
using EgoPro.Decks;
using EgoPro.Profiles;
using EgoPro.World;

namespace EgoPro.Journey;

public enum Page { Title, Profiles, Registration, Dialogue, Draft, City, Practice, Rest, Letter }

/// <summary>一次运行中的页面与意图。只有 World 有权写入档案。</summary>
public sealed class Prologue(StoryPack pack, CardBook cards, string directory)
{
    private readonly Campaign _campaign = new(pack, directory);
    private string _name = pack.Texts["profile.default"];
    private EraGender _gender = EraGender.Genderless;
    private readonly Reading _reading = new(pack);
    private int[] _hand = [];
    public long Revision { get; private set; }
    public Page Screen { get; private set; } = Page.Title;
    public Duelist? Current => _campaign.Current;
    public Duelist[] Profiles => _campaign.List();
    public StoryPack Pack => pack;
    public CardBook Cards => cards;
    public string Name => Current?.Name ?? _name;
    public EraGender Gender => Current?.Gender ?? _gender;
    public IReadOnlyList<int> Hand => Array.AsReadOnly(_hand);
    public Reading Dialogue => _reading;
    public bool CanWrite => ChapterSummary.AllClues(pack, Current);
    public bool CanAfford(Activity activity) => new Balance(Current!.Dp, activity.DpChange).CanSettle;
    public Deck ActiveDeck => pack.Decks.First(d => d.Id == Current!.DeckId);

    public void Act(long revision, string action, string value = "", string gender = "")
    {
        if (revision != Revision) throw new CampaignException("error.stale");
        var next = (Screen, action) switch
        {
            (Page.Title, "new") => Begin(),
            (Page.Title, "profiles") => Page.Profiles,
            (Page.Title or Page.Profiles, "resume") => Resume(value),
            (Page.Profiles or Page.Registration, "back") => Page.Title,
            (Page.Registration, "register") => Register(value, gender),
            (Page.Dialogue, "advance") => FinishLine(),
            (Page.Dialogue, "skip") => FinishLine(skip: true),
            (Page.Dialogue, "back") => _reading.Activity == null && _reading.Scene == "intro" ? Page.Registration : Page.City,
            (Page.Draft, "back") => Page.Registration,
            (Page.Draft, "choose") => Choose(value),
            (Page.City, "visit") => Preview(value),
            (Page.City, "letter") => Letter(),
            (Page.Letter, "reply") => SendLetter(value),
            (Page.Letter, "back") => Page.City,
            (Page.City, "rest") => Page.Rest,
            (Page.Rest, "confirm") => Sleep(),
            (Page.City, "back") => Leave(),
            (Page.City or Page.Practice, "practice") => Draw(),
            (Page.Rest or Page.Practice, "back") => Page.City,
            _ => throw new CampaignException("error.intent")
        };
        Screen = next;
        Revision++;
    }

    private Page Begin()
    {
        _name = pack.Texts["profile.default"];
        _gender = EraGender.Genderless;
        return Page.Registration;
    }

    private Page Register(string name, string gender)
    {
        var normalized = DuelistName.Normalize(name) ?? throw new CampaignException("error.name");
        if (!Enum.TryParse<EraGender>(gender, true, out var selected) || !Enum.IsDefined(selected)
            || selected.ToString().ToLowerInvariant() != gender) throw new CampaignException("error.gender");
        _name = normalized;
        _gender = selected;
        return _reading.Open("intro");
    }

    private Page Resume(string id)
    {
        if (!Guid.TryParseExact(id, "N", out var guid)) throw new CampaignException("error.profile");
        _campaign.Resume(guid);
        return Page.City;
    }

    private Page Choose(string id)
    {
        _campaign.Create(_name, _gender, id);
        return _reading.Open("arrival");
    }

    private Page Preview(string id)
    {
        var activity = pack.Activities.FirstOrDefault(x => x.Id == id) ?? throw new CampaignException("error.activity");
        var player = Current!;
        if (player.CompletedToday.Contains(id)) throw new CampaignException("error.completed");
        if (!CanAfford(activity)) throw new CampaignException("error.dp");
        return _reading.Open(activity.Scene, activity);
    }

    private Page FinishLine(bool skip = false)
    {
        if (skip && _reading.Activity != null) throw new CampaignException("error.intent");
        if (!skip && _reading.Next()) return Page.Dialogue;
        if (_reading.Activity is { } activity) _campaign.Visit(activity.Id);
        return _reading.Activity == null && _reading.Scene == "intro" ? Page.Draft : Page.City;
    }

    private Page Letter()
    {
        if (!CanWrite) throw new CampaignException("error.reply");
        string sent = Current!.ReplyId;
        if (sent.Length == 0) return Page.Letter;
        return _reading.Open(pack.Replies.Single(r => r.Id == sent).Scene);
    }

    private Page SendLetter(string id)
    {
        _campaign.SubmitReply(id);
        return Letter();
    }

    private Page Draw()
    {
        _hand = PracticeHand.Deal(ActiveDeck, Random.Shared);
        return Page.Practice;
    }

    private Page Sleep()
    {
        _campaign.NextDay();
        return Page.City;
    }

    private Page Leave()
    {
        _hand = [];
        _campaign.Close();
        return Page.Title;
    }
}
