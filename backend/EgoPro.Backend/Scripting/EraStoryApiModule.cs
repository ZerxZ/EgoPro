using EgoPro.Backend.Content;
using EraScript.Attributes;
using EraScript.Runtime;

namespace EgoPro.Backend.Scripting;

/// <summary>EraScript <c>Story.*</c> 信笺对话流叙事演出、心声、电报与剧情触发决斗模块。</summary>
[EraModule("Story")]
public sealed partial class EraStoryApiModule
{
    private readonly IEraWorldScriptHost _host;
    private readonly EraRuntime? _runtime;
    public EraStoryApiModule(IEraWorldScriptHost host, EraRuntime? runtime = null) =>
        (_host, _runtime) = (host, runtime);

    public string Text(string key)
    {
        string template = _host.ResolveStoryText(key);
        return _runtime is null ? template : EraScriptCatalogRegistrar.ExpandNamedPlaceholders(_runtime, template);
    }
    public void Say(string speakerId, string text) => _host.EmitStorySay(speakerId, text);
    public void PlayerSay(string text) => _host.EmitStoryPlayerSay(text);
    public void Narrate(string text) => _host.EmitStoryNarration(text);
    public void NarrateQuote(string text, string highlightQuote) => _host.EmitStoryNarrationQuote(text, highlightQuote);
    public void Thought(string text) => _host.EmitStoryThought(text);
    public void IncidentLog(string title, string text, string accentHex = "#38E1FF") => _host.EmitStoryIncidentLog(title, text, accentHex);
    public void SystemLog(string text) => _host.EmitStorySystemLog(text);
    public void Toast(string text) => _host.EmitStoryToast(text);
    public void SetStatus(string statusMessage) => _host.SetStatusMessage(statusMessage);
    public bool TriggerDuel(string npcId, string deckId = "", string wagerKind = "friendly") =>
        _host.QueueStoryDuel(npcId, deckId, wagerKind);
    public bool ShowCg(string cgId, string caption = "") => _host.ShowStoryCg(cgId, caption);
    public void HideCg() => _host.HideStoryCg();
    public bool UnlockCg(string cgId) => _host.UnlockStoryCg(cgId);
    public bool HasCg(string cgId) => _host.HasStoryCg(cgId);

    public bool RegisterStoryteller(
        string id,
        string name,
        string shortLabel,
        string subtitle,
        string accentHex = "#38E1FF",
        double baseInterval = 46,
        double variance = 10,
        int weightRaid = 20,
        int weightDropPod = 24,
        int weightCaravan = 20,
        int weightBounty = 18,
        int weightMediation = 18,
        int weightResonance = 16) =>
        _host.RegisterStoryteller(new EraStorytellerDef(
            id, name, shortLabel, subtitle, accentHex,
            (float)baseInterval, (float)variance,
            weightRaid, weightDropPod, weightCaravan, weightBounty, weightMediation, weightResonance, "<script>"));

    public bool RegisterIncidentTemplate(
        string id,
        string kind,
        string title,
        string shortLabel,
        string body,
        string accentHex = "#38E1FF",
        int rewardDp = 160,
        int rewardRep = 8,
        bool requiresDuel = false,
        string actionLabel = "",
        string scriptHook = "") =>
        _host.RegisterIncidentTemplate(new EraIncidentTemplateDef(
            id, kind, title, shortLabel, body, "neutral_gold", accentHex, [shortLabel],
            rewardDp, rewardRep, requiresDuel, _host.DefaultBotDeckId,
            string.IsNullOrEmpty(actionLabel) ? Text("world.story.default_action") : actionLabel, scriptHook, "<script>"));

    public bool SetStoryteller(string storytellerId) => _host.SetStoryteller(storytellerId);
    public bool PushIncident(string templateId) => _host.PushIncidentTemplate(templateId);
}
