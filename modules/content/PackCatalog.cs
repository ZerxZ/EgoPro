using EgoPro.Content.Schema;
using EgoPro.Domain;
using EraScript;
using EraScript.Ast;
using EraScript.Config;
using EraScript.Diagnostics;

namespace EgoPro.Content;

internal sealed class PackCatalog
{
    private readonly EraCompiler _compiler = new();
    private readonly KeepsakeCatalog _keepsakes = new();
    private readonly HashSet<(string Kind, string Id)> _ids = [];
    private readonly List<(string Path, ReplyConfig Choice)> _replies = [];
    public PackConfig? Pack { get; private set; }
    public List<DeckConfig> Decks { get; } = [];
    public List<Deck> FreeDecks { get; } = [];
    public CastCatalog Cast { get; } = new();
    public List<Activity> Activities { get; } = [];
    public Dictionary<string, string> Texts { get; } = new(StringComparer.Ordinal);

    public PackCatalog()
    {
        PackConfig.RegisterToCatalog(_compiler.Catalog);
        DeckConfig.RegisterToCatalog(_compiler.Catalog);
        RivalConfig.RegisterToCatalog(_compiler.Catalog);
        ResidentConfig.RegisterToCatalog(_compiler.Catalog);
        ActivityConfig.RegisterToCatalog(_compiler.Catalog);
        ReplyConfig.RegisterToCatalog(_compiler.Catalog);
        TextConfig.RegisterToCatalog(_compiler.Catalog);
    }

    private EraScriptFile Compile(string path, string text)
    {
        var result = _compiler.Compile(text, path, strictFileSeparation: true);
        if (!result.Success || result.Ast is null)
        {
            var errors = result.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)
                .Select(d => $"{path}({d.Span.Line},{d.Span.Column}) {d.Code} {d.Message}");
            throw new InvalidDataException(string.Join(Environment.NewLine, errors));
        }
        return result.Ast;
    }

    public void ReadTexts(string path, string source)
    {
        var file = Compile(path, source);
        if (file.Declarations.Count == 0) throw new InvalidDataException($"{path} 缺少 @TEXT");
        foreach (var decl in file.Declarations)
        {
            if (decl is not KojoTextDecl text)
                throw new InvalidDataException($"{path}({decl.Span.Line}) 界面台词文件只允许 @TEXT");
            if (!Texts.TryAdd(text.Key, text.Text))
                throw new InvalidDataException($"{path}({text.Span.Line}) 文本键 {text.Key} 重复");
        }
    }

    public void Read(string path, string text)
    {
        var file = Compile(path, text);
        if (DeckReader.IsRecipe(path) && file.Declarations is not [ConfigDecl { Kind: "deck" }])
            throw new InvalidDataException($"{path} 需声明一副卡组");
        if (path.StartsWith("data/residents/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "resident" }])
            throw new InvalidDataException($"{path} 只允许一项 resident 声明");
        foreach (var decl in file.Declarations)
        {
            if (decl is not ConfigDecl cfg || string.IsNullOrWhiteSpace(cfg.Key))
                throw new InvalidDataException($"{path} 只允许带 ID 的配置声明");
            if (!_ids.Add((cfg.Kind, cfg.Key)))
                throw new InvalidDataException($"{path} 重复的 {cfg.Kind} ID {cfg.Key}");
            if (cfg.Entries.Select(e => e.Key).Distinct(StringComparer.Ordinal).Count() != cfg.Entries.Count)
                throw new InvalidDataException($"{path} {cfg.Key} 含重复字段");
            foreach (var field in cfg.Entries)
            {
                // 自定义配置允许扩展字段。对已经迁移的台词给出明确提示，避免旧包静默丢字。
                if (cfg.Kind == "resident" && field.Key is "greeting" or "inscription")
                    throw new InvalidDataException($"{path} 请把 set_{field.Key} 移到个人会话 .erk 的 @TEXT {field.Key}");
                if (cfg.Kind == "reply" && field.Key == "title")
                    throw new InvalidDataException($"{path} 请把 set_title 移到回信结局 .erk 的 @TEXT reply");
                if (field.Key is not ("starting_dp" or "dp_change" or "cover" or "element" or "stars" or "focus_x" or "period" or "monster")) continue;
                if (!EraConfigAstReader.TryReadLong(field.Value, out long value) ||
                    value is < int.MinValue or > int.MaxValue)
                    throw new InvalidDataException($"{path} {field.Key} 超出整数范围");
            }
            Add(path, cfg);
        }
    }

    private void Add(string path, ConfigDecl cfg)
    {
        switch (cfg.Kind)
        {
            case "story_pack":
                if (Pack != null) throw new InvalidDataException($"{path} 只允许一个 story_pack");
                Pack = PackConfig.FromConfigDecl(cfg, null);
                if (Pack.Welcome != "" && !ContentIds.Valid(Pack.Welcome))
                    throw new InvalidDataException($"{path} 迎接场景 ID {Pack.Welcome} 无效");
                if (Pack.StartingDp < 0) throw new InvalidDataException($"{path} 初始 DP 不能为负");
                break;
            case "deck":
                var deck = DeckConfig.Read(path, cfg);
                StarterRules.Validate(path, deck);
                if (DeckReader.IsFree(path)) FreeDecks.Add(deck.ToDeck([]));
                else Decks.Add(deck);
                break;
            case "rival":
                Cast.AddRival(path, RivalConfig.FromConfigDecl(cfg, null));
                break;
            case "resident":
                var resident = ResidentConfig.FromConfigDecl(cfg, null);
                Cast.AddResident(path, resident, _keepsakes.Read(path, cfg, resident));
                break;
            case "activity":
                var action = ActivityConfig.FromConfigDecl(cfg, null);
                if (string.IsNullOrWhiteSpace(action.Title) || string.IsNullOrWhiteSpace(action.Description)
                    || string.IsNullOrWhiteSpace(action.Scene))
                    throw new InvalidDataException($"{path} 活动须提供标题、描述和场景");
                Activities.Add(new Activity(action.Key, action.Title, action.Description, action.Scene, action.DpChange));
                break;
            case "reply":
                var reply = ReplyConfig.FromConfigDecl(cfg, null);
                if (string.IsNullOrWhiteSpace(reply.Scene))
                    throw new InvalidDataException($"{path} 回信须提供结局场景");
                _replies.Add((path, reply));
                break;
            case "ui_text":
                var entry = TextConfig.FromConfigDecl(cfg, null);
                if (string.IsNullOrWhiteSpace(entry.Text))
                    throw new InvalidDataException($"{path} 文本 {entry.Key} 不能为空");
                Texts.Add(entry.Key, entry.Text);
                break;
            default:
                throw new InvalidDataException($"{path} 不支持 {cfg.Kind} 声明");
        }
    }

    public (Resident[] Residents, Reply[] Replies) ResolveScenes(IReadOnlyDictionary<string, CompiledScene> scenes)
    {
        var reserved = Activities.Select(a => a.Scene).Append("intro").Append("arrival")
            .ToHashSet(StringComparer.Ordinal);
        if (Pack!.Welcome != "")
        {
            if (!scenes.ContainsKey(Pack.Welcome) || !reserved.Add(Pack.Welcome))
                throw new InvalidDataException($"story_pack 迎接场景 {Pack.Welcome} 缺失或已被占用");
        }
        var residents = Cast.ResolveResidents(scenes, reserved);
        var replies = new List<Reply>();
        foreach (var (path, reply) in _replies)
        {
            if (!scenes.TryGetValue(reply.Scene, out var scene))
                throw new InvalidDataException($"{path} 找不到回信场景 {reply.Scene}");
            if (!reserved.Add(reply.Scene))
                throw new InvalidDataException($"{path} 回信场景 {reply.Scene} 已被占用");
            replies.Add(new Reply(reply.Key, scene.RequireText("reply"), reply.Scene));
        }
        foreach (var scene in scenes.Values) scene.CheckBindings();
        return (residents, [.. replies]);
    }

    public void Validate()
    {
        if (Pack == null)
            throw new InvalidDataException("data/ 需要声明 story_pack 和非负初始 DP");
        if (Decks.Count != 3 || Cast.Rivals.Count != 2)
            throw new InvalidDataException("data/ 开局需要三副预组和两名宿敌");
        if (!Activities.Any(a => a.DpChange > 0))
            throw new InvalidDataException("data/ 请至少配置一项能获得 DP 的活动");
    }
}
