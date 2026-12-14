using System.Buffers.Binary;
using System.Text;
using EgoPro.Backend.CardAuthoring;
using Xunit;
using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.NativeApi.Edo;
using YGOProSharp.NativeApi.Kcg;

namespace EgoPro.Backend.Tests;

/// <summary>用两张原创样例打到效果结算。两种核心各自建局，只检查相同的操作和结果。</summary>
public sealed class CardForgeDuelTests
{
    // 测试只注入两张样例依赖的常量与辅助函数，无外部卡库依赖。
    private const string Helpers = """
        function GetID() return self_table,self_code end
        aux={Stringid=function(code,i) return code*16+i end}
        CATEGORY_DRAW=0x10000
        CATEGORY_RECOVER=0x100000
        EFFECT_TYPE_SINGLE=1
        EFFECT_TYPE_TRIGGER_O=128
        EFFECT_FLAG_DELAY=0x10000
        EFFECT_TYPE_ACTIVATE=16
        EVENT_SUMMON_SUCCESS=1100
        EVENT_FREE_CHAIN=1002
        REASON_EFFECT=64
        """;

    [Theory]
    [InlineData("01_90107101.ers", "edo", GameMessage.Draw, 1)]
    [InlineData("01_90107101.ers", "kcg", GameMessage.Draw, 1)]
    [InlineData("02_90107102.ers", "edo", GameMessage.Recover, 600)]
    [InlineData("02_90107102.ers", "kcg", GameMessage.Recover, 600)]
    public void EffectResolvesOnceAndReturnsToMainPhase(string file, string engine, GameMessage expected, int amount)
    {
        using var reader = new StreamReader(GetType().Assembly.GetManifestResourceStream("Workshop." + file)!);
        var card = CardDefinition.Read(reader.ReadToEnd(), file);
        var script = Encoding.UTF8.GetBytes(OcgLuaWriter.Generate(card));
        byte[]? Read(string name) => Path.GetFileName(name) == $"c{card.Code}.lua" ? script : null;
        int TypeOf(uint id) => id == card.Code ? (card.Monster ? 0x21 : 0x02) : 0x11;
        var errors = new List<string>();

        if (engine == "edo")
        {
            using var duel = EdoDuelSession.Create(new EdoDuelOptions
            {
                Seed = [1, 2, 3, 4], ScriptReader = Read, LogHandler = (msg, _) => errors.Add(msg),
                CardReader = id => new EdoCardData { Code = id, Type = (EdoCardType)TypeOf(id), Level = 4,
                    Race = (EdoRace)32, Attribute = (EdoAttribute)8, Attack = 1500, Defense = 1200 }
            });
            Assert.True(duel.LoadScript("helpers.lua", Helpers));
            Play((id, p) => duel.AddCard(id, p, p, EdoLocation.Deck), duel.Start,
                () => duel.Process() == EdoDuelStatus.Awaiting, () => duel.GetMessageFrames().Select(f => f.RawPayload),
                duel.SetResponseInt32, bytes => duel.SetResponse(bytes));
        }
        else
        {
            using var duel = KcgDuelSession.Create(new KcgDuelOptions
            {
                Seed = [1, 2, 3, 4], ScriptReader = Read, LogHandler = (msg, _) => errors.Add(msg),
                CardReader = id => new KcgCardData { Code = id, Type = (KcgCardType)TypeOf(id), Level = 4,
                    Race = (KcgRace)32, Attribute = (KcgAttribute)8, Attack = 1500, Defense = 1200 }
            });
            Assert.True(duel.LoadScript("helpers.lua", Helpers));
            Play((id, p) => duel.AddCard(id, p, p, KcgLocation.Deck), duel.Start,
                () => duel.Process() == KcgDuelStatus.Awaiting, () => duel.GetMessageFrames().Select(f => f.RawPayload),
                duel.SetResponseInt32, bytes => duel.SetResponse(bytes));
        }
        Assert.Empty(errors);

        void Play(Action<uint, byte> add, Action start, Func<bool> step, Func<IEnumerable<byte[]>> read,
            Action<int> answer, Action<byte[]> place)
        {
            for (byte player = 0; player < 2; player++)
                for (uint i = 0; i < 15; i++)
                    add(player == 0 && i == 14 ? (uint)card.Code : 90000500 + i, player);
            start();
            bool acted = false;
            var results = new List<int>();
            for (int batch = 0; batch < 128; batch++)
            {
                bool waiting = step();
                var frames = read().ToArray();
                foreach (var frame in frames)
                    if (acted && (GameMessage)frame[0] == expected && frame[1] == 0)
                        results.Add(BinaryPrimitives.ReadInt32LittleEndian(frame.AsSpan(2)));
                if (!waiting) continue;
                switch ((GameMessage)frames[^1][0])
                {
                    case GameMessage.SelectIdleCmd when acted:
                        Assert.Equal(amount, Assert.Single(results));
                        return;
                    case GameMessage.SelectIdleCmd:
                        acted = true;
                        answer(card.Monster ? 0 : 5); // 首个可召唤或可发动候选
                        break;
                    case GameMessage.SelectPlace: place([0, (byte)(card.Monster ? 4 : 8), 2]); break;
                    case GameMessage.SelectEffectYn or GameMessage.SelectYesNo: answer(1); break;
                    case GameMessage.SelectChain: answer(-1); break;
                    default: Assert.Fail($"意外询问 {frames[^1][0]}"); break;
                }
            }
            Assert.Fail("效果未能在限定步数内结算。");
        }
    }
}
