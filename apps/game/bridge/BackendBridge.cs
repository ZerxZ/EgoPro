using EgoPro.Cards;
using EgoPro.Content;
using EgoPro.Duel;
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
    private readonly LocalRecipeShelf _localRecipes = new();
    private readonly LoadoutCatalog _loadout = new();
    private readonly LocalTrialSetup _trialSetup = new();
    private LocalDuelSource? _trialSource;
    private long? _authorizedTrial;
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
            var (pack, cards) = files.ReadPack();
            files.ValidateStageArt(pack);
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
            var desk = new FrontDesk(new Prologue(pack, cards, directory, allowTestFunds: OS.IsDebugBuild()), directory);
            if (_desk?.Area == Area.Home) desk.Act(0, "enter");
            var model = LobbyPresenter.Build(desk, files);
            var settings = DisplayPreferences.Read(directory, files.ThemeIds);
            var themes = new Godot.Collections.Array<Map>();
            foreach (var theme in files.Themes)
                themes.Add(new Map
                {
                    ["id"] = theme.Id, ["name"] = theme.Name, ["accent"] = theme.Accent,
                    ["base"] = theme.Base, ["gold"] = theme.Gold
                });
            model["display"] = new Map
            {
                ["ui_themes"] = themes, ["ui_theme"] = settings.UiTheme, ["ui_custom"] = settings.UiCustom,
                ["card_frame"] = settings.Frame, ["card_foil"] = settings.Foil,
                ["sound_effects"] = settings.SoundEffects, ["duel_music_muted"] = !settings.DuelMusic,
                ["local_art_windows"] = LoadArtWindows(directory),
                ["sleeve_id"] = settings.Sleeve, ["fast_duel_motion"] = settings.FastDuelMotion,
                ["sleeves"] = new Map { ["tide"] = PackFiles.Root + "art/scenes/tide_sleeve.png", ["astral"] = CardPreview.Trim },
                ["reduce_motion"] = settings.ReduceMotion, ["card_trim"] = CardPreview.Trim
            };
            _preferencesPath = directory;
            _replays = new(directory);
            _playback = [];
            _loadout.Cancel();
            _freePlay.Clear();
            _localRecipes.Cancel();
            _trialSetup.Cancel();
            _trialSource = null;
            _authorizedTrial = null;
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
            _watchSource.Clear();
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
            if (action == "dialogue_beat")
            {
                var reading = _desk.Area switch
                {
                    Area.Story when _desk.Story.Screen == Page.Dialogue => _desk.Story.Dialogue,
                    Area.Conversation => _desk.Reception.Conversation,
                    _ => throw new CampaignException("error.intent")
                };
                if (!int.TryParse(Field("index"), out int index)) throw new CampaignException("error.intent");
                reading.RecordBeat(index);
                return;
            }
            if (action == "duel_motion")
            {
                if (_desk.Area != Area.Duel || _preferencesPath is null) throw new CampaignException("error.intent");
                var updated = DisplayPreferences.Read(_preferencesPath) with { FastDuelMotion = Toggle("fast_duel_motion") };
                updated.Write(_preferencesPath);
                return;
            }
            if (action == "display" && _preferencesPath is not null && _desk.Area is Area.Title or Area.Home or Area.Practice or Area.Workshop or Area.Story)
            {
                var current = DisplayPreferences.Read(_preferencesPath, _files.ThemeIds);
                var updated = current with
                {
                    Frame = Preference("card_frame", current.Frame),
                    Sleeve = Preference("sleeve_id", current.Sleeve),
                    Foil = Toggle("card_foil", current.Foil),
                    ReduceMotion = Toggle("reduce_motion", current.ReduceMotion),
                    SoundEffects = Toggle("sound_effects", current.SoundEffects),
                    DuelMusic = Toggle("duel_music", current.DuelMusic),
                    FastDuelMotion = Toggle("fast_duel_motion", current.FastDuelMotion),
                    UiTheme = Preference("ui_theme", current.UiTheme),
                    UiCustom = Preference("ui_custom", current.UiCustom)
                };
                if (!DisplayPreferences.Recognized(updated.Frame) || !DisplayPreferences.KnownSleeve(updated.Sleeve)
                    || !updated.CanApplyTheme(_files.ThemeIds))
                    throw new CampaignException("error.intent");
                updated.Write(_preferencesPath);
                if (data.ContainsKey("ui_theme") && _desk.Area is Area.Title or Area.Home)
                {
                    var model = LobbyPresenter.Build(_desk, _files);
                    model["display"] = new Map { ["ui_theme"] = updated.UiTheme, ["ui_custom"] = updated.UiCustom };
                    EmitSignal(SignalName.Changed, model);
                }
                return;
            }
            if (_desk.Area == Area.Home && action == "reload") { Boot(); return; }
            string Preference(string key, string fallback)
            {
                if (!data.TryGetValue(key, out var value)) return fallback;
                if (value.VariantType != Variant.Type.String) throw new CampaignException("error.intent");
                return value.AsString();
            }
            bool Toggle(string key, bool? fallback = null)
            {
                if (!data.TryGetValue(key, out var flag))
                    return fallback ?? throw new CampaignException("error.intent");
                if (flag.VariantType != Variant.Type.Bool) throw new CampaignException("error.intent");
                return flag.AsBool();
            }
            string Field(string key) => data.TryGetValue(key, out var v) ? v.AsString() : "";
            if (_desk.Area == Area.Story && _desk.Story.Screen == Page.Singles &&
                (action.StartsWith("single_", StringComparison.Ordinal) || action == "back" && _desk.Story.Singles!.HasPending))
            {
                var input = Preference("count", "") + ":" + Preference("key", "");
                _desk.Act(revision, action, input);
                EmitSignal(SignalName.Changed, new Map
                {
                    ["screen"] = "singles", ["revision"] = _desk.Revision, ["refresh"] = "trade",
                    ["store"] = SinglePresenter.Show(_desk.Story, _desk.Story.Current!, refresh: true)
                });
                return;
            }
            if (action.StartsWith("cart_", StringComparison.Ordinal))
            {
                if (_desk.Area != Area.Story || _desk.Story.Screen != Page.Booster)
                    throw new CampaignException("error.intent");
                var key = Preference("key", "");
                if (action == "cart_set") key = Preference("count", "") + ":" + key;
                _desk.Act(revision, action, key);
                // 加减与勾选只更新清单。付款才需要同步个人库存、可购数量和余额。
                if (action != "cart_pay")
                {
                    EmitSignal(SignalName.Changed, new Map
                    {
                        ["screen"] = "booster", ["revision"] = _desk.Revision, ["refresh"] = "cart",
                        ["cart"] = CartPresenter.Show(_desk.Story, _desk.Story.Current!)
                    });
                    return;
                }
                EmitSignal(SignalName.Changed, LobbyPresenter.Build(_desk, _files));
                return;
            }
            string value = action switch
            {
                "register" => Field("name"),
                "resume" or "talk" or "reply" => Field("id"),
                "cast" => Field("ids"),
                "choose" or "edit" or "select_product" => Field("deck_id"),
                "select_pack" or "shop_pack" or "shop_box" or "browse_box" or "shop_single" => Preference("product_id", ""),
                "visit" => Field("activity"),
                "rewind" => Field("index"),
                "store_pack" or "open_pack" => Preference("count", ""),
                _ => ""
            };
            var source = action == "local_trial" ? _trialSetup.Take(_desk) : null;
            if (action == "edit_client") _loadout.Open(_desk, revision, Field("deck_id"));
            else _desk.Act(revision, action, value, Field("gender"));
            _loadout.Cancel();
            _freePlay.Clear();
            _trialSource = source;
            _authorizedTrial = action == "local_trial" ? _desk.Revision : null;
            if (action == "retry_challenge") CommitRecording();
            if (_desk.Area != Area.Workshop)
            {
                var restore = _desk.Area == Area.Loadout || FreeDuel || _desk.Area == Area.Arena && YgoPro2Watch.Desktop ||
                    _desk.Area == Area.Story && _desk.Story.Current is { } player &&
                    _desk.Story.Screen switch
                    {
                        Page.City or Page.Practice or Page.Challenge => player.StoryDeck is { External.IsEmpty: false },
                        Page.Replay => player.Challenge?.Local == true,
                        _ => false
                    };
                _localCards?.Cancel(keepAutomaticRead: restore);
                if (restore) _localCards?.RestoreConfigured();
                _localRecipes.Cancel();
                _trialSetup.Cancel();
            }
            if (_desk.Area != Area.Arena)
            {
                _arena?.Dispose();
                _arena = null;
                if (_watchSource.Selected) _watchSource.Clear();
            }
            if (_desk.Area != Area.Duel) StopDuel();
            var next = action == "cast" && _desk.Area == Area.Home
                ? LobbyPresenter.CastUpdate(_desk)
                : LobbyPresenter.Build(_desk, _files);
            if (_desk.Area is Area.Story or Area.Loadout && _localCards is { Loading: true }) next["loading_cards"] = true;
            if (_desk.Area == Area.Loadout && _localCards != null)
                next["client_sources"] = true;
            if (FreeDuel) next["free_duel"] = true;
            if (_desk.Area == Area.Arena)
            {
                next["ygopro2_desktop"] = YgoPro2Watch.Desktop;
                next["ygopro2_root"] = YgoPro2Watch.Suggested(_preferencesPath!);
            }
            PrepareRecording(next);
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
        _loadout.Cancel();
        _freePlay.Clear();
        _trialSetup.Cancel();
        _trialSource = null;
        _authorizedTrial = null;
        _localRecipes.Cancel();
        _localCards?.Close();
        StopDuel();
        _arena?.Dispose();
        _watchSource.Close();
    }
}
