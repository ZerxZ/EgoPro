using EgoPro.Domain;
using EraScript.Kojo;
using Lua;

namespace EgoPro.Content;

internal static class SceneCompiler
{
    public static async Task<CompiledScene> ReadAsync(
        string path, string source, IEnumerable<(string Id, string Name)> actors)
    {
        try
        {
            using var vm = ScriptSandbox.Open();
            var speakers = new Dictionary<LuaTable, (string Id, string Name)>(ReferenceEqualityComparer.Instance);
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var actor in actors)
            {
                var speaker = new LuaTable { ["name"] = actor.Name };
                speakers.Add(speaker, actor);
                names.Add(actor.Id, actor.Name);
                vm.SetCharacter(actor.Id, speaker);
            }

            var (script, _) = await vm.ExecuteAsync(source, path, strictFileSeparation: true);
            var hook = vm.Hooks.GetHooks("Event").Single();
            var id = hook.PositionalArgs.Single().Read<string>();
            if (id.StartsWith("welcome_", StringComparison.Ordinal) && !ContentIds.Valid(id))
                throw new InvalidDataException($"迎接场景 ID {id} 必须是安全的图片 ID");
            if (string.IsNullOrWhiteSpace(id) || vm.SayHistory.Count != 0)
                throw new InvalidDataException("剧本须声明一个有名字的事件，并把台词写在事件内");
            await vm.CallAsync(hook.Handler, fallbackSourceFile: path);
            if (vm.SayHistory.Count == 0)
                throw new InvalidDataException($"事件 {id} 缺少对白");

            var player = new EraDialoguePlayer(vm.Backend, vm.Compiler.Catalog.KojoCatalog);
            var lines = vm.SayHistory.Select(line =>
            {
                var actor = speakers[line.Speaker.Read<LuaTable>()];
                var plan = player.Plan(line.Text, line.Options);
                if (plan.SpeakerIds.Count > 0 && plan.SpeakerIds[0] != actor.Id)
                    throw new InvalidDataException($"合说首位角色须为 {actor.Id}");
                foreach (string participant in plan.SpeakerIds)
                    if (!names.ContainsKey(participant))
                        throw new InvalidDataException($"未知合说角色 {participant}");
                return StoryPresentation.Compile(plan.SpeakerName(actor.Name, key => names[key]), actor.Id, plan);
            });
            return new CompiledScene(path, id, lines.ToArray(), script.KojoTexts);
        }
        catch (Exception e)
        {
            throw new InvalidDataException($"{path} {e.Message}", e);
        }
    }
}
