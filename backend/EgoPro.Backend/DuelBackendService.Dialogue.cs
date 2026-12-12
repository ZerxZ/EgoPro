using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class DuelBackendService
{
    // 存档只引用已挂载脚本的相对标识，恢复时要求来源相同，不能误跑另一个项目的同名事件。
    public string? ResolveVnTheaterScriptPath(string relativePath = "scripts/kojo/starlight_vn_theater.erk",
        bool requireSameSource = false)
    {
        string key = (relativePath ?? "").Trim().Replace('\\', '/');
        if (!key.EndsWith(".erk", StringComparison.OrdinalIgnoreCase) || key.Contains(':') ||
            key.Split('/').Any(s => s is "" or "." or "..")) return null;
        bool explicitMod = key.StartsWith("mods/", StringComparison.OrdinalIgnoreCase);
        if (_workspace is not null)
        {
            if (explicitMod || !requireSameSource)
            {
                foreach (string dir in _workspace.EnumerateOrderedEnabledModDirectories().Reverse())
                {
                    string prefix = $"mods/{Path.GetFileName(dir)}/";
                    if (explicitMod && !key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                    string local = explicitMod ? key[prefix.Length..] : key;
                    if (!local.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase)) continue;
                    string file = Path.Combine(dir, local);
                    if (File.Exists(file)) return Path.GetFullPath(file);
                }
            }
            if (explicitMod) return null;
            if (key.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase))
            {
                string project = Path.Combine(_workspace.ScriptsRoot, key["scripts/".Length..]);
                if (File.Exists(project)) return Path.GetFullPath(project);
            }
            if (requireSameSource) return null;
        }
        if (!key.StartsWith("scripts/", StringComparison.OrdinalIgnoreCase)) return null;
        foreach (string root in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            string file = Path.Combine(root, key);
            if (File.Exists(file)) return Path.GetFullPath(file);
        }
        return null;
    }

    // 选项存档保存的是实际事件名。Mod 可以用与事件名不同的路由 ID 和预设站位。
    public DialogueScene ResolveSavedDialogueScene(string eventName, string scriptKey)
    {
        var direct = ResolveDialogueScene(eventName);
        if (direct.Script == scriptKey) return direct;
        return _eraContent.DialogueScenes.Values.FirstOrDefault(scene =>
            scene.Entry == eventName && scene.Script == scriptKey) ?? new DialogueScene(scriptKey, eventName, []);
    }

    public DialogueScene ResolveDialogueScene(string entry, TargetNpcSnapshot? target = null)
    {
        var scenes = _eraContent.DialogueScenes;
        var scene = scenes.GetValueOrDefault(entry) ?? new DialogueScene("", entry, []);
        if (target is null || entry != "vn_theater" || string.IsNullOrWhiteSpace(target.Id)) return scene;
        string id = target.Id.Trim();
        if (scenes.TryGetValue($"npc.{id}", out var custom)) return custom;
        string candidates = $"vn_theater_{id}|world_talk_{id}";
        if (!string.IsNullOrWhiteSpace(target.KojoScript) && ResolveVnTheaterScriptPath(target.KojoScript) is not null)
            return new DialogueScene(target.KojoScript, candidates + "|vn_theater|start|world_talk_default", [id]);
        if (scenes.TryGetValue("world_talk", out var world) && ResolveVnTheaterScriptPath(world.Script) is { } path)
        {
            try
            {
                if (File.ReadLines(path).Any(line => line.TrimStart().StartsWith("@EVENT", StringComparison.OrdinalIgnoreCase)
                    && (line.Contains($"\"world_talk_{id}\"", StringComparison.OrdinalIgnoreCase)
                        || line.Contains($"\"vn_theater_{id}\"", StringComparison.OrdinalIgnoreCase))))
                    return new DialogueScene(world.Script, candidates + "|world_talk_default", [id]);
            }
            catch (IOException) { /* 热加载期间文件可能已被替换。 */ }
        }
        return scene;
    }
}
