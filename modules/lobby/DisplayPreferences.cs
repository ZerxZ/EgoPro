namespace EgoPro.Lobby;

public sealed record DisplayPreferences(string Frame, bool Foil, bool ReduceMotion,
    string Sleeve = "tide", bool FastDuelMotion = false)
{
    public static bool Recognized(string frame) => frame is
        "framed" or "full" or "full_rules" or "rd_framed" or "rd_full" or "rd_full_rules";
    public static bool KnownSleeve(string sleeve) => sleeve is "tide" or "astral";

    public static DisplayPreferences Read(string directory)
    {
        var path = Path.Combine(directory, "display.prefs");
        if (File.Exists(path) && new FileInfo(path).Length < 256 &&
            File.ReadAllLines(path) is [var frame, var foil, var motion, .. var rest] && Recognized(frame) &&
            bool.TryParse(foil, out var sparkle) && bool.TryParse(motion, out var reduced))
        {
            var sleeve = rest is [var id, ..] && KnownSleeve(id) ? id : "tide";
            var fast = rest is [_, var speed] && bool.TryParse(speed, out var enabled) && enabled;
            return new(frame, sparkle, reduced, sleeve, fast);
        }
        return new("full", true, false);
    }

    public void Write(string directory)
    {
        if (!Recognized(Frame)) throw new ArgumentOutOfRangeException(nameof(Frame));
        if (!KnownSleeve(Sleeve)) throw new ArgumentOutOfRangeException(nameof(Sleeve));
        Directory.CreateDirectory(directory);
        var path = Path.Combine(directory, "display.prefs");
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllLines(temp, [Frame, Foil.ToString(), ReduceMotion.ToString(), Sleeve, FastDuelMotion.ToString()]);
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
