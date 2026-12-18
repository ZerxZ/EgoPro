using EgoPro.Domain;
using EgoPro.Duel;
using EgoPro.Journey;
using EgoPro.Lobby;
using EgoPro.Profiles;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private ReplayStore? _replays;
    private PublicRecording? _recording;
    private SpectatorFrame[] _playback = [];

    // 到达已提交的终场后才读取后台的记录。录像失败不能改变胜负或让已经到账的首胜重试。
    private void CommitRecording()
    {
        if (_recording == null || _desk?.Story.Current is not { Challenge: { } result } player) return;
        try { _replays?.Write(player.Id, _recording.Encode(result.Session)); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Godot.GD.PushWarning("已保存战果，未能写入公开回放。");
        }
        finally { _recording = null; }
    }

    private void PrepareRecording(Map view)
    {
        _playback = [];
        if (_desk is not { Area: Area.Story, Story: { Screen: Page.Challenge or Page.Replay } story } ||
            story.Table is not { } table || story.Current is not { Challenge: { } last } player ||
            last.Personal != story.PersonalRoute || _replays == null) return;
        var frames = PublicRecording.Decode(_replays.Read(player.Id), last.Session, last.Turns);
        if (story.Screen == Page.Challenge)
        {
            view["challenge"].AsGodotDictionary()["replay"] = frames.Length > 0;
            return;
        }
        _playback = frames;
        view["length"] = frames.Length;
        view["personal"] = last.Personal;
        view["result"] = new Map
        {
            ["winner"] = last.Outcome switch
            {
                ChallengeOutcome.Win => "TeamA", ChallengeOutcome.Loss => "TeamB", _ => "Draw"
            },
            ["win_type"] = ""
        };
        var rivalId = last.RivalId == "" ? story.Pack.Challenge!.RivalId : last.RivalId;
        var rival = story.Pack.Rivals.Single(r => r.Id == rivalId);
        var opponent = story.Pack.Decks.Single(d => d.Id == player.RivalDecks[rivalId]);
        view["seats"] = new Items
        {
            new Map { ["id"] = "player", ["seat"] = 0, ["name"] = player.Name, ["portrait"] = "", ["deck"] = last.Personal ? story.Pack.Texts["personal.active"] : table.Loan.Name },
            new Map { ["id"] = rival.Id, ["seat"] = 1, ["name"] = rival.Name,
                ["portrait"] = _files!.SceneArt(rival.Portrait) ?? "", ["deck"] = opponent.Name }
        };
    }

    public Map ReadReplay(long revision, int index) =>
        _desk is { Area: Area.Story, Story.Screen: Page.Replay } && revision == _desk.Revision &&
        (uint)index < (uint)_playback.Length ? ArenaPresenter.Board(_playback[index], _desk.Story,
            _desk.Story.Current?.Challenge?.Local == true ? _desk.Workshop.LocalCard : null) : new();
}
