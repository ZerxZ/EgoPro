using YGOProSharp.Abstractions.Ocg.Enums;

namespace EgoPro.Backend.Duel.Modern;

internal sealed partial class ModernPrompts
{
    private static void ReadCommands(ref ProtocolCursor frame, bool effects)
    {
        int count = frame.Count();
        for (int i = 0; i < count; i++)
        {
            uint code = frame.UInt32();
            byte controller = frame.Byte();
            byte location = frame.Byte();
            byte sequence = frame.Narrow();
            uint description = 0;
            if (effects)
            {
                description = Description(frame.UInt64());
                if (frame.Byte() == 1) code |= 0x80000000; // EFFECT_CLIENT_MODE_RESOLVE
            }
            frame.WriteUInt32(code);
            frame.Write(controller);
            frame.Write(location);
            frame.Write(sequence);
            if (effects) frame.WriteUInt32(description);
        }
    }

    private static void ReadChains(ref ProtocolCursor frame)
    {
        byte special = frame.Byte();
        byte forced = frame.Byte();
        uint ownTiming = frame.UInt32();
        uint otherTiming = frame.UInt32();
        int count = frame.Count();
        frame.Write(special);
        frame.WriteUInt32(ownTiming);
        frame.WriteUInt32(otherTiming);
        for (int i = 0; i < count; i++)
        {
            uint code = frame.UInt32();
            byte controller = frame.Byte();
            byte location = frame.Byte();
            byte sequence = frame.Narrow();
            byte position = frame.Narrow();
            uint description = Description(frame.UInt64());
            // 经典协议逐项携带强制标记，现代协议整组共享。
            frame.Write(frame.Byte());
            frame.Write(forced);
            frame.WriteUInt32(code);
            frame.Write(controller);
            frame.Write(location);
            frame.Write(sequence);
            frame.Write(position);
            frame.WriteUInt32(description);
        }
    }

    private static void ReadLocation(ref ProtocolCursor frame)
    {
        frame.Copy(2);
        frame.Write(frame.Narrow());
        frame.Write(frame.Narrow());
    }

    private static ResponseLayout ReadSelection(ref ProtocolCursor frame, GameMessage kind)
    {
        frame.Copy(kind switch
        {
            GameMessage.SelectSum => 4, // 目标和
            GameMessage.SelectUnselect => 2, // 可结束、可取消
            _ => 1 // 可取消
        });
        frame.Write(frame.Narrow()); // min
        // 脚本允许给出超过实际候选总数的上限。
        frame.Write((byte)Math.Min(byte.MaxValue, frame.UInt32()));

        int mandatory = kind == GameMessage.SelectSum ? ReadCards(ref frame, kind) : 0;
        int candidates = ReadCards(ref frame, kind);
        if (kind == GameMessage.SelectUnselect)
            candidates += ReadCards(ref frame, kind);
        return new ResponseLayout(kind, mandatory, candidates);
    }

    private static int ReadCards(ref ProtocolCursor frame, GameMessage kind)
    {
        int count = frame.Count();
        for (int i = 0; i < count; i++)
        {
            frame.Copy(4); // 保持核心顺序，由 GameAnalyser 按请求方视角处理可见性。
            frame.Copy(2);
            frame.Write(frame.Narrow());
            switch (kind)
            {
                case GameMessage.SelectSum:
                    frame.Take(4); // 经典求和候选不传 position。
                    frame.Copy(4); // sum_param，低高各 16 位
                    break;
                case GameMessage.SelectTribute:
                    frame.Copy(1); // release_param
                    break;
                default:
                    frame.Write(frame.Narrow());
                    break;
            }
        }
        return count;
    }
}
