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
    private (string Path, StreetChallengeConfig Config)? _challenge;
    private (string Path, ConfigDecl Declaration)? _booster;
    private readonly List<(string Path, ConfigDecl Declaration)> _extraBoosters = [];
    private readonly List<(string Path, ConfigDecl Declaration)> _retail = [];
    private readonly List<(string Path, SinglePriceConfig Group)> _singles = [];
    public PackConfig? Pack { get; private set; }
    public List<DeckConfig> Decks { get; } = [];
    public List<Deck> FreeDecks { get; } = [];
    public Dictionary<string, string> FreeDeckSources { get; } = new(StringComparer.Ordinal);
    public CastCatalog Cast { get; } = new();
    public List<Activity> Activities { get; } = [];
    public List<DistrictRoute> Routes { get; } = [];
    public List<DistrictEvent> Outings { get; } = [];
    private readonly List<RentalGroupConfig> _groups = [];
    public Dictionary<string, LocalApplicant> Neighbors { get; } = new(StringComparer.Ordinal);
    public List<PublicVenue> Venues { get; } = [];
    public List<ApartmentUnit> Apartments { get; } = [];
    public List<UiTheme> Themes { get; } = [];
    public Dictionary<string, string> Texts { get; } = new(StringComparer.Ordinal);

    public PackCatalog() => PackSchema.RegisterToCatalog(_compiler.Catalog);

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

    public void ReadTexts(string path, string source, StoryLocalization languages)
    {
        var file = Compile(path, source);
        if (file.Declarations.Count == 0) throw new InvalidDataException($"{path} 缺少 @TEXT");
        var entries = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var decl in file.Declarations)
        {
            if (decl is not KojoTextDecl text)
                throw new InvalidDataException($"{path}({decl.Span.Line}) 界面台词文件只允许 @TEXT");
            if (!Texts.TryAdd(text.Key, text.Text))
                throw new InvalidDataException($"{path}({text.Span.Line}) 文本键 {text.Key} 重复");
            entries.Add("text." + text.Key, text.Text);
        }

        var translate = languages.Bind(path, entries);
        foreach (var text in file.Declarations.Cast<KojoTextDecl>())
            Texts[text.Key] = translate("text." + text.Key);
    }

    public void Read(string path, string text, StoryLocalization? languages = null)
    {
        var file = Compile(path, text);
        if (DeckReader.IsRecipe(path) && file.Declarations is not [ConfigDecl { Kind: "deck" }])
            throw new InvalidDataException($"{path} 需声明一副卡组");
        if (path.StartsWith("data/residents/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "resident" }])
            throw new InvalidDataException($"{path} 只允许一项 resident 声明");
        if (path.StartsWith("data/challenges/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "street_challenge" }])
            throw new InvalidDataException($"{path} 需声明一项 street_challenge");
        if (path.StartsWith("data/boosters/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "booster" }])
            throw new InvalidDataException($"{path} 需声明一项 booster");
        if (path.StartsWith("data/retail/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "retail_product" }])
            throw new InvalidDataException($"{path} 需声明一项 retail_product");
        if (path.StartsWith("data/singles/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "single_price" }])
            throw new InvalidDataException($"{path} 需声明一项 single_price");
        if (path.StartsWith("data/schedules/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "district_route" }])
            throw new InvalidDataException($"{path} 需声明一项 district_route");
        if (path.StartsWith("data/outings/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "district_event" }])
            throw new InvalidDataException($"{path} 需声明一项 district_event");
        if (path.StartsWith("data/neighbors/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "rental_group" }])
            throw new InvalidDataException($"{path} 需声明一项 rental_group");
        if (path.StartsWith("data/venues/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "public_venue" }])
            throw new InvalidDataException($"{path} 需声明一项 public_venue");
        if (path.StartsWith("data/apartments/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "apartment_unit" }])
            throw new InvalidDataException($"{path} 需声明一项 apartment_unit");
        if (path.StartsWith("data/themes/", StringComparison.Ordinal)
            && file.Declarations is not [ConfigDecl { Kind: "ui_theme" }])
            throw new InvalidDataException($"{path} 需声明一项 ui_theme");
        var translate = languages == null ? null : ConfigTexts.Bind(languages, path, file.Declarations.OfType<ConfigDecl>(),
            kind => _compiler.Catalog.ConfigDesugarCatalog.Descriptors.GetValueOrDefault(kind));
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
                if (field.Key is not ("starting_dp" or "business_dp" or "venture_dp" or "contract_debt" or "property_arrears" or "dp_change" or "reward_dp" or "personal_reward_dp" or "cover" or "element" or "stars" or "focus_x" or "period" or "monster")
                    && !(cfg.Kind == "booster" && field.Key is "price" or "size" or "rare_rate" or "super_rate" or "ultra_rate")) continue;
                if (!EraConfigAstReader.TryReadLong(field.Value, out long value) ||
                    value is < int.MinValue or > int.MaxValue)
                    throw new InvalidDataException($"{path} {field.Key} 超出整数范围");
            }
            Add(path, cfg, translate?.Invoke(cfg) ?? cfg);
        }
    }

    private void Add(string path, ConfigDecl cfg, ConfigDecl display)
    {
        (T Source, T Display) ReadPair<T>(Func<ConfigDecl, IEnumerable<ConfigEntry>?, T> read)
        {
            var value = read(cfg, null);
            return (value, ReferenceEquals(cfg, display) ? value : read(display, null));
        }

        switch (cfg.Kind)
        {
            case "story_pack":
                if (Pack != null) throw new InvalidDataException($"{path} 只允许一个 story_pack");
                Pack = PackConfig.FromConfigDecl(cfg, null);
                if (Pack.Welcome != "" && !ContentIds.Valid(Pack.Welcome))
                    throw new InvalidDataException($"{path} 迎接场景 ID {Pack.Welcome} 无效");
                if ((Pack.BusinessDp != 0 || Pack.VentureDp != 0) &&
                    (Pack.BusinessDp <= Pack.StartingDp || Pack.VentureDp <= Pack.BusinessDp))
                    throw new InvalidDataException($"{path} 三档开局资金必须递增");
                if (Pack.PropertyArrears < 0 || Pack.PropertyArrears > Pack.ContractDebt)
                    throw new InvalidDataException($"{path} 历史物业欠费须在契约总额以内");
                if (Pack.StartingDp < 0) throw new InvalidDataException($"{path} 初始 DP 不能为负");
                break;
            case "deck":
                var deck = DeckConfig.Read(path, cfg);
                StarterRules.Validate(path, deck);
                if (DeckReader.IsFree(path))
                {
                    FreeDecks.Add(deck.ToDeck([]));
                    FreeDeckSources.Add(deck.Key, path);
                }
                else Decks.Add(deck);
                break;
            case "rival":
                var (rival, displayRival) = ReadPair(RivalConfig.FromConfigDecl);
                Cast.AddRival(path, rival, displayRival.Name);
                break;
            case "street_challenge":
                if (!path.StartsWith("data/challenges/", StringComparison.Ordinal) || cfg.Key == null || !ContentIds.Valid(cfg.Key))
                    throw new InvalidDataException($"{path} 街区挑战须在 data/challenges/ 下声明有效 ID");
                if (_challenge is { } previous)
                    throw new InvalidDataException($"{path} 和 {previous.Path} 重复声明街区挑战");
                _challenge = (path, StreetChallengeConfig.FromConfigDecl(cfg, null));
                break;
            case "booster":
                if (cfg.Key == null || !ContentIds.Valid(cfg.Key))
                    throw new InvalidDataException($"{path} 卡包 ID {cfg.Key} 无效");
                var location = path.Split('/');
                if (location is ["data", "boosters", "extra", _])
                {
                    _extraBoosters.Add((path, cfg));
                    break;
                }
                if (location is not ["data", "boosters", _])
                    throw new InvalidDataException($"{path} 主包须放在 data/boosters/ 下，主题包须放在 data/boosters/extra/ 下");
                if (_booster is { } existing)
                    throw new InvalidDataException($"{path} 和 {existing.Path} 重复声明主包，主题包请放入 data/boosters/extra/");
                _booster = (path, cfg);
                break;
            case "retail_product":
                _retail.Add((path, cfg));
                break;
            case "single_price":
                _singles.Add((path, SinglePriceConfig.Read(path, cfg)));
                break;
            case "district_event":
                Outings.Add(DistrictEventConfig.Read(path, cfg));
                break;
            case "district_route":
                Routes.Add(DistrictRouteConfig.Read(path, cfg));
                break;
            case "rental_group":
                _groups.Add(RentalGroupConfig.Read(path, cfg));
                break;
            case "public_venue":
                if (cfg.Key == null || !ContentIds.Valid(cfg.Key) || Venues.Any(v => v.Id == cfg.Key))
                    throw new InvalidDataException($"{path} 商铺 ID 无效或重复");
                Venues.Add(PublicVenueConfig.Read(path, cfg));
                break;
            case "apartment_unit":
                Apartments.Add(ApartmentUnitConfig.Read(path, cfg));
                break;
            case "resident":
                var (resident, displayResident) = ReadPair(ResidentConfig.FromConfigDecl);
                Cast.AddResident(path, resident, _keepsakes.Read(path, cfg, resident), displayResident);
                break;
            case "activity":
                var (action, label) = ReadPair(ActivityConfig.FromConfigDecl);
                if (string.IsNullOrWhiteSpace(action.Title) || string.IsNullOrWhiteSpace(action.Description)
                    || string.IsNullOrWhiteSpace(action.Scene))
                    throw new InvalidDataException($"{path} 活动须提供标题、描述和场景");
                bool hasRepeat = action.RepeatScene.Length > 0;
                bool hasDescription = !string.IsNullOrWhiteSpace(action.RepeatDescription);
                if (hasRepeat != hasDescription
                    || hasRepeat && (!ContentIds.Valid(action.RepeatScene) || string.IsNullOrWhiteSpace(label.RepeatDescription)))
                    throw new InvalidDataException($"{path} 日常活动须同时指定 repeat_scene 和 repeat_description");
                if (action.Place is not ("" or "shop" or "street" or "home") || action.Duration is not ("" or "period"))
                    throw new InvalidDataException($"{path} 请核对活动地点 place 或时长 duration");
                if (action.Accepts != "" && (action.Accepts != "cocoa" || action.DpChange >= 0))
                    throw new InvalidDataException($"{path} 只有消费活动可接受自制热可可");
                Activities.Add(new Activity(action.Key, label.Title, label.Description, action.Scene, action.DpChange)
                {
                    Place = action.Place, UsesPeriod = action.Duration == "period", Accepts = action.Accepts,
                    RepeatScene = action.RepeatScene, RepeatDescription = label.RepeatDescription,
                    Clue = label.Clue
                });
                break;
            case "reply":
                var reply = ReplyConfig.FromConfigDecl(cfg, null);
                if (string.IsNullOrWhiteSpace(reply.Scene))
                    throw new InvalidDataException($"{path} 回信须提供结局场景");
                _replies.Add((path, reply));
                break;
            case "ui_theme":
                Themes.Add(UiThemeConfig.Read(path, cfg, display));
                break;
            case "ui_text":
                var (entry, displayText) = ReadPair(TextConfig.FromConfigDecl);
                if (string.IsNullOrWhiteSpace(entry.Text))
                    throw new InvalidDataException($"{path} 文本 {entry.Key} 不能为空");
                Texts.Add(entry.Key, displayText.Text);
                break;
            default:
                throw new InvalidDataException($"{path} 不支持 {cfg.Kind} 声明");
        }
    }

    // 待读完全部配置再校验引用。宿敌所持的牌组由本档开局分配。
    public StreetChallenge? ResolveChallenge()
    {
        if (_challenge is not { } entry) return null;
        var (path, challenge) = entry;
        if (!Cast.Rivals.Any(r => r.Id == challenge.Rival))
            throw new InvalidDataException($"{path} 找不到宿敌 {challenge.Rival}");
        if (!FreeDecks.Any(d => d.Id == challenge.Deck))
            throw new InvalidDataException($"{path} 找不到可借用的自由预组 {challenge.Deck}");
        if (challenge.RewardDp <= 0)
            throw new InvalidDataException($"{path} 需提供正整数首胜奖励 reward_dp");
        if (challenge.PersonalRewardDp <= 0)
            throw new InvalidDataException($"{path} 需提供正整数自组首胜奖励 personal_reward_dp");
        if (Routes.Any(r => r.Id == challenge.Rival))
        {
            foreach (var key in new[] { "offer", "reunion", "yesterday", "accepted", "here", "due",
                         "attended", "declined", "missed", "blocked" })
                if (string.IsNullOrWhiteSpace(Texts.GetValueOrDefault("invite." + key)))
                    throw new InvalidDataException($"{path} 缺少试牌邀约文本 invite.{key}");
        }
        if (challenge.ClueActivity.Length > 0)
        {
            if (_replies.Count == 0 || !Activities.Any(a => a.Id == challenge.ClueActivity && a.Clue.Length > 0))
                throw new InvalidDataException($"{path} 便签须关联可回信的活动线索 {challenge.ClueActivity}");
            foreach (var suffix in new[] { "title", "win", "loss", "draw", "evidence", "chat_first", "chat_win", "chat_loss", "chat_draw" })
            {
                string key = $"note.{challenge.Key}.{suffix}";
                if (string.IsNullOrWhiteSpace(Texts.GetValueOrDefault(key)))
                    throw new InvalidDataException($"{path} 缺少赛后便签文本 {key}");
            }
        }
        return new StreetChallenge(challenge.Key, challenge.Rival, challenge.Deck, challenge.RewardDp)
            { PersonalRewardDp = challenge.PersonalRewardDp, ClueActivity = challenge.ClueActivity };
    }

    public (Booster? Primary, Booster[] Extra) ResolveBoosters(IReadOnlySet<int> originals)
    {
        var primary = _booster is { } item ? BoosterConfig.Read(item.Path, item.Declaration, originals) : null;
        return (primary, [.. _extraBoosters.Select(b => BoosterConfig.Read(b.Path, b.Declaration, originals))]);
    }

    public (RetailProduct[] Products, Deck[] BaseFreeDecks) ResolveRetail(IReadOnlySet<int> originals)
    {
        // 即使 Mod 的预组恰好全部用了本体卡，也不能变成可拆入个人收藏的商品。
        var eligible = FreeDecks.Where(deck =>
            !FreeDeckSources[deck.Id].StartsWith("data/free_decks/mods/", StringComparison.Ordinal) &&
            deck.Main.All(originals.Contains) && deck.Extra.All(originals.Contains)).ToArray();
        var recipes = Decks.Where(d => d.Main.All(originals.Contains) && d.Extra.All(originals.Contains)).Select(d => d.Key)
            .Concat(eligible.Select(d => d.Id)).ToHashSet(StringComparer.Ordinal);
        return ([.. _retail.Select(item => RetailProductConfig.Read(item.Path, item.Declaration, recipes))], eligible);
    }

    public SinglePrice[] ResolveSingles(IReadOnlySet<int> originals, Booster[] boosters)
    {
        if (_singles.Count == 0) return [];
        // 由低到高覆盖，顺序不依赖卡包文件名。仅预组收录的卡按配置档位报价。
        var highest = new Dictionary<int, string>();
        foreach (string rarity in new[] { "N", "R", "SR", "UR" })
            foreach (var pack in boosters)
                foreach (int code in pack.Pool(rarity)) highest[code] = rarity;

        var sources = new Dictionary<int, string>();
        var prices = new List<SinglePrice>();
        foreach (var (path, group) in _singles)
            foreach (int code in group.Codes)
            {
                if (!originals.Contains(code))
                    throw new InvalidDataException($"{path} 找不到本体卡片 {code}");
                if (!sources.TryAdd(code, path))
                    throw new InvalidDataException($"{path} 和 {sources[code]} 重复声明散卡 {code}");
                if (highest.TryGetValue(code, out var rarity) && rarity != group.Key)
                    throw new InvalidDataException($"{path} 散卡 {code} 应按在售卡包最高稀有度 {rarity} 标价");
                prices.Add(new SinglePrice(code, group.Key, group.Buy, group.Sell));
            }
        return [.. prices];
    }

    public (Resident[] Residents, Reply[] Replies) ResolveScenes(IReadOnlyDictionary<string, CompiledScene> scenes)
    {
        var reserved = Activities.Select(a => a.Scene).Append("intro").Append("arrival")
            .ToHashSet(StringComparer.Ordinal);
        foreach (var activity in Activities.Where(a => a.RepeatScene.Length > 0))
            if (!scenes.ContainsKey(activity.RepeatScene) || !reserved.Add(activity.RepeatScene))
                throw new InvalidDataException($"活动 {activity.Id} 的日常场景 {activity.RepeatScene} 缺失或已被占用");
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
        foreach (var outing in Outings)
        {
            if (!reserved.Add(outing.Scene) || !scenes.TryGetValue(outing.Scene, out var scene) ||
                !Texts.ContainsKey("out_event." + outing.Scene) || !Texts.ContainsKey("district." + outing.Place) ||
                outing.Members.Any(id => !Routes.Any(r => r.Id == id) || !Cast.Rivals.Any(r => r.Id == id) ||
                    !scene.Lines.Any(line => line.SpeakerIds.Contains(id))) ||
                scene.Lines.Any(line => line.SpeakerIds.Any(id => !outing.Members.Contains(id))))
                throw new InvalidDataException($"data/outings/{outing.Scene}.erc 需要活动标题、地点名和仅由本次宿敌发言的独立场景");
        }
        var practiceDays = new HashSet<int>();
        foreach (var route in Routes)
        {
            if (route.Leisure is { } idle && (!reserved.Add(idle.Scene) ||
                !Outings.Any(e => e.Place == idle.Place) || !scenes.TryGetValue(idle.Scene, out var walk) ||
                walk.Lines.Any(line => line.SpeakerIds.Any(speaker => speaker != route.Id))))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 闲逛需已开放地点和仅本人发言的独立场景");
            if (route.PracticeWith is { } pair)
            {
                string[] partners = [route.Id, pair.Partner];
                if (!practiceDays.Add(pair.Weekday) || !reserved.Add(pair.Scene) ||
                    !scenes.TryGetValue(pair.Scene, out var conversation) ||
                    partners.Any(person => !Cast.Rivals.Any(r => r.Id == person) ||
                        !Routes.Any(r => r.Id == person) ||
                        !conversation.Lines.Any(line => line.SpeakerIds.Contains(person))))
                    throw new InvalidDataException($"data/schedules/{route.Id}.erc 约练需两名有行程且均发言的宿敌，日期和场景不可重复");
            }
            if (route.Scene is not { } id) continue;
            if (!scenes.TryGetValue(id, out var meeting) || !reserved.Add(id)
                || !meeting.Lines.Any(line => line.SpeakerIds.Contains(route.Id)))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 需要含本人发言且未被占用的独立场景 {id}");
        }
        foreach (var scene in scenes.Values) scene.CheckBindings();
        return (residents, [.. replies]);
    }

    public void Validate()
    {
        if (Pack == null)
            throw new InvalidDataException("data/ 需要声明 story_pack 和非负初始 DP");
        if (Routes.Count == 0 && Activities.Any(a => a.UsesPeriod || a.Place != "" || a.Accepts != ""))
            throw new InvalidDataException("data/ 指定活动地点、赠饮或营业时段须提供居民日程");
        if (Decks.Count != 3 || Cast.Rivals.Count != 2)
            throw new InvalidDataException("data/ 开局需要三副预组和两名宿敌");
        if (!Activities.Any(a => a.DpChange > 0))
            throw new InvalidDataException("data/ 请至少配置一项能获得 DP 的活动");
        foreach (var group in _groups) group.Register(Neighbors, Texts);
        if (Routes.Any(r => Neighbors.ContainsKey(r.Id)) || Cast.Speakers.Any(r => Neighbors.ContainsKey(r.Id)))
            throw new InvalidDataException("data/neighbors/ 街坊 ID 不能与剧情角色或独立日程重名");
        foreach (var venue in Venues)
            foreach (string key in new[] { $"estate.{venue.Id}", $"estate.{venue.Id}_detail", "estate.venue_rate" })
                if (string.IsNullOrWhiteSpace(Texts.GetValueOrDefault(key)))
                    throw new InvalidDataException($"data/venues/{venue.Id}.erc 缺少界面文字 {key}");
        if (Apartments.Any(u => ApartmentUnit.FloorOf(u.Suite) > ApartmentUnit.BaseFloor) &&
            !Apartments.Any(u => ApartmentUnit.FloorOf(u.Suite) == ApartmentUnit.BaseFloor))
            throw new InvalidDataException($"data/apartments/ 声明高楼层房源前须先提供 {ApartmentUnit.BaseFloor} 楼基础房源");
        foreach (var route in Routes)
        {
            if (route.Id != "harbor_collector" && !Cast.Speakers.Any(r => r.Id == route.Id))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 未找到对应的角色");
            if (route.Preference == "deck" && !Cast.Rivals.Any(r => r.Id == route.Id))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 只有获得开局配组的宿敌可用 deck 偏好");
            if (route.ApplicantAge > 0 && !Cast.Speakers.Any(r => r.Id == route.Id))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 只有已登记的成年角色可提出入住申请");
            if (route.Activity != null && !Activities.Any(a => a.Id == route.Activity))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 未找到活动 {route.Activity}");
            if (route.Activity != null && Activities.Any(a => a.Id == route.Activity && a.Place != ""))
                throw new InvalidDataException($"data/schedules/{route.Id}.erc 随身活动不能同时绑定固定地点");
        }
    }
}
