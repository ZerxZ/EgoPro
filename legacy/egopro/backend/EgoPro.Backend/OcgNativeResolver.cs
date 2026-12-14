using System.Reflection;
using System.Runtime.InteropServices;
using YGOProSharp.NativeApi;

namespace EgoPro.Backend;

/// <summary>
/// 确保在 Godot 4.7 编辑器、dotnet test、Windows/Linux/macOS 独立导出以及 Android APK 环境下
/// 均能可靠解析 <c>ocgcore</c> 原生动态库。
/// </summary>
public static class OcgNativeResolver
{
    private static int s_initialized;

    public static void EnsureInitialized()
    {
        if (Interlocked.Exchange(ref s_initialized, 1) != 0)
            return;

        NativeLibrary.SetDllImportResolver(typeof(NativeOcgRuntime).Assembly, ResolveNativeLibrary);
        NativeLibrary.SetDllImportResolver(typeof(YGOProSharp.NativeApi.Edo.EdoDuelSession).Assembly, ResolveNativeLibrary);
        NativeLibrary.SetDllImportResolver(typeof(YGOProSharp.NativeApi.Kcg.KcgDuelSession).Assembly, ResolveNativeLibrary);
    }

    private static IntPtr ResolveNativeLibrary(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
    {
        if (libraryName is not ("ocgcore" or "ocgcore_edo" or "ocgcore_kcg"))
            return IntPtr.Zero;

        (string rid, string pattern) = GetPlatformNativeInfo();
        string fileName = pattern.Replace("ocgcore", libraryName, StringComparison.Ordinal);
        string project = libraryName switch
        {
            "ocgcore_edo" => "YGOProSharp.Native.Edo",
            "ocgcore_kcg" => "YGOProSharp.Native.Kcg",
            _ => "YGOProSharp.Native"
        };

        // Android APK 的原生 .so 位于 nativeLibraryDir，必须优先由系统 dlopen 按短名加载
        if (OperatingSystem.IsAndroid())
        {
            if (NativeLibrary.TryLoad(fileName, assembly, DllImportSearchPath.ApplicationDirectory | DllImportSearchPath.SafeDirectories, out IntPtr androidHandle))
                return androidHandle;
            if (NativeLibrary.TryLoad(fileName, out androidHandle))
                return androidHandle;
            if (NativeLibrary.TryLoad(libraryName, assembly, searchPath, out androidHandle))
                return androidHandle;
        }

        string baseDir = AppContext.BaseDirectory;
        string[] candidates =
        [
            Path.Combine(baseDir, fileName),
            Path.Combine(baseDir, "runtimes", rid, "native", fileName),
            // macOS .app bundle layout (EgoPro.app/Contents/Resources/data_* -> ../Frameworks or ../../Frameworks)
            Path.GetFullPath(Path.Combine(baseDir, "..", "Frameworks", fileName)),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "Frameworks", fileName)),
            Path.GetFullPath(Path.Combine(baseDir, "..", "MacOS", fileName)),
            Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "YGOProSharp", project, "lib", rid, fileName)),
        ];

        foreach (string candidate in candidates)
        {
            if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out IntPtr handle))
                return handle;
        }

        if (NativeLibrary.TryLoad(fileName, assembly, searchPath, out IntPtr fallbackHandle))
            return fallbackHandle;

        return IntPtr.Zero;
    }

    public static (string Rid, string FileName) GetPlatformNativeInfo() =>
        ResolvePlatformNativeInfo(
            isWindows: OperatingSystem.IsWindows(),
            isMacOs: OperatingSystem.IsMacOS(),
            isAndroid: OperatingSystem.IsAndroid(),
            arch: RuntimeInformation.ProcessArchitecture);

    public static (string Rid, string FileName) ResolvePlatformNativeInfo(
        bool isWindows,
        bool isMacOs,
        bool isAndroid,
        Architecture arch)
    {
        if (isAndroid)
        {
            string androidRid = arch switch
            {
                Architecture.Arm64 => "android-arm64",
                Architecture.X64 => "android-x64",
                Architecture.Arm => "android-arm",
                _ => "android-arm64",
            };
            return (androidRid, "libocgcore.so");
        }

        if (isWindows)
        {
            string winRid = arch == Architecture.Arm64 ? "win-arm64" : "win-x64";
            return (winRid, "ocgcore.dll");
        }

        if (isMacOs)
        {
            string osxRid = arch == Architecture.Arm64 ? "osx-arm64" : "osx-x64";
            return (osxRid, "libocgcore.dylib");
        }

        string linuxRid = arch == Architecture.Arm64 ? "linux-arm64" : "linux-x64";
        return (linuxRid, "libocgcore.so");
    }
}
