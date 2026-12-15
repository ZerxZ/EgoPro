using System.Globalization;
using EgoPro.Profiles;
using Godot;
using Map = Godot.Collections.Dictionary;

namespace EgoPro.Game;

public partial class BackendBridge
{
    private static Map LoadArtWindows(string directory)
    {
        var windows = new Map();
        foreach (var (code, rect) in LocalArtWindows.Read(directory))
            windows[code.ToString(CultureInfo.InvariantCulture)] = new Rect2(rect.X, rect.Y, rect.Width, rect.Height);
        return windows;
    }

    public bool SaveArtWindow(int code, Rect2 region) =>
        _preferencesPath is not null && LocalArtWindows.TrySave(_preferencesPath, code,
            new(region.Position.X, region.Position.Y, region.Size.X, region.Size.Y));
}
