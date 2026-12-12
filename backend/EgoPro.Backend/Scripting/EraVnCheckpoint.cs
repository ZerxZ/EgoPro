namespace EgoPro.Backend.Scripting;

/// <summary>存档只记录项目内的脚本标识、挂起位置与已走过的分支。不保存 Lua 对象和脚本源码。</summary>
public sealed record EraVnCheckpoint(
    string ScriptKey,
    string EventName,
    string ScriptDigest,
    int Seed,
    int Seq,
    string SpeakerKey,
    string[] VisibleChoiceIds,
    string[] Selections,
    EraVnInvocation[] Invocations)
{
    // 旧存档没有项目 ID。读取时不改写磁盘，下一次正常保存才会补齐。
    public string ProjectId { get; init; } = "";
}

public sealed record EraVnInvocation(string Operation, string Result);

/// <summary>剧场进度属于独立世界存档。单独在工作台运行的剧场也可不提供该接口。</summary>
public interface IEraVnProgressStore
{
    EraVnCheckpoint? VnCheckpoint { get; }
    void SetVnCheckpoint(EraVnCheckpoint? checkpoint);
    bool HasChosenVnOption(string scriptKey, string eventName, string id);
    void RecordVnOption(string scriptKey, string eventName, string id);
}
