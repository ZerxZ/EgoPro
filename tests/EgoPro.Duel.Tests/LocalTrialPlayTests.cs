using System.Threading.Channels;
using EgoPro.Content;
using Xunit;
using Xunit.Abstractions;

namespace EgoPro.Duel.Tests;

[Collection(nameof(NativeArena))]
public sealed class LocalTrialPlayTests(ITestOutputHelper output)
{
    internal static Dictionary<string, string> Package(bool includeAddon = true)
    {
        var files = ReadFiles(Path.Combine(AppContext.BaseDirectory, "starcity"));
        if (!includeAddon) return files;
        string mod = Path.Combine(AppContext.BaseDirectory, "ryugu_sisters");
        ContentAddons.Include(files, "ryugu_sisters", File.ReadAllText(Path.Combine(mod, "mod.ers")), ReadFiles(mod));
        return files;

        static Dictionary<string, string> ReadFiles(string root) =>
            Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Where(f => Path.GetExtension(f) is ".erc" or ".lua")
                .ToDictionary(f => Path.GetRelativePath(root, f).Replace('\\', '/'), File.ReadAllText);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FreePlayMixesPackageAndAddonWithAnInstalledPreset(bool tag)
    {
        string? client = Environment.GetEnvironmentVariable("EGOPRO_TEST_FREE_PLAY");
        if (string.IsNullOrWhiteSpace(client)) return;
        Assert.True(client is "mdpro" or "ygopro" or "ygopro2");
        await Run(client, free: true, tag: tag);
    }

    [Fact]
    public async Task ConfirmedDesktopSourceResolvesAnOpeningSpellAgainstABuiltInDeck()
    {
        string? client = Environment.GetEnvironmentVariable("EGOPRO_TEST_LOCAL_TRIAL");
        if (string.IsNullOrWhiteSpace(client)) return;
        Assert.True(client is "ygopro" or "mdpro" or "ygopro2");
        await Run(client, free: false, tag: false);
    }

    private async Task Run(string client, bool free, bool tag)
    {
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var files = Package(free);
        var decks = DeckReader.Read(files);
        var opponent = decks.Single(d => d.Id == "astral_mecha");
        var partner = free ? decks.Single(d => d.Id == "ryugu_oath") : opponent;

        // 12 种无场上对象的伤害或回复魔法各三张，另配四张包内卡。自由组保留三位龙宫姐妹。
        int[] selected = [19523799, 76103675, 46130346, 46918794, 73134081, 84257639,
            11868825, 20871001, 38199696, 66719324, 47852924, 70368879];
        var trial = opponent with
        {
            Id = "trial:local", Cover = selected[0], Extra = [],
            Main = [.. selected.SelectMany(id => Enumerable.Repeat(id, 3)), .. partner.Main.Take(4)]
        };
        var replies = Channel.CreateUnbounded<PlayerReply>();
        bool submitted = false, announced = false, resolved = false;
        string stage = "读取卡库";
        DuelReport result;
        try
        {
            var cards = LocalCardDatabase.Load(LocalCardSource.Resolve("", client).Database, limit.Token);
            stage = "准备脚本";
            if (free)
            {
                // 额外加入十二阶超量及本库的超量异画，核对原卡脚本注册与额外分区。
                const int zeus = 90448279;
                var alternate = cards.First(c => (c.Type & 0x800000) != 0 && c.AlsoCode > 0 && c.AlsoCode != zeus);
                trial = trial with { Extra = [zeus, alternate.Id] };
                var preset = LocalDeckLibrary.Load([(client, "")], cards, limit.Token)
                    .Single(d => d.BotKey == "AI_DarkMagician");
                var recipe = WindBotDecks.Read(preset.Ydk);
                opponent = opponent with { Id = "client:bot", Tag = preset.BotKey,
                    Main = recipe.Main, Extra = recipe.Extra, Cover = recipe.Main[0] };
            }
            int[] confirmed = free ? [.. selected, .. trial.Extra, .. opponent.Main, .. opponent.Extra] : selected;
            var source = LocalDuelSource.Load(client, "", cards, confirmed, limit.Token);
            stage = "注册混合卡组";
            var arena = free
                ? NativeArena.ForFreePlay(files, tag ? [trial, opponent, partner] : [trial, opponent], source)
                : new NativeArena(files, [trial, opponent], localTrial: source);
            stage = "真人席对局";
            result = tag
                ? await arena.PlayTagAsync([trial.Id, partner.Id, opponent.Id, opponent.Id], PartnerMode.Share,
                    replies.Reader, Receive, limit.Token)
                : await arena.PlayAsync(trial.Id, opponent.Id, replies.Reader, Receive, limit.Token,
                    observer: frame => announced |= frame.Voices.Any(v => v.Seat == 0 && v.Kind == "activate"));
        }
        catch (Exception ex)
        {
            // 原生错误与第三方脚本异常可能含绝对路径、卡文或脚本内容。
            throw new InvalidOperationException($"本地试战在{stage}时失败（{ex.GetType().Name}）");
        }
        Assert.True(submitted && (tag || announced) && resolved, $"提交={submitted} 公开发动={announced} 结算={resolved}");
        Assert.Equal(tag ? 4 : 2, result.Seats.Count);
        Assert.All(result.Seats, seat => Assert.Equal(seat.Requests, seat.Replies));
        Assert.Equal(0, result.SpectatorPrompts);
        output.WriteLine($"本机试战通过，回合 {result.Turns}，公开连锁 {result.Chains}，结果 {result.Winner}");

        void Receive(PlayerFrame frame)
        {
            if (submitted && frame.Board.ActiveTeam == "A")
                resolved |= frame.Cues.Any(c => c.Kind is "damage" or "recover" && c.Amount > 0 && c.ChainId > 0 && c.Link == 1);
            if (frame.Prompt is not { } ask) return;
            if (ask.Id > 180) throw new InvalidOperationException();
            var spell = !submitted && ask.Type == "select_idle_cmd"
                ? ask.Choices.FirstOrDefault(c => c.Kind == "activate" && selected.Contains(c.Code)) : null;
            submitted |= spell != null;
            var pick = spell ?? ask.Choices.FirstOrDefault(c => c.Kind is "pass_chain" or "to_end_phase" or "finish" or "no");
            int[] indices = pick != null ? [pick.Index] : [.. ask.Choices.Take(Math.Max(1, ask.Min)).Select(c => c.Index)];
            replies.Writer.TryWrite(new(frame.Board.Session, ask.Id, indices));
        }
    }
}
