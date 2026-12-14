using EgoPro.Domain;
using Lua;

namespace EgoPro.Content;

internal static class SceneCompiler
{
    public static async Task<(string Id, StoryLine[] Lines)> ReadAsync(
        string path, string source, IEnumerable<(string Id, string Name)> actors)
    {
        try
        {
            using var vm = ScriptSandbox.Open();
            var speakers = new Dictionary<LuaTable, (string Id, string Name)>(ReferenceEqualityComparer.Instance);
            foreach (var actor in actors)
            {
                var speaker = new LuaTable { ["name"] = actor.Name };
                speakers.Add(speaker, actor);
                vm.SetCharacter(actor.Id, speaker);
            }

            await vm.ExecuteAsync(source, path, strictFileSeparation: true);
            var hook = vm.Hooks.GetHooks("Event").Single();
            var id = hook.PositionalArgs.Single().Read<string>();
            if (id.StartsWith("welcome_", StringComparison.Ordinal) && !ContentIds.Valid(id))
                throw new InvalidDataException($"迎接场景 ID {id} 必须是安全的图片 ID");
            if (string.IsNullOrWhiteSpace(id) || vm.SayHistory.Count != 0)
                throw new InvalidDataException("剧本须声明一个有名字的事件，并把台词写在事件内");
            await vm.CallAsync(hook.Handler, fallbackSourceFile: path);
            if (vm.SayHistory.Count == 0)
                throw new InvalidDataException($"事件 {id} 缺少对白");

            var lines = vm.SayHistory.Select(line =>
            {
                var actor = speakers[line.Speaker.Read<LuaTable>()];
                return new StoryLine(actor.Name, line.Text, actor.Id);
            });
            return (id, lines.ToArray());
        }
        catch (Exception e)
        {
            throw new InvalidDataException($"{path} {e.Message}", e);
        }
    }
}
