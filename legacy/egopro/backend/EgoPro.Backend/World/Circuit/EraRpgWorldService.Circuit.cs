namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private CircuitProgress Circuit => _state.Circuit ??= new();
    private string CircuitStamp => $"{Circuit.Instance:N}/{Circuit.Revision}/{_state.Day}/{_state.MinuteOfDay}";
    private string CircuitText(string key, params (string Key, object? Value)[] args) =>
        _worldContent.FormatText("circuit." + key, args);

    private int CircuitNumber(string rule, params object?[] args) =>
        _worldScriptEngine?.ActivityRules is { } rules && rules.TryInvokeInt(rule, out int n, args) ? n : -1;

    private string CircuitRule(string rule, params object?[] args) =>
        _worldScriptEngine?.ActivityRules is { } rules && rules.TryInvokeString(rule, out string value, args) ? value : "";

    private CircuitOption Option(string id, string destination = "") =>
        new(id, CircuitText("action." + id), destination);

    private sealed record Dispatch(string Art, string Title, string Caption, string Speaker, string Body,
        string Note, CircuitOption[] Options, string Meter = "", int Value = 0, int Maximum = 0);

    private Dispatch CircuitPage(string page) => page switch
    {
        "garage" => GaragePage(),
        "cup" => CupPage(),
        "academy" => InquiryPage(),
        _ => MessagePage(page)
    };

    public CircuitView GetCircuitView(string page)
    {
        lock (_sync)
        {
            if (page is not ("hayate" or "shiori" or "garage" or "cup" or "academy")) page = "hayate";
            var view = CircuitPage(page);
            var date = CircuitText("date", ("day", _state.Day),
                ("time", $"{_state.MinuteOfDay / 60:00}:{_state.MinuteOfDay % 60:00}"));
            CircuitTab[] tabs =
            [
                new("hayate", ContactName("hayate"), CircuitText("tab.invite"), Circuit.Invitation == "invite"),
                new("shiori", ContactName("shiori"), CircuitText("tab.letter"), Circuit.Investigation == "letter"),
                new("garage", CircuitText("garage"), CircuitText("tab.bikes", ("count", Circuit.Licenses.Count)), false),
                new("cup", CircuitText("cup"), SeasonTitle(), false),
                new("academy", CircuitText("academy"), CircuitText(InquiryClosed ? "case.closed" : "title.academy"),
                    Circuit.Inquiry == "opening" && (HasCupReport || HasDepositSlip))
            ];
            return new(page, CircuitStamp, date, tabs, view.Art, view.Title, view.Caption, view.Speaker,
                view.Body, view.Note, view.Meter, view.Value, view.Maximum, view.Options);
        }
    }

    public ExplorationActionOutcome PerformCircuitAction(string page, string action, string stamp)
    {
        lock (_sync)
        {
            if (stamp != CircuitStamp || page is not ("hayate" or "shiori" or "garage" or "cup" or "academy")
                || !CircuitPage(page).Options.Any(o => o.Id == action && o.Destination.Length == 0))
                return FailCommand(CircuitText("changed"));

            return page switch
            {
                "garage" => OperateBike(action),
                "cup" => EnterCup(action),
                "academy" => InvestigateCase(action),
                _ => ReplyToContact(page, action)
            };
        }
    }

    private ExplorationActionOutcome CommitCircuit(string message, int minutes = 0)
    {
        Circuit.Revision++;
        if (minutes > 0)
        {
            AdvanceTimeInternal(minutes);
            EnsureValidTargetInCurrentRoom();
        }
        AppendSystemEntry(message);
        return CommitCommand(message);
    }
}
