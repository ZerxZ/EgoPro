using EgoPro.Backend;
using Godot;
using GDict = Godot.Collections.Dictionary;

namespace EgoPro.GodotBridge.UI;

public partial class ExplorationEgoUiHost
{
    [Signal] public delegate void DuelInvitationChangedEventHandler(GDict view);
    private PendingExplorationDuelLaunch? _shownDuelInvitation;
    private IReadOnlyList<DuelWagerDefinition>? _shownDuelTerms;
    private int _duelTheme;
    private Vector4 _duelSafe;
    private float _duelScale;

    private void SyncDuelInvitation()
    {
        if (_state.PendingWagerLaunch is not { } launch)
        {
            if (_shownDuelInvitation is null) return;
            _shownDuelInvitation = null;
            _shownDuelTerms = null;
            ClearPendingPointerInput();
            EmitSignal(SignalName.DuelInvitationChanged, new GDict());
            return;
        }

        var terms = EraDuelBridgeService.WagerCatalog;
        if (ReferenceEquals(_shownDuelInvitation, launch) && ReferenceEquals(_shownDuelTerms, terms) &&
            _duelTheme == EgoProThemes.Revision && _duelSafe == SafeAreaInsets && _duelScale == UiFontScale) return;

        if (_shownDuelInvitation is null) ClearPendingPointerInput();
        _shownDuelInvitation = launch;
        _shownDuelTerms = terms;
        _duelTheme = EgoProThemes.Revision;
        _duelSafe = SafeAreaInsets;
        _duelScale = UiFontScale;
        var rows = new Godot.Collections.Array<GDict>();
        foreach (var term in terms)
            rows.Add(new GDict {
                ["id"] = term.Key, ["label"] = term.Label, ["badge"] = term.ShortBadge,
                ["reward"] = ViewText.Format("ui.exploration.exploration_ego_ui_modals.wager_launch_modal.rw_slice", ("reward_summary", term.RewardSummary)),
                ["risk"] = ViewText.Format("ui.exploration.exploration_ego_ui_modals.wager_launch_modal.rk_slice", ("risk_summary", term.RiskSummary)),
            });
        var heading = launch.ModeKey == "tag_2v2"
            ? ViewText.Format("ui.exploration.exploration_ego_ui_modals.wager_launch_modal.header", ("partner_name", launch.PartnerName), ("opponent_name", launch.OpponentName))
            : ViewText.Format("ui.exploration.exploration_ego_ui_modals.wager_launch_modal.header.2", ("opponent_name", launch.OpponentName));
        // 仅展示同室角色公开的常用构筑，不从实际对战卡组反查卡片。
        var opponent = _state.Snapshot?.PresentNpcs.FirstOrDefault(n =>
            n.Id == launch.NpcId && n.PreferredDeckId == launch.BotDeckId);
        EmitSignal(SignalName.DuelInvitationChanged, new GDict {
            ["opponent_deck"] = opponent is { PreferredDeckName.Length: > 0 }
                ? ViewText.Format("duel.launch.opponent_deck", ("name", opponent.PreferredDeckName)) : "",
            ["title"] = heading, ["deck"] = ViewText.Format("duel.launch.world_deck", ("name", _state.Snapshot?.ActiveDeckName ?? "")),
            ["deck_warning"] = _bridge?.Service?.GetWorldDuelDeckWarning() ?? "",
            ["selected"] = EraDuelBridgeService.GetWagerDefinition(launch.WagerKind).Key, ["terms"] = rows,
            ["colors"] = StageColors(), ["scale"] = UiFontScale, ["safe"] = SafeAreaInsets,
            ["mode"] = launch.ModeKey, ["npc"] = launch.NpcId, ["partner"] = launch.PartnerNpcId,
        });
    }

    public void respond_duel_invitation(string action, string choice)
    {
        if (_state.PendingWagerLaunch is not { } launch || !ReferenceEquals(launch, _shownDuelInvitation)) return;
        if (action == "cancel")
        {
            _state.PendingWagerLaunch = null;
            EmitSfx("cancel");
        }
        else if (action == "edit")
        {
            _bridge?.Service?.RpgWorld.SuspendNpcDuelInvitation(launch);
            OnExecuteCommand(300);
        }
        else if (action == "play" && ReferenceEquals(_shownDuelTerms, EraDuelBridgeService.WagerCatalog) &&
                 _shownDuelTerms.Any(t => t.Key == choice))
        {
            if (_bridge?.Service?.GetWorldDuelDeckWarning() is { Length: > 0 })
                _shownDuelTerms = null;
            else
                OnConfirmWagerLaunch(choice);
        }
        SyncDuelInvitation();
        MarkDirty();
    }

    public void resume_duel_invitation(string mode, string npc, string partner, string wager)
    {
        if (_bridge is null || _state.DialogueActive || _state.HasModalOpen) return;
        var launch = mode == "tag_2v2"
            ? _bridge.ExplorationExecuteCommand(102).DuelLaunch
            : _bridge.Service?.RpgWorld.ResumeNpcDuelInvitation(npc, wager);
        if (launch is null || launch.ModeKey != mode ||
            launch.NpcId != npc || launch.PartnerNpcId != partner || launch.IncidentId.Length != 0)
        {
            _state.ShowToast(ViewText.Get("duel.launch.opponent_changed"), 3f);
            return;
        }
        _state.PendingWagerLaunch = launch with { WagerKind = wager };
        SyncDuelInvitation();
        MarkDirty();
    }
}
