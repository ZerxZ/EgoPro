using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
    /// <summary>读档仍走原断点校验。仅当当前项目的开局正文升级时，允许从已有的世界阶段重新进入。</summary>
    public Task<EraVnLineState?> ResumeDialogueOrOpeningAsync(EraVnCheckpoint saved, CancellationToken ct = default)
    {
        if (!ReferenceEquals(saved, _vnTheater.SavedCheckpoint)
            || ResolveVnTheaterScriptPath(saved.ScriptKey, requireSameSource: true) is not { } path)
            return Task.FromResult<EraVnLineState?>(null);

        return _vnTheater.ResumeProjectDialogueAsync(path, saved, () =>
        {
            if (ct.IsCancellationRequested || _workspace is null
                || !saved.ScriptKey.StartsWith("scripts/", StringComparison.Ordinal)
                || saved.EventName.Contains('|')
                || _rpgWorld.GetTushanOnboardingStage() is not ("pending_intro" or "crisis_active"))
                return false;

            var opening = ResolveDialogueScene(_rpgWorld.GetOpeningSceneKey());
            // 相同文件还可能包含月账或角色事件。当前路由若已改由 Mod 接管，也不能重入旧来源。
            return saved.EventName == opening.Entry && saved.ScriptKey == opening.Script
                && ResolveVnTheaterScriptPath(opening.Script) == path
                && _worldSaves.IsActiveStoryCheckpoint(saved)
                && ReferenceEquals(saved, _vnTheater.SavedCheckpoint);
        }, ct);
    }
}
