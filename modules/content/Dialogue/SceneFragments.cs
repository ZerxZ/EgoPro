using EraScript;
using EraScript.FileSystem;

namespace EgoPro.Content;

/// <summary>场景 VM 只挂载包内独立片段。未使用的片段也在加载内容时检查。</summary>
internal static class SceneFragments
{
    internal static IEraFileSystem Load(IReadOnlyDictionary<string, string> files)
    {
        var compiler = new EraCompiler(ScriptSandbox.CreateCatalog());
        var fragments = new EraMemoryFileSystem(readOnly: true);
        foreach (var (path, text) in files)
        {
            if (!path.StartsWith("scripts/fragments/", StringComparison.Ordinal) ||
                !path.EndsWith(".erk", StringComparison.Ordinal)) continue;
            var result = compiler.Compile(text, path, strictFileSeparation: true);
            if (!result.Success || result.Ast is not { IsFragmentLibrary: true })
                throw new InvalidDataException($"{path} 只允许独立 @FRAGMENT 库。{string.Join(" ", result.Diagnostics)}");
            fragments.AddFile(path, text);
        }
        return fragments;
    }
}
