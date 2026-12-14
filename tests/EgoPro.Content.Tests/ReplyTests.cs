using Xunit;

namespace EgoPro.Content.Tests;

public sealed partial class PackReaderTests
{
    [Fact]
    public void EachReplyFinishesAtADifferentScene()
    {
        var pack = PackReader.Load(Sample().Reverse().ToDictionary(StringComparer.Ordinal));
        Assert.Equal(["wait", "sail"], pack.Replies.Select(r => r.Id));
        Assert.Equal(["在店里等你", "搭船去接你"], pack.Replies.Select(r => r.Title));
        Assert.Equal(["reply_wait", "reply_sail"], pack.Replies.Select(r => r.Scene));
        foreach (var reply in pack.Replies)
        {
            var lines = pack.Scenes[reply.Scene];
            Assert.Equal(3, lines.Length);
            Assert.Contains("三分钟", lines[0].Text);
            Assert.All(lines, line => Assert.Contains(pack.Rivals, r => r.Id == line.SpeakerId));
        }
    }

    [Fact]
    public void StoryWithoutRepliesStillLoads()
    {
        var files = Sample().Where(entry => !entry.Key.StartsWith("data/replies/", StringComparison.Ordinal)
                                            && !entry.Key.StartsWith("scripts/scenes/reply_", StringComparison.Ordinal))
            .ToDictionary(StringComparer.Ordinal);
        var pack = PackReader.Load(files);
        Assert.Empty(pack.Replies);
        Assert.DoesNotContain(pack.Scenes.Keys, id => id.StartsWith("reply_", StringComparison.Ordinal));
        Assert.All(pack.Activities, activity => Assert.Contains(activity.Scene, pack.Scenes.Keys));
    }

    [Theory]
    [InlineData("搭船去接你", "")]
    [InlineData("reply_sail", "")]
    [InlineData("reply_sail", "missing_scene")]
    [InlineData("reply_sail", "intro")]
    [InlineData("reply_sail", "arrival")]
    [InlineData("reply_sail", "shop")]
    [InlineData("reply_sail", "reply_wait")]
    [InlineData("reply(\"sail\")", "reply(\"wait\")")]
    public void InvalidReplyPointsToItsOwnDeclaration(string original, string replacement)
    {
        const string path = "data/replies/02_sail.erc";
        var files = Sample();
        files[path] = files[path].Replace(original, replacement);
        var failure = Assert.Throws<InvalidDataException>(() => PackReader.Load(files));
        Assert.Contains(path, failure.Message);
    }
}
