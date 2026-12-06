namespace EgoGui.Core;

/// <summary>
/// Engine-agnostic custom draw callback invoked during <see cref="EgoLayoutSolver"/> draw emission
/// once the exact same-frame <paramref name="layoutRect"/>, inherited <paramref name="opacity"/>,
/// clip stack, and <paramref name="zIndex"/> are resolved.
/// </summary>
public interface IEgoCustomDrawer
{
    void EmitDrawCommands(EgoDrawBuffer drawBuffer, EgoRect layoutRect, float opacity, int zIndex);
}
