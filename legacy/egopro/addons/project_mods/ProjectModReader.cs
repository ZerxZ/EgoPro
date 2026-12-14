using EgoPro.Backend.Studio;
using Godot;

namespace EgoPro.Addons;

[Tool]
public partial class ProjectModReader : RefCounted
{
    public bool ShouldBundle(string source)
    {
        try { return ModManifestScript.Parse(source).Bundle; }
        catch (System.Exception ex)
        {
            GD.PushError($"[ProjectMods] {ex.Message}");
            return false;
        }
    }
}
