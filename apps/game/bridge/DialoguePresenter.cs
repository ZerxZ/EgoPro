using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class DialoguePresenter
{
    internal static void Write(Map view, Reading reading, string name, Duelist? visitor)
    {
        view["scene"] = reading.Scene;
        view["index"] = reading.Index;
        view["count"] = reading.Count;
        view["speaker"] = reading.Current.Speaker;
        view["line"] = reading.Render(name, visitor);
        view["speed"] = reading.Current.Speed;
        var beats = new Items();
        foreach (var beat in reading.RenderBeats(name, visitor))
        {
            var item = new Map { ["text"] = beat.Text, ["clear"] = beat.Clear };
            if (beat.DelaySeconds is double seconds) item["delay"] = seconds;
            beats.Add(item);
        }
        view["beats"] = beats;
        var history = new Items();
        foreach (var (speaker, text) in reading.History(name, visitor))
            history.Add(new Map { ["speaker"] = speaker, ["text"] = text });
        view["history"] = history;
    }
}
