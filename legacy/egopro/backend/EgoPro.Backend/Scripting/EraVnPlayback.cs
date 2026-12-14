using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace EgoPro.Backend.Scripting;

/// <summary>
/// Lua 协程不能跨进程恢复。沿原有选项把相同脚本运行到挂起点，途中只返回已记录的宿主调用结果。
/// 到达后才允许向真实世界写入。脚本、调用顺序或分支结构不一致时中止，避免重复结算。
/// </summary>
internal sealed class EraVnPlayback
{
    private const int MaxSteps = 2048;
    private const int MaxCalls = 8192;
    private const int MaxCharacters = 1_000_000;

    private readonly List<EraVnInvocation> _calls = [];
    private readonly List<string> _selected = [];
    private readonly CancellationToken _token;
    private readonly string _projectId;
    private EraVnCheckpoint? _restore;
    private int _characters;
    private bool _canSave = true;

    public bool Replaying => _restore is not null;
    public bool RestartedOpening { get; }
    public string ScriptKey { get; }
    public string Digest { get; }
    public int Seed { get; }
    public EraVnPlaybackHost Host { get; }

    public EraVnPlayback(string path, string source, IEraWorldScriptHost host, EraVnCheckpoint? saved,
        CancellationToken token, string projectId, Func<bool>? canRestartOpening)
    {
        _token = token;
        _projectId = projectId;
        Digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.ReplaceLineEndings("\n"))));
        ScriptKey = RelativeScriptKey(path);
        if (saved is not null && (string.IsNullOrWhiteSpace(saved.EventName)
            || (!string.IsNullOrEmpty(saved.ProjectId) && saved.ProjectId != projectId)
            || saved.Seq is < 1 or > MaxSteps || saved.Invocations is null or { Length: > MaxCalls }
            || saved.VisibleChoiceIds is null || saved.Selections is null || saved.Selections.Length >= saved.Seq
            || saved.Invocations.Any(c => c?.Result is null)
            || saved.Invocations.Sum(c => (long)c.Result.Length) > MaxCharacters))
            throw new InvalidDataException(host.ResolveStoryText("world.dialogue.changed"));

        // 仅源码升级允许按世界阶段重入。结构错误、回放分歧和普通 ResumeAsync 仍然失败。
        if (saved is not null && saved.ScriptDigest != Digest)
        {
            if (saved.ScriptKey != ScriptKey || saved.ScriptDigest is not { Length: 64 }
                || !saved.ScriptDigest.All(char.IsAsciiHexDigitUpper) || canRestartOpening?.Invoke() != true)
                throw new InvalidDataException(host.ResolveStoryText("world.dialogue.changed"));
            RestartedOpening = true;
            saved = null;
        }

        _restore = saved;
        Seed = saved?.Seed ?? Random.Shared.Next();
        Host = new EraVnPlaybackHost(host, this);
    }

    private static string RelativeScriptKey(string path)
    {
        if (path == "inline_vn_theater.erk") return "";
        string normalized = "/" + path.Replace('\\', '/').TrimStart('/');
        int offset = normalized.LastIndexOf("/scripts/", StringComparison.OrdinalIgnoreCase);
        int mod = normalized.LastIndexOf("/mods/", StringComparison.OrdinalIgnoreCase);
        if (mod >= 0 && mod < offset) offset = mod;
        return offset < 0 ? Path.GetFileName(normalized) : normalized[(offset + 1)..];
    }

    public void Execute(string operation, Action action) =>
        Capture(operation, () => { action(); return true; });

    public T Capture<T>(string operation, Func<T> current)
    {
        _token.ThrowIfCancellationRequested();
        if (_restore is { } saved)
        {
            if (_calls.Count >= saved.Invocations.Length || saved.Invocations[_calls.Count].Operation != operation)
                throw Changed();
            var prior = saved.Invocations[_calls.Count];
            _calls.Add(prior);
            _characters += prior.Result.Length;
            return JsonSerializer.Deserialize<T>(prior.Result)!;
        }

        T result = current();
        if (_canSave)
        {
            string encoded = JsonSerializer.Serialize(result);
            if (_calls.Count >= MaxCalls || encoded.Length > MaxCharacters - _characters)
                _canSave = false;
            else
            {
                _characters += encoded.Length;
                _calls.Add(new EraVnInvocation(operation, encoded));
            }
        }
        return result;
    }

    // 返回 true 表示此次台词或选择已在存档中处理过，无需再次呈现。
    public bool TryReplay(EraVnLineState line, out string choice)
    {
        choice = "";
        if (_restore is not { } saved) return false;
        if (line.Seq == saved.Seq)
        {
            if (_calls.Count != saved.Invocations.Length || _selected.Count != saved.Selections.Length
                || saved.SpeakerKey != line.SpeakerKey || !saved.VisibleChoiceIds.SequenceEqual(line.Choices.Select(c => c.Id)))
                throw Changed();
            _restore = null;
            return false;
        }

        if (line.Seq > saved.Seq) throw Changed();
        if (line.Choices.Count > 0)
        {
            if (_selected.Count >= saved.Selections.Length) throw Changed();
            string selected = saved.Selections[_selected.Count];
            if (!line.Choices.Any(c => c.IsAllowed && c.Id == selected)) throw Changed();
            _selected.Add(selected);
            choice = selected;
        }
        return true;
    }

    public void Select(string id)
    {
        if (_selected.Count < MaxSteps) _selected.Add(id);
        else _canSave = false;
    }

    public EraVnCheckpoint? Save(string eventName, EraVnLineState line) =>
        !_canSave || line.Seq > MaxSteps ? null : new(ScriptKey, eventName, Digest, Seed, line.Seq, line.SpeakerKey,
            line.Choices.Select(c => c.Id).ToArray(), [.. _selected], [.. _calls]) { ProjectId = _projectId };

    private static InvalidDataException Changed() => new("EraScript VN checkpoint diverged.");
}
