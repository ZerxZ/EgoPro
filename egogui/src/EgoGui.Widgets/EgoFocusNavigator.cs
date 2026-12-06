using EgoGui.Core;

namespace EgoGui.Widgets;

/// <summary>
/// Keyboard (Tab / Shift+Tab / Arrow / Enter / Space / Escape) &amp; Gamepad D-Pad Focus Ring Navigator.
/// Zero allocations in steady state using a pre-allocated interactive node index buffer.
/// </summary>
public sealed class EgoFocusNavigator
{
    private EgoId[] _focusRing = new EgoId[128];
    private int _ringCount;

    public EgoId FocusedId { get; private set; }
    public EgoId ActivatedId { get; private set; }

    /// <summary>
    /// Call right after <see cref="EgoUi.EndFrame"/> to advance keyboard/gamepad focus based on the resolved Arena.
    /// </summary>
    public void Update(EgoUi ui)
    {
        ActivatedId = default;
        _ringCount = 0;

        var nodes = ui.Arena.Nodes;
        for (var i = 0; i < nodes.Length; i++)
        {
            ref readonly var n = ref nodes[i];
            if (n.Style.Display == EgoDisplay.None) continue;
            if ((n.Flags & UiNodeFlags.Interactive) == 0 || (n.Flags & UiNodeFlags.Disabled) != 0) continue;

            if (_ringCount >= _focusRing.Length)
                Array.Resize(ref _focusRing, _focusRing.Length * 2);
            _focusRing[_ringCount++] = n.Id;
        }

        if (_ringCount == 0)
        {
            FocusedId = default;
            return;
        }

        // Sync pointer-driven focus if user clicked a widget
        if (ui.FocusedId.IsValid)
            FocusedId = ui.FocusedId;

        var key = ui.Input.PressedKey;
        var shift = (ui.Input.Modifiers & EgoKeyModifiers.Shift) != 0;

        if (key == EgoKey.Escape)
        {
            FocusedId = default;
            return;
        }

        if (key == EgoKey.Tab || key == EgoKey.Down || key == EgoKey.Right)
        {
            StepFocus(shift && key == EgoKey.Tab ? -1 : 1);
        }
        else if (key == EgoKey.Up || key == EgoKey.Left)
        {
            StepFocus(-1);
        }
        else if ((key == EgoKey.Enter || key == EgoKey.Space) && FocusedId.IsValid)
        {
            ActivatedId = FocusedId;
        }
    }

    public bool IsFocused(EgoId id) => FocusedId.IsValid && FocusedId == id;
    public bool WasActivated(EgoId id) => ActivatedId.IsValid && ActivatedId == id;

    private void StepFocus(int delta)
    {
        if (_ringCount == 0) return;

        var curIdx = -1;
        for (var i = 0; i < _ringCount; i++)
        {
            if (_focusRing[i] == FocusedId)
            {
                curIdx = i;
                break;
            }
        }

        if (curIdx < 0)
            FocusedId = delta >= 0 ? _focusRing[0] : _focusRing[_ringCount - 1];
        else
            FocusedId = _focusRing[(curIdx + delta + _ringCount) % _ringCount];
    }
}
