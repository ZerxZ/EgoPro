using EgoPro.Domain;

namespace EgoPro.Journey;

// 故事进度取自选中的角色快照。查看时不进入世界，也不消费当日行动。
public sealed record ChapterSummary(string StatusKey, string Reply, int Found, ChapterLead[] Leads)
{
    public static bool AllClues(StoryPack pack, Duelist? profile) =>
        pack.Replies.Length > 0 && profile?.Discovered.Length == pack.Activities.Length;

    // 当日活动次数会刷新，首访剧情只由已确认的调查进度决定。
    public static string SceneFor(Activity activity, Duelist profile) =>
        activity.RepeatScene.Length > 0 && profile.Discovered.Contains(activity.Id)
            ? activity.RepeatScene : activity.Scene;

    public static ChapterSummary Read(StoryPack pack, Duelist? profile)
    {
        if (profile is null) return new("title.story", "", 0, []);
        var clues = profile.Discovered.ToHashSet(StringComparer.Ordinal);
        var leads = pack.Activities.Select(a => new ChapterLead(a.Title, clues.Contains(a.Id))).ToArray();
        var reply = pack.Replies.FirstOrDefault(r => r.Id == profile.ReplyId);
        var key = reply != null ? "chapter.sent"
            : AllClues(pack, profile) ? "letter.title"
            : pack.Replies.Length > 0 ? "letter.locked" : "city.heading";
        return new(key, reply?.Title ?? "", clues.Count, leads);
    }
}

public sealed record ChapterLead(string Title, bool Found);
