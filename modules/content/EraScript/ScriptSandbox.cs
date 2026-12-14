using EraScript.Runtime;
using EraScript.Runtime.Abstractions;

namespace EgoPro.Content;

internal static class ScriptSandbox
{
    // 一个文件一个裸 VM，不注册文件系统、工作区、标准库或跨脚本共享状态。
    public static EraRuntime Open() =>
        new EraRuntime().UseSandboxLimits(new EraSandboxLimits(25_000, TimeSpan.FromSeconds(1)));
}
