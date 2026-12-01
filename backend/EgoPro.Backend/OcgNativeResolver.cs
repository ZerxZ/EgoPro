using System.Reflection;
using System.Runtime.InteropServices;
using YGOProSharp.NativeApi;

namespace EgoPro.Backend;

/// <summary>
/// 确保在 Godot 4.7 编辑器、dotnet test 与独立导出环境下均能可靠解析 <c>ocgcore</c> 原生动态库。
/// </summary>
public static class OcgNativeResolver
{
    private static int s_initialized;

    public static void EnsureInitialized()
    {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0)
            return;

        NativeLibrary.SetDllImportResolver(typeof(NativeOcgRuntime).Assembly, ResolveNativeLibrary);
    }

    private static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (!string.Equals(libraryName, "ocgcore", StringComparison.OrdinalIgnoreCase))
            return IntPtr.Zero;

        (string rid, string fileName) = GetPlatformNativeInfo();
        string baseDir = AppContext.BaseDirectory;

        string[] candidates =
        [
            Path.Combine(baseDir, fileName),
            Path.Combine(baseDir, "runtimes", rid, "native", fileName),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "YGOProSharp", "YGOProSharp.Native", "lib", rid, fileName)),
            @"C:\RiderProject\YGOProSharp\YGOProSharp.Native\lib\" + rid + @"\" + fileName,
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out IntPtr handle))
                return handle;
        }

        return IntPtr.Zero;
    }

    private static (string Rid, string FileName) GetPlatformNativeInfo()
    {
        if (OperatingSystem.IsWindows())
        {
            string arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "win-arm64" : "win-x64";
            return (arch, "ocgcore.dll");
        }

        if (OperatingSystem.IsMacOS())
        {
            string arch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
            return (arch, "libocgcore.dylib");
        }

        string linuxArch = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
        return (linuxArch, "libocgcore.so");
    }
}
