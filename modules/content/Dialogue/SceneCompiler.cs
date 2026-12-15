using EgoPro.Domain;
using EraScript.Kojo;
using EraScript.FileSystem;
using Lua;

namespace EgoPro.Content;

internal static class SceneCompiler
{
    public static async Task<CompiledScene> ReadAsync(
        string path, string source, IEnumerable<(string Id, string Name, string SourceName)> actors, IEraFileSystem fragments,
        StoryLocalization languages)
    {
        try
        {
            using var vm = ScriptSandbox.Open().UseFileSystem(fragments);
            var speakers = new Dictionary<LuaTable, (string Id, string Name)>(ReferenceEqualityComparer.Instance);
            var names = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var actor in actors)
            {
                // 改译名不能改变脚本分支、台词摘要或存档版本。
                var speaker = new LuaTable { ["name"] = actor.SourceName };
                speakers.Add(speaker, (actor.Id, actor.Name));
                names.Add(actor.Id, actor.Name);
                vm.SetCharacter(actor.Id, speaker);
            }

            var directions = new SceneDirections();
            directions.Install(vm);
            var (script, _) = await vm.ExecuteAsync(source, path, strictFileSeparation: true);
            var hook = vm.Hooks.GetHooks("Event").Single();
            var id = hook.PositionalArgs.Single().Read<string>();
            if (id.StartsWith("welcome_", StringComparison.Ordinal) && !ContentIds.Valid(id))
                throw new InvalidDataException($"迎接场景 ID {id} 必须是安全的图片 ID");
            if (string.IsNullOrWhiteSpace(id) || vm.SayHistory.Count != 0 || directions.HasCommands)
                throw new InvalidDataException("剧本须声明一个有名字的事件，并把台词写在事件内");
            await vm.CallAsync(hook.Handler, fallbackSourceFile: path);
            if (vm.SayHistory.Count == 0)
                throw new InvalidDataException($"事件 {id} 缺少对白");

            var player = new EraDialoguePlayer(vm.Backend, vm.Compiler.Catalog.KojoCatalog);
            if (directions.HasTrailing(vm.SayHistory.Count))
                throw new InvalidDataException("场景或动作后缺少发言");
            var stage = new StoryDirections(names);
            var speech = vm.SayHistory.Select(line =>
            {
                var actor = speakers[line.Speaker.Read<LuaTable>()];
                var plan = player.Plan(line.Text, line.Options);
                if (plan.SpeakerIds.Count > 0 && plan.SpeakerIds[0] != actor.Id)
                    throw new InvalidDataException($"合说首位角色须为 {actor.Id}");
                foreach (string participant in plan.SpeakerIds)
                    if (!names.ContainsKey(participant))
                        throw new InvalidDataException($"未知合说角色 {participant}");
                return new SceneTexts.Speech(actor.Id, plan.SpeakerName(actor.Name, key => names[key]), line.Expression, plan);
            }).ToArray();
            var texts = new SceneTexts(path, script.KojoTexts, speech, languages);
            var lines = speech.Select((line, index) => StoryPresentation.Compile(line, texts.Translate(line.Plan, index),
                path, stage, directions.ForLine(index))).ToArray();
            return new CompiledScene(path, id, lines, texts.Named);
        }
        catch (Exception e)
        {
            throw new InvalidDataException($"{path} {e.Message}", e);
        }
    }
}
