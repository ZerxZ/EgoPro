namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private bool HasCupReport => Circuit.Seasons.Values.Any(s => s.Matches > 0);
    private bool HasDepositSlip => Circuit.Investigation is "archive" or "sealed";
    private bool InquiryClosed => Circuit.Inquiry is "shared" or "anonymous";

    private Dispatch InquiryPage()
    {
        string node = Circuit.Inquiry;
        var choices = new List<CircuitOption>();
        string entry = CircuitText("case.remote");
        string speaker = CircuitText("case.archive");
        switch (node)
        {
            case "opening":
                choices.Add(Option("seminar"));
                choices.Add(HasCupReport ? Option("report") : Option("to_cup", "cup"));
                choices.Add(HasDepositSlip ? Option("deposit") : Option("to_shiori", "shiori"));
                break;
            case "classroom" or "scorecard" or "custody":
                choices.Add(Option("compare"));
                break;
            case "compare":
                choices.Add(Option("extra_turn"));
                choices.Add(Option("exit_log"));
                break;
            case "mismatch":
                choices.Add(Option("exit_log"));
                break;
            case "witness":
                speaker = CircuitText("case.spirit");
                choices.Add(Option("consent"));
                break;
            case "decision" or "hold":
                choices.Add(Option("submit"));
                choices.Add(Option("redact"));
                if (node == "decision") choices.Add(Option("hold"));
                break;
            case "shared" or "anonymous":
                choices.Add(Option("events", "cup"));
                choices.Add(Option("visit", "garage"));
                break;
        }
        if (Circuit.Source != "") entry = CircuitText("case.via." + Circuit.Source);
        string body = CircuitText("case." + node);
        return new(node is "custody" or "witness" ? "harbor" : "academy", CircuitText("title.academy"),
            CircuitText("place.academy"), speaker, body, entry, choices.ToArray());
    }

    private ExplorationActionOutcome InvestigateCase(string action)
    {
        var p = Circuit;
        bool first = p.Inquiry == "opening";
        string next = first ? CircuitRule("circuit_case_entry", action)
            : CircuitRule("circuit_case_reply", p.Inquiry, action);
        int minutes = CircuitNumber("circuit_case_minutes", action);
        if (minutes is < 0 or > 90 || !CircuitValidation.AllowsInquiry(p.Inquiry, action, next) || InquiryClosed)
            return FailCommand(CircuitText("unavailable"));

        if (first)
        {
            p.Source = action;
            _state.ScriptFlags["circuit.source"] = action;
        }
        p.Inquiry = next;
        _state.ScriptFlags["circuit.case"] = next;
        return CommitCircuit(CircuitText("title.academy") + " · " + CircuitText("action." + action), minutes);
    }
}
