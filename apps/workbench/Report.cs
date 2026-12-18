using EgoPro.Authoring;

namespace EgoPro.Workbench;

internal static class Report
{
    internal static void WriteCard(TextWriter output, ProjectReview project, int id, bool preview)
    {
        var card = project.FindCard(id) ?? throw new InvalidDataException($"找不到卡片 {id}");
        output.WriteLine($"卡片 [{id}] {card.Name}  ·  {card.Print}");
        if (preview) output.WriteLine(card.Desc);
    }

    internal static void Write(TextWriter output, ProjectReview project, SceneQuery query,
        string[] selected, bool preview)
    {
        var pack = project.Pack;
        output.WriteLine($"{pack.Id}  ·  宿敌 {pack.Rivals.Length}  住民 {pack.Residents.Length}  活动 {pack.Activities.Length}  回信 {pack.Replies.Length}  " +
                         $"场景 {selected.Length}/{pack.Scenes.Count}  预组 {pack.PlayDecks.Length}（故事 {pack.Decks.Length}、自由追加 {pack.FreeDecks.Length}）  卡片 {project.CardCount}");
        output.WriteLine($"初始 {pack.StartingDp} DP  ·  界面文本 {pack.Texts.Count}  ·  图像映射问题 {project.ArtErrors.Count}");
        if (selected.Length == pack.Scenes.Count)
        {
            foreach (var deck in pack.Decks) output.WriteLine($"故事预组 [{deck.Id}] {deck.Name}");
            foreach (var deck in pack.FreeDecks) output.WriteLine($"自由追加 [{deck.Id}] {deck.Name}");
        }
        var scope = selected.ToHashSet(StringComparer.Ordinal);
        void DuelLines(string id)
        {
            if (!preview || !pack.DuelLines.TryGetValue(id, out var lines)) return;
            foreach (var (label, pool) in new[] { ("抽卡阶段", lines.Draw), ("发动", lines.Activate), ("连锁", lines.Chain) })
                if (pool.Length > 0) output.WriteLine($"     {label}  {string.Join(" / ", pool)}");
        }
        foreach (var actor in pack.Rivals.Where(r => query.Rival == null || r.Id == query.Rival))
        {
            var scenes = selected.Where(id => pack.Scenes[id].Any(line => line.SpeakerIds.Contains(actor.Id))).ToList();
            if (scenes.Count == 0 && selected.Length < pack.Scenes.Count) continue;
            output.WriteLine($"角色 [{actor.Id}] {actor.Name}  ·  {project.Portraits[actor.Portrait]}  →  {string.Join("、", scenes)}");
            DuelLines(actor.Id);
        }
        foreach (var actor in pack.Residents.Where(r => query.Resident == null || r.Id == query.Resident))
        {
            var scenes = selected.Where(id => pack.Scenes[id].Any(line => line.SpeakerIds.Contains(actor.Id))).ToList();
            if (scenes.Count == 0) continue;
            output.WriteLine($"住民 [{actor.Id}] {actor.Name}  ·  {actor.Family}  ·  {actor.Role}  ·  {project.Portraits[actor.Portrait]}");
            output.WriteLine($"     日常 {actor.Scene}  ·  出场 {string.Join("、", scenes)}");
            if (actor.Keepsake is { } card)
                output.WriteLine($"     纪念卡 [{card.Edition}] {card.Lineage}  ·  {card.Motif}  ·  {card.Stars} 星  ·  {card.Aura}  ·  {card.Period} 秒");
            if (preview && actor.Keepsake is { Inscription.Length: > 0 } print)
                output.WriteLine($"     题词  {print.Inscription.Replace("\n", " / ")}  ·  {print.Credit}");
            if (preview) output.WriteLine($"     问候  {actor.Greeting}");
            DuelLines(actor.Id);
        }
        foreach (var activity in pack.Activities.Where(a => scope.Contains(a.Scene)
                     && (query.Activity == null || a.Id == query.Activity)))
        {
            output.WriteLine($"活动 [{activity.Id}] {activity.Title}  →  {activity.Scene}  ({activity.DpChange:+0;-0;0} DP)");
            output.WriteLine($"     {activity.Description}");
        }
        foreach (var reply in pack.Replies.Where(r => scope.Contains(r.Scene)))
            output.WriteLine($"回信 [{reply.Id}] {reply.Title}  →  {reply.Scene}");

        var cast = pack.Rivals.Select(r => (r.Id, r.Name))
            .Concat(pack.Residents.Select(r => (r.Id, r.Name)))
            .ToDictionary(r => r.Id, r => r.Name, StringComparer.Ordinal);
        foreach (string id in selected)
        {
            var lines = pack.Scenes[id];
            var speakers = lines.SelectMany(line => line.SpeakerIds).Distinct()
                .Select(key => $"{cast[key]} [{key}]");
            output.WriteLine($"场景 [{id}]  {lines.Length} 句  ·  {string.Join("、", speakers)}");
            if (!preview) continue;
            for (int i = 0; i < lines.Length; i++)
                output.WriteLine($"  {i + 1:00}  {lines[i].Speaker}  {lines[i].Text}");
        }
    }
}
