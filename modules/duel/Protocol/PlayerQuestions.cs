using System.Buffers.Binary;
using System.Collections.Immutable;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.AgentBridge;

namespace EgoPro.Duel.Protocol;

/// <summary>传统核心的真人选择。补足 AgentBridge 未提供的逐卡数量、排序原位置和素材数值。</summary>
internal static class PlayerQuestions
{
    public static PlayerPrompt Project(AgentPendingPrompt prompt, ReadOnlySpan<byte> message, long ticket,
        Func<AgentLegalActionChoice, PlayerChoice> project)
    {
        if (prompt.PromptType == "sort_card") return Sort(prompt, message, ticket, project);
        var choices = prompt.Choices.Select(project).ToArray();
        var result = new PlayerPrompt(ticket, prompt.PromptType, prompt.CanCancel,
            prompt.MinSelect, prompt.MaxSelect, prompt.SupportsMultiSelect, [.. choices]);
        switch (prompt.PromptType)
        {
            case "select_counter":
                Require(message.Length >= 7 && message[0] == (byte)GameMessage.SelectCounter &&
                    message[6] == choices.Length && choices.Length is >= 1 and <= 32 &&
                    message.Length == 7 + 9 * choices.Length);
                int amount = UInt16(message, 4);
                for (int i = 0; i < choices.Length; i++)
                    choices[i] = choices[i] with { Value = UInt16(message, 14 + i * 9), Label = "" };
                Require(amount > 0 && choices.Sum(c => c.Value) >= amount);
                return result with { Min = amount, Max = amount, Multi = true,
                    CounterType = UInt16(message, 2), Choices = [.. choices] };
            case "select_tribute":
                Require(message.Length >= 6 && message[0] == (byte)GameMessage.SelectTribute &&
                    message.Length == 6 + message[5] * 8 && message[5] <= choices.Length);
                for (int i = 0; i < message[5]; i++)
                    choices[i] = choices[i] with { Value = Math.Max(1, (int)message[13 + i * 8]) };
                return result with { Choices = [.. choices] };
            case "select_sum":
                Require(message.Length >= 11 && message[0] == (byte)GameMessage.SelectSum);
                int must = message[9], countOffset = 10 + must * 11;
                Require(message.Length == countOffset + 1 + choices.Length * 11 && message[countOffset] == choices.Length);
                int min = 0, max = 0;
                for (int i = 0; i < must; i++)
                {
                    int a = UInt16(message, 17 + 11 * i), b = UInt16(message, 19 + 11 * i);
                    min += b > 0 ? Math.Min(a, b) : a;
                    max += Math.Max(a, b);
                }
                for (int i = 0; i < choices.Length; i++)
                {
                    int offset = countOffset + 8 + 11 * i;
                    choices[i] = choices[i] with { Value = UInt16(message, offset), Alternative = UInt16(message, offset + 2) };
                }
                var sum = new SumRequirement(message[1] == 0, BinaryPrimitives.ReadInt32LittleEndian(message[3..]), min, max);
                return result with { Sum = sum, Choices = [.. choices] };
            default:
                return result;
        }
    }

    private static PlayerPrompt Sort(AgentPendingPrompt prompt, ReadOnlySpan<byte> message, long ticket,
        Func<AgentLegalActionChoice, PlayerChoice> project)
    {
        int count = prompt.MaxSelect;
        Require(count is > 0 and <= 64 && message.Length == 3 + count * 7 && message[2] == count &&
            (GameMessage)message[0] is GameMessage.SortCard or GameMessage.SortChain);
        var choices = ImmutableArray.CreateBuilder<PlayerChoice>(count + 1);
        for (int i = 0; i < count; i++)
        {
            int code = BinaryPrimitives.ReadInt32LittleEndian(message[(3 + i * 7)..]);
            choices.Add(project(new AgentLegalActionChoice(i, "sort_item", "", code)));
        }
        choices.Add(new PlayerChoice(count, "keep_order", "", 0, "", "", "", -1, ""));
        string type = message[0] == (byte)GameMessage.SortChain ? "sort_chain" : "sort_card";
        return new PlayerPrompt(ticket, type, false, count, count, true, choices.MoveToImmutable());
    }

    private static int UInt16(ReadOnlySpan<byte> message, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(message[offset..]);

    private static void Require(bool valid)
    {
        if (!valid) throw new InvalidDataException("真人席收到不完整或不支持的选择询问");
    }
}
