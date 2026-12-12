using System.Buffers.Binary;
using YGOProSharp.NativeApi.Edo;

namespace EgoPro.Backend.Duel.Modern;

/// <summary>EDO 和 KCG 均在每条消息前写入独立的 32 位长度。坏帧不能吞掉后续询问。</summary>
internal static class ModernFrames
{
    public static void Enqueue(ReadOnlySpan<byte> data, Queue<byte[]> frames)
    {
        while (!data.IsEmpty)
        {
            if (data.Length < sizeof(int)) throw new InvalidDataException("Truncated OCG frame header.");
            int size = BinaryPrimitives.ReadInt32LittleEndian(data);
            data = data[sizeof(int)..];
            if (size <= 0 || size > data.Length) throw new InvalidDataException($"Invalid OCG frame length {size}.");
            ReadOnlySpan<byte> frame = data[..size];
            switch ((EdoMessageType)frame[0])
            {
                case EdoMessageType.RemoveCards:
                    ModernFrameMoves.RemoveCards(frame, frames);
                    break;
                case EdoMessageType.SwapGraveDeck:
                    ModernFrameMoves.ReturnExtraCards(frame, frames);
                    frames.Enqueue(frame.ToArray());
                    break;
                default:
                    frames.Enqueue(frame.ToArray());
                    break;
            }
            data = data[size..];
        }
    }
}
