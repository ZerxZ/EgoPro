using EgoPro.Domain;
using EgoPro.Journey;
using Map = Godot.Collections.Dictionary;
using Items = Godot.Collections.Array;

namespace EgoPro.Game;

internal static class DialoguePresenter
{
    internal static void Write(Map view, Reading reading, string name, Duelist? visitor, PackFiles files)
    {
        view["scene"] = reading.Scene;
        view["index"] = reading.Index;
        view["beat"] = reading.Beat;
        var stage = new StagePresenter(reading, files, reading.Activity != null && visitor?.Clock.Place == "apartment");
        stage.Write(view);
        view["count"] = reading.Count;
        view["speaker"] = reading.Current.Speaker;
        view["line"] = reading.Render(name, visitor);
        if (files.Voice(reading.Scene, reading.Current.Voice) is { } voice) view["voice"] = voice;
        view["speed"] = reading.Current.Speed;
        view["can_skip_read"] = reading.CanSkipRead;
        view["resumed"] = reading.Resumed;
        view["saved"] = reading.Saved;
        view["auto_play"] = reading.AutoPlay;
        if (!reading.RequiresSettlement && reading.Current.AutoPlaySeconds is double autoDelay)
            view["auto_seconds"] = autoDelay;
        var beats = new Items();
        foreach (var beat in reading.RenderBeats(name, visitor))
        {
            var item = new Map { ["text"] = beat.Text, ["clear"] = beat.Clear };
            if (beat.DelaySeconds is double delay) item["delay"] = delay;
            if (beat.Voice != null || beat.StopVoice)
                item["voice"] = files.Voice(reading.Scene, beat.Voice) ?? "";
            item["directions"] = stage.Groups(beat.Directions);
            beats.Add(item);
        }
        view["beats"] = beats;
        var history = new Items();
        foreach (var line in reading.HistoryEntries(name, visitor))
        {
            var row = new Map { ["speaker"] = line.Speaker, ["text"] = line.Text };
            if (line.Target is int target) row["target"] = target;
            history.Add(row);
        }
        view["history"] = history;
    }
}
