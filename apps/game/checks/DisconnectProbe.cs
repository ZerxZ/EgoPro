#if TOOLS && DEBUG
using EgoPro.Duel.Protocol;
using Godot;

namespace EgoPro.Game.Checks;

/// <summary>只在隔离验收中包裹一次正式开局，再战不继承断线。</summary>
public partial class DisconnectProbe : Node
{
    private readonly DisconnectExercise _exercise = new();

    public void StartOnce(Callable start)
    {
        if (string.IsNullOrEmpty(System.Environment.GetEnvironmentVariable("EGOPRO_GAME_SLOTS")))
            throw new InvalidOperationException("断线演练需要隔离存档");
        _exercise.Start(() => start.Call());
    }

    public bool DisconnectRoom(bool spectator) => _exercise.Release(spectator);
}
#endif
