namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
    private Dispatch GaragePage()
    {
        var p = Circuit;
        var title = CircuitText("title.garage");
        var caption = CircuitText("place.garage");
        var speaker = CircuitText("desk");
        string record = CircuitText("licenses", ("count", p.Licenses.Count));
        if (p.Invitation != "learned")
            return new("garage", title, caption, speaker, CircuitText("line.study"), record, [Option("study", "hayate")]);
        if (p.Bike is not ("sun" or "night"))
            return new("garage", title, caption, speaker, CircuitText("line.loan"), record, [Option("sun"), Option("night")]);

        string bike = CircuitText("bike." + p.Bike);
        if (p.TrainingStep == -1)
            return new("garage", bike, caption, speaker, CircuitText("passed." + p.Bike), record,
                [Option("return"), Option("events", "cup")]);

        int speed = CircuitNumber("circuit_speed", p.Bike, p.TrainingStep);
        int cost = CircuitNumber("circuit_ex_cost", p.Bike);
        if (speed < 0 || speed > cost || cost is < 1 or > 12 || p.TrainingStep is < 0 or > 10)
            return new("garage", bike, caption, speaker, CircuitText("unavailable"), record, [Option("return")]);
        string primary = speed == cost ? "ex_" + p.Bike : p.TrainingStep == 0 ? "trace" : "lap";
        return new("garage", bike, caption, speaker, CircuitText("line." + primary), record,
            [Option(primary), Option("return")], CircuitText("speed", ("value", speed), ("cost", cost)), speed, cost);
    }

    private ExplorationActionOutcome OperateBike(string action)
    {
        var p = Circuit;
        int minutes = 0;
        string message = CircuitText("action." + action);
        switch (action)
        {
            case "sun" or "night":
                p.Bike = action;
                p.TrainingStep = 0;
                break;
            case "return":
                p.Bike = "";
                p.TrainingStep = 0;
                break;
            case "trace" or "lap":
                p.TrainingStep++;
                break;
            case "ex_sun" or "ex_night":
                minutes = CircuitNumber("circuit_amount", "ride");
                if (minutes is < 1 or > 120) return FailCommand(CircuitText("unavailable"));
                p.TrainingStep = -1;
                p.Licenses.Add(p.Bike);
                _state.ScriptFlags["circuit.license." + p.Bike] = "1";
                message = CircuitText("passed." + p.Bike);
                break;
            default:
                return FailCommand(CircuitText("changed"));
        }
        return CommitCircuit(message, minutes);
    }
}
