using EraScript.Runtime;
using EraScript.Runtime.Abstractions;
using EraScript.Semantics;

namespace EgoPro.Content;

internal static class ScriptSandbox
{
    // 独立片段预检与正式脚本共用宿主表情词表。每次创建新目录，隔离各文件的角色声明。
    internal static HostTypeCatalog CreateCatalog() =>
        HostTypeCatalog.CreateDefault().AddDefaultExpressions(
            "serious", "annoyed", "sad", "proud", "brick_panic", "yandere", "stream_caught");

    // 一个文件一个裸 VM，不注册文件系统、工作区、标准库或跨脚本共享状态。
    public static EraRuntime Open() =>
        new EraRuntime(CreateCatalog()).UseSandboxLimits(new EraSandboxLimits(25_000, TimeSpan.FromSeconds(1)));
}
