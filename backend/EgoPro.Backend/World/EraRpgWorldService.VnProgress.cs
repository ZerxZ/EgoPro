using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService : IEraVnProgressStore
{
    EraVnCheckpoint? IEraVnProgressStore.VnCheckpoint
    {
        get { lock (_sync) return _state.VnCheckpoint; }
    }

    void IEraVnProgressStore.SetVnCheckpoint(EraVnCheckpoint? checkpoint)
    {
        // 与其他世界字段一起由手动存档和自动存档复制。读每一句时不写磁盘。
        lock (_sync) _state.VnCheckpoint = checkpoint;
    }

    bool IEraVnProgressStore.HasChosenVnOption(string scriptKey, string eventName, string id)
    {
        lock (_sync) return _state.VnVisitedChoices.Contains(ChoiceKey(scriptKey, eventName, id));
    }

    void IEraVnProgressStore.RecordVnOption(string scriptKey, string eventName, string id)
    {
        lock (_sync) _state.VnVisitedChoices.Add(ChoiceKey(scriptKey, eventName, id));
    }

    private static string ChoiceKey(string scriptKey, string eventName, string id) =>
        $"{scriptKey.Length}:{scriptKey}{eventName.Length}:{eventName}{id}";
}
