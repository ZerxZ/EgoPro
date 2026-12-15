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
            case "announce_number":
                // 线上值是可选数字，回答仍为候选序号。数字本身不表示货币、LP 或数量。
                Require(message.Length >= 3 && message[0] == (byte)GameMessage.AnnounceNumber &&
                    message[2] == choices.Length && choices.Length > 0 && message.Length == 3 + choices.Length * 4);
                for (int i = 0; i < choices.Length; i++)
                {
                    Require(choices[i].Index == i && choices[i].Kind == "number");
                    int number = BinaryPrimitives.ReadInt32LittleEndian(message[(3 + 4 * i)..]);
                    choices[i] = choices[i] with { Value = number, Label = number.ToString(System.Globalization.CultureInfo.InvariantCulture) };
                }
                return result with { Choices = [.. choices] };
            case "select_chain":
                // MSG_SELECT_CHAIN 的 spe_count 标记匹配当前时点的候选数。未知格式保留人工询问。
                if (message.Length < 12 || message[0] != (byte)GameMessage.SelectChain ||
                    message[2] == 0 || message.Length != 12 + message[2] * 14 ||
                    message[2] != choices.Count(c => c.Kind == "chain_activate")) return result;
                return result with { FreeChainWindow = message[3] == 0 && prompt.CanCancel &&
                    choices.Any(c => c.Kind == "pass_chain") };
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
                return Sum(result, message, choices);
            default:
                return result;
        }
    }

    private static PlayerPrompt Sum(PlayerPrompt prompt, ReadOnlySpan<byte> message, PlayerChoice[] choices)
    {
        Require(message.Length >= 11 && message[0] == (byte)GameMessage.SelectSum && message[1] <= 1);
        int must = message[9], countOffset = 10 + must * 11;
        Require(message.Length == countOffset + 1 + choices.Length * 11 && message[countOffset] == choices.Length);
        // Server 的应答上限为 64 字节。计数字节及每个已锁定素材的占位由 AgentBridge 写入。
        int max = Math.Min(prompt.Max, Math.Min(63 - must, choices.Length));
        Require(prompt.Min <= max);
        bool exact = message[1] == 0;
        var locked = ImmutableArray.CreateBuilder<MaterialValue>(must);
        for (int i = 0; i < must; i++)
            locked.Add(Material(message, 17 + i * 11, exact));
        for (int i = 0; i < choices.Length; i++)
        {
            var value = Material(message, countOffset + 8 + i * 11, exact);
            choices[i] = choices[i] with { Value = value.Value, Alternative = value.Alternative };
        }
        var sum = new SumRequirement(exact, BinaryPrimitives.ReadInt32LittleEndian(message[3..]), locked.MoveToImmutable());
        return prompt with { Sum = sum, Max = max, Choices = [.. choices] };
    }

    private static MaterialValue Material(ReadOnlySpan<byte> message, int offset, bool exact)
    {
        int first = UInt16(message, offset), second = UInt16(message, offset + 2);
        // 最高位标记单个 31 位数。当前本地合计预览只支持双值，不能按两个等级交给玩家。
        Require(second < 0x8000);
        return exact && first == 0 ? new(second) : new(first, second);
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
