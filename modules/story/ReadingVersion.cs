using System.Security.Cryptography;
using System.Text;
using EgoPro.Domain;

namespace EgoPro.Journey;

internal static class ReadingVersion
{
    internal static string Compute(string scene, StoryLine[] lines)
    {
        // 角色、正文、语音或停顿变化后弃用旧位置。相同文本在不同场景独立计数。
        using var buffer = new MemoryStream();
        using var writer = new BinaryWriter(buffer, Encoding.UTF8);
        writer.Write(scene);
        foreach (var line in lines)
        {
            writer.Write(line.SpeakerId);
            writer.Write(line.Expression);
            writer.Write(line.ContentKey);
            writer.Write(line.OriginalText ?? line.Text);
            // 独立指令不在台词正文中，必须参与存档版本。
            writer.Write(line.Beats.Length);
            foreach (var beat in line.Beats)
            {
                writer.Write(beat.Directions.Length);
                foreach (var direction in beat.Directions)
                {
                    writer.Write(direction.Scene?.Background ?? "");
                    writer.Write(direction.Scene?.Transition ?? "");
                    writer.Write(direction.Scene?.Seconds ?? 0);
                    writer.Write(direction.Motion?.Preset ?? "");
                    writer.Write(direction.Motion?.Seconds ?? 0);
                    writer.Write(direction.Camera?.Anchor ?? "");
                    writer.Write(direction.Camera?.Zoom ?? 1);
                    writer.Write(direction.Camera?.Seconds ?? 0);
                    writer.Write(direction.Cast?.Length ?? -1);
                    foreach (var actor in direction.Cast ?? [])
                    {
                        writer.Write(actor.Id);
                        writer.Write(actor.Expression);
                        writer.Write(actor.Appearance);
                        writer.Write(actor.BlendSeconds);
                        writer.Write(actor.Position);
                        writer.Write(actor.Seconds);
                    }
                }
            }
        }
        return Convert.ToHexString(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
    }
}
