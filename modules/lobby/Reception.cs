using EgoPro.Domain;
using EgoPro.Journey;

namespace EgoPro.Lobby;

public sealed class Reception(StoryPack pack, string? directory = null)
{
    public Reading Conversation { get; } = new(pack, directory, lobby: true);
    public bool RegisterAfter { get; private set; }
    public Duelist? Visitor { get; private set; }
    public string Location { get; private set; } = "";

    public void Greet(string scene, string family, Duelist? visitor, bool register = false)
    {
        Conversation.Open(scene, visitor: visitor);
        Location = family;
        RegisterAfter = register;
        Visitor = visitor;
    }

    public void Talk(string id, Duelist? visitor)
    {
        var actor = Find(id);
        Greet(actor.Scene, actor.Family, visitor);
    }

    public string? GroupScene(IReadOnlyList<string> cast)
    {
        if (cast.Count < 2) return null;
        var ids = cast.ToHashSet(StringComparer.Ordinal);
        return pack.Scenes.FirstOrDefault(row => row.Key.StartsWith("welcome_", StringComparison.Ordinal)
            && ids.SetEquals(row.Value.SelectMany(line => line.SpeakerIds))).Key;
    }

    public void Meet(IReadOnlyList<string> cast, Duelist? visitor)
    {
        string scene = GroupScene(cast) ?? throw new CampaignException("error.intent");
        Greet(scene, Find(cast[0]).Family, visitor);
    }

    public Resident Find(string id) =>
        pack.Residents.FirstOrDefault(r => r.Id == id) ?? throw new CampaignException("error.intent");
}
