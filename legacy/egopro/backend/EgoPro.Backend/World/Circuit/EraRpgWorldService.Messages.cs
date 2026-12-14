namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private RpgNpcState? Contact(string page)
    {
        string id = CircuitRule("circuit_contact", page);
        return _state.Npcs.Find(n => n.IsUnlocked && !n.IsCardSpirit && n.Id == id);
    }

    private string ContactName(string page) =>
        Contact(page) is { } npc ? CharacterShortName(npc) : CircuitText("offline");

    private Dispatch MessagePage(string page)
    {
        bool rider = page == "hayate";
        string node = rider ? Circuit.Invitation : Circuit.Investigation;
        if (Contact(page) is not { } npc)
            return new(page, CircuitText("offline"), "", "", CircuitText("unavailable"), "", []);

        string art = node is "safe" or "hint" or "consent" or "sealed" or "archive" ? "harbor" : page;
        string schedule = GetNpcScheduleSummary(npc.Id);
        if (node == "learned" && Circuit.Licenses.Count > 0) node = "licensed";
        CircuitOption[] choices = node switch
        {
            "learned" or "licensed" => [Option("visit", "garage")],
            "sealed" or "archive" => [Option("investigate", "academy"), Option("events", "cup")],
            _ => CircuitRule("circuit_replies", node).Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Take(3).Distinct().Select(id => Option(id)).ToArray()
        };
        return new(art, CircuitText("title." + page), CircuitText("place." + art), CharacterShortName(npc),
            CircuitText("line." + node), schedule.Length > 0 ? schedule : CircuitText("remote"), choices);
    }

    private ExplorationActionOutcome ReplyToContact(string page, string action)
    {
        bool rider = page == "hayate";
        string next = CircuitRule("circuit_reply_target", action);
        int minutes = next switch
        {
            "learned" => CircuitNumber("circuit_amount", "lesson"),
            "safe" => CircuitNumber("circuit_amount", "inspect"),
            _ => 0
        };
        int favor = CircuitNumber("circuit_amount", "favor");
        if (Contact(page) is not { } npc || minutes is < 0 or > 120 || favor is < 0 or > 20 ||
            (rider ? next is not ("later" or "quiz" or "retry" or "learned")
                   : next is not ("stamp" or "safe" or "hint" or "consent" or "sealed" or "archive")))
            return FailCommand(CircuitText("unavailable"));

        Circuit.Replies.Add(new(page, rider ? Circuit.Invitation : Circuit.Investigation, action, _state.Day, _state.MinuteOfDay));
        if (rider) Circuit.Invitation = next;
        else Circuit.Investigation = next;
        if (next is "learned" or "sealed" or "archive")
        {
            npc.Favorability = Math.Clamp(npc.Favorability + favor, 0, 999);
            _state.ScriptFlags["circuit." + page] = next;
        }
        return CommitCircuit(CircuitText("replied", ("name", CharacterName(npc)),
            ("reply", CircuitText("action." + action))), minutes);
    }
}
