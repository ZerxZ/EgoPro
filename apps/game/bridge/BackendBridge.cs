using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Domain;
using EgoPro.Journey;
using EgoPro.Lobby;
using Godot;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge : Node
{
    [Signal] public delegate void ChangedEventHandler(Map model);
    [Signal] public delegate void RejectedEventHandler(string reason);

    private FrontDesk? _desk;
    private LocalCardMount? _localCards;
    private PackFiles? _files;
    private ArenaFeed? _arena;
    private readonly MatchClock _matchClock = new(TimeProvider.System);
    private string? _preferencesPath;

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationPaused) _matchClock.Suspended = true;
        if (what == NotificationApplicationResumed) _matchClock.Suspended = false;
    }

    public void Boot()
    {
        if (_desk?.Workshop.HasUnsavedDrafts == true)
        {
            Reject("error.reload_draft");
            return;
        }
        try
        {
            var files = new PackFiles();
            var pack = PackReader.Load(files.Sources);
            foreach (var member in pack.Residents)
                if (files.SceneArt(member.Portrait) == null)
                    throw new InvalidDataException($"缺少立绘 {member.Portrait}");
            var cards = new CardBook(files.Sources, pack.PlayDecks, pack.Residents);
            foreach (int id in cards.AddonCards)
            {
                if (!ResourceLoader.Exists(Presenter.CardArt(cards, id)))
                    throw new InvalidDataException($"缺少卡图 {id}");
                if (cards.FullArt(id) is { } print &&
                    files.SceneArt(print.FullPortrait) != CardPreview.FullPath(cards[id], print.FullPortrait))
                    throw new InvalidDataException($"扩展怪兽 {id} 同包内缺少全身立绘 {print.FullPortrait}");
            }
            var directory = System.Environment.GetEnvironmentVariable("EGOPRO_GAME_SLOTS");
            if (string.IsNullOrWhiteSpace(directory))
                directory = ProjectSettings.GlobalizePath("user://profiles");
            var desk = new FrontDesk(new Prologue(pack, cards, directory), directory);
            if (_desk?.Area == Area.Home) desk.Act(0, "enter");
            var model = LobbyPresenter.Build(desk, files);
            var settings = DisplayPreferences.Read(directory);
            model["display"] = new Map
            {
                ["card_frame"] = settings.Frame, ["card_foil"] = settings.Foil,
                ["sleeve_id"] = settings.Sleeve, ["fast_duel_motion"] = settings.FastDuelMotion,
                ["sleeves"] = new Map { ["tide"] = PackFiles.Root + "art/scenes/tide_sleeve.png", ["astral"] = CardPreview.Trim },
                ["reduce_motion"] = settings.ReduceMotion, ["card_trim"] = CardPreview.Trim
            };
            _preferencesPath = directory;
            _localCards?.Close();
            _localCards = OS.GetName() switch
            {
                "Android" => new(directory, true),
                "Windows" or "Linux" or "macOS" or "FreeBSD" or "NetBSD" or "OpenBSD" or "BSD" => new(directory, false),
                _ => null
            };
            StopDuel();
            _arena?.Dispose();
            _arena = null;
            _files = files;
            _desk = desk;
            EmitSignal(SignalName.Changed, model);
        }
        catch (Exception ex)
        {
            if (_desk == null) GD.PushError(ex.ToString());
            EmitSignal(SignalName.Rejected, ex.Message);
        }
    }

    public void Dispatch(long revision, string action, Map data)
    {
        if (_desk == null || _files == null) return;
        try
        {
            if (revision != _desk.Revision) throw new CampaignException("error.stale");
            if (action == "duel_motion")
            {
                if (_desk.Area != Area.Duel || _preferencesPath is null) throw new CampaignException("error.intent");
                var updated = DisplayPreferences.Read(_preferencesPath) with { FastDuelMotion = FastMotion() };
                updated.Write(_preferencesPath);
                return;
            }
            if (action == "display" && _preferencesPath is not null && _desk.Area is Area.Title or Area.Home or Area.Practice or Area.Workshop or Area.Story)
            {
                var current = DisplayPreferences.Read(_preferencesPath);
                var frame = Field("card_frame");
                var sleeve = data.ContainsKey("sleeve_id") ? Field("sleeve_id") : current.Sleeve;
                if (!DisplayPreferences.Recognized(frame) || !DisplayPreferences.KnownSleeve(sleeve))
                    throw new CampaignException("error.intent");
                new DisplayPreferences(frame, data["card_foil"].AsBool(), data["reduce_motion"].AsBool(),
                    sleeve, FastMotion(current.FastDuelMotion)).Write(_preferencesPath);
                return;
            }
            if (_desk.Area == Area.Home && action == "reload") { Boot(); return; }
            bool FastMotion(bool? fallback = null)
            {
                if (!data.TryGetValue("fast_duel_motion", out var flag))
                    return fallback ?? throw new CampaignException("error.intent");
                if (flag.VariantType != Variant.Type.Bool) throw new CampaignException("error.intent");
                return flag.AsBool();
            }
            string Field(string key) => data.TryGetValue(key, out var v) ? v.AsString() : "";
            string value = action switch
            {
                "register" => Field("name"),
                "resume" or "talk" or "reply" => Field("id"),
                "cast" => Field("ids"),
                "choose" or "edit" => Field("deck_id"),
                "visit" => Field("activity"),
                _ => ""
            };
            _desk.Act(revision, action, value, Field("gender"));
            if (_desk.Area != Area.Workshop) _localCards?.Cancel();
            if (_desk.Area != Area.Arena) _arena?.Stop();
            if (_desk.Area != Area.Duel) StopDuel();
            var next = action == "cast" && _desk.Area == Area.Home
                ? LobbyPresenter.CastUpdate(_desk)
                : LobbyPresenter.Build(_desk, _files);
            EmitSignal(SignalName.Changed, next);
        }
        catch (CampaignException ex) { Reject(ex.Key); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            GD.PushWarning(ex.Message);
            Reject("error.io");
        }
    }

    private void Reject(string key) =>
        EmitSignal(SignalName.Rejected, _desk!.Story.Pack.Texts.GetValueOrDefault(key, key));

    public override void _ExitTree()
    {
        _localCards?.Close();
        StopDuel();
        _arena?.Dispose();
    }
}
