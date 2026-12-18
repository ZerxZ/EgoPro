namespace EgoPro.Lobby;

public sealed record DisplayPreferences(string Frame, bool Foil, bool ReduceMotion,
    string Sleeve = "tide", bool FastDuelMotion = false, string UiTheme = "sky", string UiCustom = "",
    bool SoundEffects = true, bool DuelMusic = true, string WindowPreset = "1280x720", bool Fullscreen = false)
{
    public static IReadOnlyList<string> DesktopWindows { get; } =
        ["800x600", "1280x720", "1366x768", "1600x900", "1920x1080", "2560x1440"];
    public static IReadOnlyList<string> PhoneWindows { get; } = ["1600x720", "2340x1080", "2400x1080"];
    public static bool KnownWindow(string preset) => DesktopWindows.Contains(preset) || PhoneWindows.Contains(preset);

    public static bool Recognized(string frame) => frame is
        "framed" or "full" or "full_rules" or "rd_framed" or "rd_full" or "rd_full_rules";
    public static bool KnownSleeve(string sleeve) => sleeve is "tide" or "astral";

    // 预设和自选三色独立保存，临时切换预设不会丢掉上次的调色。
    private static bool ValidPalette(string palette) =>
        palette.Length == 23 && palette.Split(',') is [var accent, var background, var gold]
        && ValidColor(accent) && ValidColor(background) && ValidColor(gold);

    private static bool ValidColor(string value) =>
        value.Length == 7 && value[0] == '#' && value.Skip(1).All(char.IsAsciiHexDigit);

    private static bool ValidTheme(string id, string custom, IEnumerable<string>? available) =>
        id == "custom" ? custom.Length > 0 :
        id.Length is > 0 and <= 64 && char.IsAsciiLetterLower(id[0])
        && id.All(c => char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c == '_')
        && (id == "sky" || available == null || available.Contains(id, StringComparer.Ordinal));

    public bool CanApplyTheme(IEnumerable<string> available) =>
        (UiCustom == "" || ValidPalette(UiCustom)) && ValidTheme(UiTheme, UiCustom, available);

    public static DisplayPreferences Read(string directory, IEnumerable<string>? available = null)
    {
        var path = Path.Combine(directory, "display.prefs");
        if (File.Exists(path) && new FileInfo(path).Length < 256 &&
            File.ReadAllLines(path) is [var frame, var foil, var motion, .. var rest] && Recognized(frame) &&
            bool.TryParse(foil, out var sparkle) && bool.TryParse(motion, out var reduced))
        {
            var sleeve = rest is [var id, ..] && KnownSleeve(id) ? id : "tide";
            var fast = rest is [_, var speed, ..] && bool.TryParse(speed, out var enabled) && enabled;
            var custom = rest is [_, _, _, var colors, ..] && ValidPalette(colors) ? colors : "";
            var theme = rest is [_, _, var key, ..] && ValidTheme(key, custom, available) ? key : "sky";
            var effects = rest is not [_, _, _, _, var sfx, ..] || !bool.TryParse(sfx, out var playSfx) || playSfx;
            var music = rest is not [_, _, _, _, _, var bgm, ..] || !bool.TryParse(bgm, out var playMusic) || playMusic;
            var window = rest is [_, _, _, _, _, _, var size, ..] && KnownWindow(size) ? size : "1280x720";
            var fullscreen = rest is [_, _, _, _, _, _, _, var full, ..] && bool.TryParse(full, out var fill) && fill;
            return new(frame, sparkle, reduced, sleeve, fast, theme, custom, effects, music, window, fullscreen);
        }
        return new("full", true, false);
    }

    public void Write(string directory)
    {
        if (!Recognized(Frame)) throw new ArgumentOutOfRangeException(nameof(Frame));
        if (!KnownSleeve(Sleeve)) throw new ArgumentOutOfRangeException(nameof(Sleeve));
        if (!KnownWindow(WindowPreset)) throw new ArgumentOutOfRangeException(nameof(WindowPreset));
        if (UiCustom != "" && !ValidPalette(UiCustom)) throw new ArgumentOutOfRangeException(nameof(UiCustom));
        if (!ValidTheme(UiTheme, UiCustom, null)) throw new ArgumentOutOfRangeException(nameof(UiTheme));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "display.prefs");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temp,
                [Frame, Foil.ToString(), ReduceMotion.ToString(), Sleeve, FastDuelMotion.ToString(), UiTheme, UiCustom,
                 SoundEffects.ToString(), DuelMusic.ToString(), WindowPreset, Fullscreen.ToString()]);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
