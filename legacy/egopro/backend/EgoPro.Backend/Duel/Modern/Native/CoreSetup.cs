using System.Runtime.InteropServices;
using YGOProSharp.Abstractions.Ocg;

namespace EgoPro.Backend.Duel.Modern;

internal sealed record CoreSetup(OcgRuntimeOptions Options, ulong[] Seed, bool NoShuffle,
    uint Lp, uint Hand, uint Draw, Action<string> Report)
{
    internal byte[]? Script(string name) =>
        Options.ScriptProvider.TryGetScript(name, out var bytes) ? bytes : null;

    // 旧卡库以 16 个 ushort 定长存储系列码。只拷贝实际的非零项。
    internal static ushort[] SetCodes(OcgCardData data)
    {
        var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref data, 1));
        var codes = MemoryMarshal.Cast<byte, ushort>(bytes.Slice(SetCodeOffset, OcgCoreConstants.SetCodeCount * sizeof(ushort)));
        int end = codes.IndexOf((ushort)0);
        return (end < 0 ? codes : codes[..end]).ToArray();
    }

    private static readonly int SetCodeOffset = Marshal.OffsetOf<OcgCardData>(nameof(OcgCardData.SetCode)).ToInt32();
}
