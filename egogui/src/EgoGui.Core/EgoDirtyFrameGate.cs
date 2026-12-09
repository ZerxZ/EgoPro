namespace EgoGui.Core;

/// <summary>
/// Zero-GC dirty-frame power-saving gate for <see cref="EgoUi"/> hosts:
/// lets static/modal/editor screens sleep at 0 CPU layout + 0 GPU draw calls while idle,
/// and wakes immediately for input events, active tweens/fibers, layout resizes, or host animations.
/// </summary>
public sealed class EgoDirtyFrameGate
{
    private int _pendingSettleFrames = 3;

    public bool Enabled { get; set; } = true;
    public bool HasRenderedFirstFrame { get; private set; }
    public long RenderedFrames { get; private set; }
    public long SkippedIdleFrames { get; private set; }

    /// <summary>Marks the host dirty for at least <paramref name="settleFrames"/> frames so hover/focus/click transitions settle cleanly.</summary>
    public void MarkDirty(int settleFrames = 2)
    {
        if (settleFrames > _pendingSettleFrames)
            _pendingSettleFrames = settleFrames;
    }

    public void ResetStats()
    {
        RenderedFrames = 0;
        SkippedIdleFrames = 0;
    }

    /// <summary>
    /// Decides whether the host should execute <c>BuildUiFrame</c> and submit a GPU redraw this tick.
    /// </summary>
    public bool ShouldRenderFrame(
        bool hasExternalEvent,
        bool hasHostAnimation,
        bool continuousMode,
        EgoFrameStatus lastUiStatus)
    {
        if (!Enabled || !HasRenderedFirstFrame || continuousMode || hasExternalEvent || hasHostAnimation)
        {
            HasRenderedFirstFrame = true;
            if (hasExternalEvent && _pendingSettleFrames < 2)
                _pendingSettleFrames = 2;
            else if (_pendingSettleFrames > 0)
                _pendingSettleFrames--;
            RenderedFrames++;
            return true;
        }

        if (lastUiStatus == EgoFrameStatus.Active)
        {
            // Keep one follow-up settle frame after any active frame so end-of-tween / release states settle visually
            if (_pendingSettleFrames < 1)
                _pendingSettleFrames = 1;
            RenderedFrames++;
            return true;
        }

        if (_pendingSettleFrames > 0)
        {
            _pendingSettleFrames--;
            RenderedFrames++;
            return true;
        }

        SkippedIdleFrames++;
        return false;
    }
}
