using EgoPro.Domain;
using EraScript.Kojo;
using Lua;

namespace EgoPro.Content;

/// <summary>入包时在独立沙箱中运行一次。一个事件内的每句是一个可选口上，对局不持有脚本 VM。</summary>
internal static class DuelDialogueCompiler
{
    internal static async Task<Dictionary<string, DuelDialogue>> ReadAsync(
        IReadOnlyDictionary<string, string> files, CastCatalog cast)
    {
        const string common = "scripts/duel/default.erk";
        var fallback = files.TryGetValue(common, out var source)
            ? await ReadFileAsync(common, source, "duelist") : [];
        var profiles = new Dictionary<string, Dictionary<string, string[]>>(StringComparer.Ordinal);
        foreach (var (path, text) in files)
        {
            if (path == common || !path.StartsWith("scripts/duel/", StringComparison.Ordinal) ||
                !path.EndsWith(".erk", StringComparison.Ordinal)) continue;
            var speaker = cast.DuelSpeaker(path);
            profiles.Add(speaker, await ReadFileAsync(path, text, speaker));
        }

        var result = new Dictionary<string, DuelDialogue>(StringComparer.Ordinal);
        foreach (var (id, _) in cast.Speakers)
        {
            var profile = profiles.GetValueOrDefault(id);
            string[] Lines(string kind) => profile?.GetValueOrDefault(kind) ?? fallback.GetValueOrDefault(kind) ?? [];
            result[id] = new DuelDialogue(Lines("draw"), Lines("activate"), Lines("chain"));
        }
        return result;
    }

    private static async Task<Dictionary<string, string[]>> ReadFileAsync(string path, string source, string speaker)
    {
        try
        {
            using var vm = ScriptSandbox.Open();
            var actor = new LuaTable();
            vm.SetCharacter(speaker, actor);
            await vm.ExecuteAsync(source, path, strictFileSeparation: true);
            if (vm.SayHistory.Count != 0) throw new InvalidDataException("口上必须写在事件内");
            var player = new EraDialoguePlayer(vm.Backend, vm.Compiler.Catalog.KojoCatalog);
            var lines = new Dictionary<string, string[]>(StringComparer.Ordinal);
            foreach (var hook in vm.Hooks.GetHooks("Event"))
            {
                string kind = hook.PositionalArgs.Single().Read<string>();
                if (kind is not ("draw" or "activate" or "chain") || lines.ContainsKey(kind))
                    throw new InvalidDataException($"不支持或重复的决斗事件 {kind}");
                int before = vm.SayHistory.Count;
                // 纯对白自然结束且产生有效台词就视为成功，不要求作者写 @RETURN true。
                await vm.CallAsync(hook.Handler, fallbackSourceFile: path);
                var choices = vm.SayHistory.Skip(before).Select(line =>
                {
                    var plan = player.Plan(line.Text, line.Options);
                    if (!ReferenceEquals(actor, line.Speaker.Read<LuaTable>())
                        || plan.SpeakerIds.Count != 0 || plan.DisplayName is not null)
                        throw new InvalidDataException($"口上只能由 {speaker} 发言");
                    // 对局不等待阅读输入，短句池只保留可见正文。
                    return plan.VisibleText.Trim();
                }).ToArray();
                if (choices.Length is 0 or > 16 || choices.Any(t => t.Length is 0 or > 48 || t.Any(char.IsControl)))
                    throw new InvalidDataException($"{kind} 需要 1–16 行短句，每句 1–48 字符");
                lines.Add(kind, choices);
            }
            if (lines.Count == 0) throw new InvalidDataException("缺少决斗事件");
            return lines;
        }
        catch (Exception e)
        {
            throw new InvalidDataException($"{path} {e.Message}", e);
        }
    }
}
