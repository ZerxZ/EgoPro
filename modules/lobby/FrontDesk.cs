using EgoPro.Domain;
using EgoPro.Decks;
using EgoPro.Economy;
using EgoPro.Journey;

namespace EgoPro.Lobby;

// 大厅管理模式切换。进入故事后，行动和建档仍只经 Prologue。
public enum Area { Title, Home, Story, Conversation, Loadout, Workshop, Practice, Arena, Duel }

public sealed class FrontDesk
{
    private readonly Prologue story;
    public Prologue Story => story;
    public Area Area { get; private set; } = Area.Title;
    public long Revision { get; private set; }
    public HomeSelection Selection { get; }
    public Reception Reception { get; }
    public ArenaRoster Arena { get; }
    public FreeDecks Workshop { get; }
    public Deck? TrialDeck { get; private set; }
    public bool AutoChallenge { get; private set; }
    public bool LocalTrial { get; private set; }
    public StreetTable.Round? Borrowed => story.Table?.Active;
    public FamilyMatch? FamilyPractice { get; private set; }
    public Deck[] DuelDecks => FamilyPractice is { } family ? [.. family.Seats] :
        Borrowed is { } round ? [round.Player, story.Table!.Opponent] :
        TrialDeck is { } trial ? [trial, .. Workshop.Playable] : Workshop.Playable;
    private bool _shoppingForDraft;
    private bool _fromCardRoom;

    public FrontDesk(Prologue story, string directory)
    {
        this.story = story;
        Workshop = new(story, directory, () => Area == Area.Workshop);
        story.BindStoryDraft(Workshop.StoryDraft);
        Selection = new(story.Pack, directory, Workshop);
        Reception = new(story.Pack, directory);
        Arena = new(story.Pack, Workshop);
    }
    public IReadOnlyList<int> Hand { get; private set; } = [];
    public Duelist? Active
    {
        get
        {
            var slots = story.Profiles;
            return slots.FirstOrDefault(p => p.Id == Selection.Profile) ?? slots.FirstOrDefault();
        }
    }

    public void ConfigureShop(long revision, bool open, ShopAutomation settings)
    {
        if (revision != Revision || Area != Area.Story) throw new CampaignException("error.stale");
        story.ConfigureShop(story.Revision, open, settings);
        Revision++;
    }

    public void DecorateRoom(long revision, string room, RoomDesign design)
    {
        if (revision != Revision || Area != Area.Story) throw new CampaignException("error.stale");
        story.DecorateRoom(story.Revision, room, design);
        Revision++;
    }

    public void ChangeLease(long revision, string action, string tenant, int suite, long target = 0, int building = 0)
    {
        if (revision != Revision || Area != Area.Story) throw new CampaignException("error.stale");
        story.ChangeLease(story.Revision, action, tenant, suite, target, building);
        Revision++;
    }

    public void ScheduleStaff(long revision, IReadOnlyList<string> hired, IReadOnlyList<string> slots)
    {
        if (revision != Revision || Area != Area.Story) throw new CampaignException("error.stale");
        story.ScheduleStaff(story.Revision, hired, slots);
        Revision++;
    }

    public bool ProtectStoryCards => story.Current is { } player && Workshop.HasStoryDraft(player.Id);
    public IReadOnlyList<InquiryView> ShopInquiries => story.ShopInquiries;

    public void ManageEstate(long revision, string action, string id, string shop, int count)
    {
        if (revision != Revision || Area != Area.Story || story.Current == null)
            throw new CampaignException("error.stale");
        story.ManageEstate(story.Revision, action, id, shop, count, ProtectStoryCards);
        Revision++;
    }

    public void Act(long revision, string action, string value = "", string gender = "", Registration? registration = null)
    {
        if (revision != Revision) throw new CampaignException("error.stale");
        AutoChallenge = false;
        Area = Area switch
        {
            Area.Title when action == "enter" => Area.Home,
            Area.Home => Home(action, value),
            Area.Story when action == "family_tag" => StartFamilyPractice(),
            Area.Story when action == "deck_room" => EditAtHome(),
            Area.Story when action == "edit_story" && story.Screen == Page.Challenge && story.PersonalRoute => Workshop.OpenPersonal(),
            Area.Story when action is "borrow" or "personal" && story.Screen == Page.Challenge &&
                story.PersonalRoute == (action == "personal") && story.Table is { } table => StartChallenge(table),
            Area.Story => Play(action, value, gender, registration),
            Area.Conversation => Converse(action, value),
            Area.Loadout when action == "choose" => Equip(value),
            Area.Loadout when action == "edit" => Workshop.Open(value),
            Area.Loadout when action == "new_deck" => Workshop.OpenBlank(),
            Area.Workshop when Workshop.Personal => FromPersonal(action, value),
            Area.Workshop when action == "local_trial" => StartTrial(local: true),
            Area.Workshop when action == "duel" => StartTrial(local: false),
            Area.Duel when FamilyPractice != null && action == "back" => EndFamilyPractice(),
            Area.Duel when Borrowed != null => ReturnToTable(action),
            Area.Duel when action == "back" && TrialDeck != null => EndTrial(),
            Area.Workshop when action == "back" => Workshop.ReturnToLibrary(),
            Area.Practice when action == "practice" => Practice(),
            Area.Loadout or Area.Practice or Area.Arena or Area.Duel when action == "back" => Area.Home,
            _ => throw new CampaignException("error.intent")
        };
        Revision++;
    }

    // 仅由宿主从本页已读取的客户端目录解析文件，界面只提交条目 ID。
    public void OpenClientDeck(long revision, string id, string title, string ydk)
    {
        if (revision != Revision) throw new CampaignException("error.stale");
        if (Area != Area.Loadout) throw new CampaignException("error.intent");
        Area = Workshop.OpenClient(id, title, ydk);
        AutoChallenge = false;
        Revision++;
    }

    private Area StartFamilyPractice()
    {
        FamilyPractice = FamilyMatch.Start(story);
        return Area.Duel;
    }

    private Area EndFamilyPractice()
    {
        FamilyPractice = null;
        return Area.Story;
    }

    private Area StartChallenge(StreetTable table)
    {
        if (!story.PersonalRoute) table.Borrow();
        else if (story.Current?.StoryDeck is { External.IsEmpty: false })
        {
            // 读档后先恢复该角色的配方与卡库，由同一编辑器向玩家确认本局来源。
            var area = Workshop.OpenPersonal();
            AutoChallenge = Workshop.Current is { Dirty: false };
            return area;
        }
        else table.StartPersonal();
        return Area.Duel;
    }

    private Area EditAtHome()
    {
        story.Act(story.Revision, "deck_room");
        try
        {
            var area = Workshop.OpenPersonal();
            _fromCardRoom = true;
            return area;
        }
        catch
        {
            story.Act(story.Revision, "back");
            throw;
        }
    }

    private Area FromPersonal(string action, string value)
    {
        if (action is "shop" or "shop_pack" or "shop_box" or "shop_single")
        {
            story.Act(story.Revision, action, value);
            Workshop.ProtectShopDraft(story);
            _shoppingForDraft = true;
            Workshop.ClearSelection();
            return Area.Story;
        }
        if (action == "back")
        {
            Workshop.ClearSelection();
            if (_fromCardRoom) story.Act(story.Revision, "back");
            _fromCardRoom = false;
            return Area.Story;
        }
        if (action is not ("duel" or "local_trial") || Workshop.Current is not { Dirty: false } draft ||
            Workshop.Stock is not { CanPlay: true } || draft.HasExternal != (action == "local_trial"))
            throw new CampaignException("error.intent");
        Workshop.StartPersonal(story.Table!);
        _fromCardRoom = false;
        LocalTrial = draft.HasExternal;
        Workshop.ClearSelection();
        return Area.Duel;
    }

    private Area ReturnToTable(string action)
    {
        if (action == "retry_challenge") Borrowed!.Save();
        else if (action != "back") throw new CampaignException("error.intent");
        story.Table!.Return();
        LocalTrial = false;
        return Area.Story;
    }

    private Area Home(string action, string value)
    {
        switch (action)
        {
            case "back": return Area.Title;
            case "new" when story.Pack.Welcome != "":
                Reception.Greet(story.Pack.Welcome, story.Pack.Texts.GetValueOrDefault("home.contract", story.Pack.Id), null, register: true);
                return Area.Conversation;
            case "new" or "profiles" or "resume": return Play(action, value, "");
            case "loadout":
                Workshop.ClearSelection();
                return Area.Loadout;
            case "practice": return Practice();
            case "arena": return Area.Arena;
            case "duel": return Area.Duel;
            case "cast": Selection.Show(value.Split(',')); return Area.Home;
            case "talk":
                if (!Selection.Cast.Contains(value)) throw new CampaignException("error.intent");
                Reception.Talk(value, Active);
                return Area.Conversation;
            case "group": Reception.Meet(Selection.Cast, Active); return Area.Conversation;
            default: throw new CampaignException("error.intent");
        }
    }

    private Area Play(string action, string value, string gender, Registration? registration = null)
    {
        bool protectDraft = (action is "confirm" or "district_wait" ||
            action == "advance" && story.Screen == Page.Dialogue && story.Dialogue.RequiresSettlement) &&
            story.Current is { } player && Workshop.HasStoryDraft(player.Id);
        story.Act(story.Revision, action, value, gender, protectDraft, registration);
        if (action is "retail" or "browse_box" or "singles" or "district_meet" or "district_inquiry")
            Workshop.ProtectShopDraft(story);
        if (_shoppingForDraft && story.Screen == Page.Challenge)
        {
            _shoppingForDraft = false;
            return Workshop.OpenPersonal();
        }
        if (action is "resume" or "choose" && story.Current is { } current) Selection.Remember(current.Id);
        return story.Screen == Page.Title ? Area.Home : Area.Story;
    }

    private Area Converse(string action, string value)
    {
        if (action == "back")
        {
            Reception.Conversation.Close();
            return Area.Home;
        }
        if (Reception.Conversation.Handle(action, value)) return Area.Conversation;
        return Reception.RegisterAfter ? Play("new", "", "") : Area.Home;
    }

    // local_trial 只由桥接层确认本局来源后派发。临时编号不写入配方、观战名单或大厅偏好。
    private Area StartTrial(bool local)
    {
        if (Workshop.Current is not { } draft) throw new CampaignException("error.intent");
        if (!local && draft.HasExternal) throw new CampaignException("error.external_export");
        if (local && !draft.HasExternal) throw new CampaignException("error.intent");
        if (draft.Violations > 0) throw new CampaignException("error.rules_conflict");
        if (!(local ? draft.CanDraw : draft.CanPractice)) throw new CampaignException("error.draft_size");
        var source = draft.Source;
        var trial = source with
        {
            Id = "trial:" + Guid.NewGuid().ToString("N"),
            Name = story.Pack.Texts["recipe.trial"].Replace("{title}", source.Name),
            Main = [.. draft.Main], Extra = [.. draft.Extra], Cover = draft.Cover, RivalDeckIds = []
        };
        TrialDeck = trial;
        LocalTrial = local;
        return Area.Duel;
    }

    private Area EndTrial()
    {
        TrialDeck = null;
        LocalTrial = false;
        return Area.Workshop;
    }

    private Area Equip(string id)
    {
        Selection.Choose(id);
        return Area.Home;
    }

    private Area Practice()
    {
        Hand = PracticeHand.Deal(Selection.Deck, Random.Shared);
        return Area.Practice;
    }
}
