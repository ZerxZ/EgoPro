using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend;

/// <summary>
/// 单条 BYOD 外部数据挂载来源（支持多目录叠加、独立 <c>.ypk/.zip</c> 扩展包/卡图包、独立 <c>.cdb</c> 卡库）。
/// 按列表顺序叠加：靠前的来源在卡图/卡背/皮肤/音效冲突时优先命中，卡库/脚本/卡组全部融合生效。
/// </summary>
public sealed class ByodExternalSourceEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("path")]
    public string Path { get; set; } = "";

    /// <summary>来源类型："folder"（客户端/素材文件夹）| "archive"（.ypk/.zip 扩展包/卡图包/脚本包）| "database"（.cdb 数据库文件）。</summary>
    [JsonPropertyName("kind")]
    public string Kind { get; set; } = "folder";

    [JsonPropertyName("label")]
    public string Label { get; set; } = "";

    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    public static string NormalizeKind(string? rawKind, string? path = null)
    {
        string k = (rawKind ?? "").Trim().ToLowerInvariant();
        if (k is "folder" or "dir" or "directory")
            return "folder";
        if (k is "archive" or "ypk" or "zip")
            return "archive";
        if (k is "database" or "cdb" or "db")
            return "database";

        if (!string.IsNullOrWhiteSpace(path))
        {
            string ext = System.IO.Path.GetExtension(path);
            if (ext.Equals(".ypk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                return "archive";
            if (ext.Equals(".cdb", StringComparison.OrdinalIgnoreCase))
                return "database";
        }
        return "folder";
    }

    public ByodExternalSourceEntry Clone() => new()
    {
        Id = Id,
        Path = Path,
        Kind = Kind,
        Label = Label,
        Enabled = Enabled,
    };
}

/// <summary>
/// 便携式启动器本地用户配置（保存在 <c>saves/launcher_settings.json</c>，随绿包便携且绝不入库/不随发行包分发）：
/// 记录用户通过「设置」界面自行选择的本机多个 BYOD 外部素材来源、开发者模式、玩家性别与界面语种。
/// </summary>
public sealed class LauncherUserSettings
{
    public const string SettingsFileName = "launcher_settings.json";

    private static readonly JsonSerializerOptions s_jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
    };

    [JsonPropertyName("schema_version")]
    public int SchemaVersion { get; set; } = 2;

    /// <summary>兼容字段：首选本机 MDPro3 / YGOPro / YGOPro2 根目录路径（自动与 <see cref="ExternalDataSources"/> 同步）。</summary>
    [JsonPropertyName("external_data_root")]
    public string ExternalDataRoot { get; set; } = "";

    /// <summary>多来源 BYOD 外部数据挂载列表（支持多个文件夹 + 多个独立 .ypk/.zip/.cdb 来源按序叠加）。</summary>
    [JsonPropertyName("external_data_sources")]
    public List<ByodExternalSourceEntry> ExternalDataSources { get; set; } = new();

    /// <summary>当用户主动点击「恢复内置原创」时设为 true，阻止启动时自动回退探测本机默认目录。</summary>
    [JsonPropertyName("disable_auto_detect_external_data")]
    public bool DisableAutoDetectExternalData { get; set; }

    /// <summary>开发者模式开关（默认 false）：仅开启后显示实验性功能（例如纯 C# EgoOCG 实验规则引擎）。</summary>
    [JsonPropertyName("developer_mode")]
    public bool DeveloperMode { get; set; } = false;

    /// <summary>Android 端是否已在首次启动时弹出过一次「所有文件访问权限」授权引导（避免用户拒绝后每次启动死循环弹窗；用户仍可随时在设置页一键授权）。</summary>
    [JsonPropertyName("android_storage_permission_prompted")]
    public bool AndroidStoragePermissionPrompted { get; set; }

    [JsonPropertyName("player_name")]
    public string PlayerName { get; set; } = EraGenderRules.DefaultPlayerName;

    [JsonPropertyName("player_gender")]
    public string PlayerGender { get; set; } = EraGenderRules.DefaultPlayerGender.ToKey();

    /// <summary>主角立绘 ID（内置 builtin:male_01_youth 等 / Mod mod:... / 自定义 custom:...）。</summary>
    [JsonPropertyName("player_portrait_id")]
    public string PlayerPortraitId { get; set; } = PlayerPortraitCatalog.DefaultMalePortraitId;

    [JsonPropertyName("locale")]
    public string Locale { get; set; } = "zh-CN";

    /// <summary>回合思考计时器（秒）。默认 0 = 无限时间，除非用户在设置中显式开启倒计时。</summary>
    [JsonPropertyName("turn_timer_seconds")]
    public int TurnTimerSeconds { get; set; } = 0;

    /// <summary>决斗模式："single_1v1" (默认 1v1, 8000 LP) 或 "tag_2v2" (2v2 双打, 16000 LP)。</summary>
    [JsonPropertyName("duel_mode")]
    public string DuelMode { get; set; } = "single_1v1";

    /// <summary>OCG 规则引擎核心："native" (原生 C++ ocgcore，默认推荐) 、"edo"、"kcg" 或 "ego_ocg" (纯 C# 实验性引擎，仅开发者模式可用)。</summary>
    [JsonPropertyName("ocg_engine")]
    public string OcgEngine { get; set; } = "native";

    /// <summary>召唤全屏名牌特写策略（参考 YGOPro2）："ace" (默认仅王牌/额外/Lv≥5 或 ATK≥1800) | "all" (全部) | "off" (关闭全屏仅留3D拍桌)。</summary>
    [JsonPropertyName("summon_cutin_mode")]
    public string SummonCutinMode { get; set; } = "ace";

    /// <summary>智能免点（参考 YGOPro2 smartSelect）：唯一可选解放/卡组同名必选/单一表示形式/单选项自动跳过确认。</summary>
    [JsonPropertyName("smart_auto_select")]
    public bool SmartAutoSelect { get; set; } = true;

    /// <summary>居中自动选格（参考 YGOPro2 handPosition）：非拖拽出牌时按中→左→右顺序自动落位，加速连招。</summary>
    [JsonPropertyName("auto_place_zone")]
    public bool AutoPlaceZone { get; set; } = false;

    /// <summary>全局 UI 字体缩放倍率：0 = 自动（桌面 1.26x 舒适大字，移动端 1.08x），或用户手动指定 1.00 / 1.26 / 1.42 / 1.58。</summary>
    [JsonPropertyName("ui_font_scale")]
    public float UiFontScale { get; set; } = 0f;

    [JsonPropertyName("lobby_portraits")]
    public string[] LobbyPortraits { get; set; } = [];

    public const string DefaultUiTheme = "skyline";

    /// <summary>EraScript 界面主题 ID。未知 ID 由展示层回退，保留暂时卸载的 Mod 设置。</summary>
    [JsonPropertyName("ui_theme")]
    public string UiTheme { get; set; } = DefaultUiTheme;

    /// <summary>低配降级模式：开启后跳过自定义 SDF 着色器，改用底层原生多边形圆角/圆弧合批绘制。</summary>
    [JsonPropertyName("low_effects_mode")]
    public bool LowEffectsMode { get; set; } = false;

    /// <summary>无障碍与省电设置：减弱动态效果（关闭震屏、全屏闪白、弹跳位移动画，并在空闲帧启用零重绘省电）。</summary>
    [JsonPropertyName("reduced_motion")]
    public bool ReducedMotion { get; set; } = false;

    /// <summary>探索主舞台 3 步轻引导是否已完成或手动收起。</summary>
    [JsonPropertyName("onboarding_completed")]
    public bool OnboardingCompleted { get; set; } = false;

    /// <summary>P2 翻牌/检索确认停留模式（参考 YGOPro2 pan_mode）：收到 ConfirmCards / ConfirmDecktop 时暂停等待玩家点击/右键确认后继续。</summary>
    [JsonPropertyName("confirm_hold_pause")]
    public bool ConfirmHoldPause { get; set; } = true;

    /// <summary>自定义决斗者头像本地图片路径（BYOD，空字符串时自动使用内置 100% 原创矢量/程序化头像或外部 avatars/ 目录）。</summary>
    [JsonPropertyName("player_avatar_path")]
    public string PlayerAvatarPath { get; set; } = "";

    [JsonPropertyName("partner_avatar_path")]
    public string PartnerAvatarPath { get; set; } = "";

    [JsonPropertyName("opponent1_avatar_path")]
    public string Opponent1AvatarPath { get; set; } = "";

    [JsonPropertyName("opponent2_avatar_path")]
    public string Opponent2AvatarPath { get; set; } = "";

    [JsonPropertyName("selected_player_deck_id")]
    public string SelectedPlayerDeckId { get; set; } = "";

    [JsonPropertyName("selected_bot_deck_id")]
    public string SelectedBotDeckId { get; set; } = "";

    [JsonPropertyName("selected_partner_deck_id")]
    public string SelectedPartnerDeckId { get; set; } = "";

    [JsonPropertyName("selected_opp2_deck_id")]
    public string SelectedOpp2DeckId { get; set; } = "";

    [JsonPropertyName("active_banlist_id")]
    public string ActiveBanlistId { get; set; } = "";

    /// <summary>返回已归一化的多来源 BYOD 列表（兼容旧版仅配置了 <see cref="ExternalDataRoot"/> 的配置文件）。</summary>
    public List<ByodExternalSourceEntry> GetNormalizedExternalSources()
    {
        ExternalDataSources ??= new List<ByodExternalSourceEntry>();
        var result = new List<ByodExternalSourceEntry>(ExternalDataSources.Count + 1);
        var seenPaths = new HashSet<string>(
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal);

        void TryAppend(string? rawPath, string? rawKind, string? label, bool enabled, string? id)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
                return;

            string cleanPath = rawPath.Trim().Trim('"');
            string kind = ByodExternalSourceEntry.NormalizeKind(rawKind, cleanPath);
            string dedupKey = $"{kind}|{cleanPath}";
            if (!seenPaths.Add(dedupKey))
                return;

            string cleanId = string.IsNullOrWhiteSpace(id)
                ? $"src_{unchecked((uint)StringComparer.OrdinalIgnoreCase.GetHashCode(dedupKey)):x8}"
                : id.Trim();
            string cleanLabel = string.IsNullOrWhiteSpace(label)
                ? (Path.GetFileName(cleanPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } leaf ? leaf : cleanPath)
                : label.Trim();

            result.Add(new ByodExternalSourceEntry
            {
                Id = cleanId,
                Path = cleanPath,
                Kind = kind,
                Label = cleanLabel,
                Enabled = enabled,
            });
        }

        // 若历史配置有 ExternalDataRoot 且尚未录入 ExternalDataSources，自动置首迁移
        if (!string.IsNullOrWhiteSpace(ExternalDataRoot) && ExternalDataSources.Count == 0)
            TryAppend(ExternalDataRoot, "folder", null, true, null);

        foreach (ByodExternalSourceEntry entry in ExternalDataSources)
        {
            if (entry is null) continue;
            TryAppend(entry.Path, entry.Kind, entry.Label, entry.Enabled, entry.Id);
        }

        return result;
    }

    /// <summary>向多来源 BYOD 列表追加或启用一条来源（目录 / .ypk / .zip / .cdb），不会覆盖其它已配置来源。</summary>
    public ByodExternalSourceEntry AddOrUpdateExternalSource(string path, string? kind = null, string? label = null, bool enabled = true)
    {
        var list = GetNormalizedExternalSources();
        string normKind = ByodExternalSourceEntry.NormalizeKind(kind, path);
        string cleanPath = path.Trim().Trim('"');
        StringComparison cmp = OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

        ByodExternalSourceEntry? existing = list.FirstOrDefault(s =>
            string.Equals(s.Kind, normKind, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(s.Path, cleanPath, cmp));

        if (existing is not null)
        {
            existing.Enabled = enabled;
            if (!string.IsNullOrWhiteSpace(label))
                existing.Label = label.Trim();
        }
        else
        {
            string dedupKey = $"{normKind}|{cleanPath}";
            existing = new ByodExternalSourceEntry
            {
                Id = $"src_{unchecked((uint)StringComparer.OrdinalIgnoreCase.GetHashCode(dedupKey)):x8}",
                Path = cleanPath,
                Kind = normKind,
                Label = string.IsNullOrWhiteSpace(label)
                    ? (Path.GetFileName(cleanPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)) is { Length: > 0 } leaf ? leaf : cleanPath)
                    : label.Trim(),
                Enabled = enabled,
            };
            list.Add(existing);
        }

        ExternalDataSources = list;
        SyncLegacyPrimaryExternalRoot();
        return existing;
    }

    public bool RemoveExternalSource(string idOrPath)
    {
        if (string.IsNullOrWhiteSpace(idOrPath))
            return false;
        var list = GetNormalizedExternalSources();
        int removed = list.RemoveAll(s =>
            string.Equals(s.Id, idOrPath, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.Path, idOrPath, StringComparison.OrdinalIgnoreCase));
        if (removed <= 0)
            return false;
        ExternalDataSources = list;
        SyncLegacyPrimaryExternalRoot();
        return true;
    }

    public bool ToggleExternalSource(string idOrPath, bool? forceEnabled = null)
    {
        if (string.IsNullOrWhiteSpace(idOrPath))
            return false;
        var list = GetNormalizedExternalSources();
        ByodExternalSourceEntry? target = list.FirstOrDefault(s =>
            string.Equals(s.Id, idOrPath, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.Path, idOrPath, StringComparison.OrdinalIgnoreCase));
        if (target is null)
            return false;
        target.Enabled = forceEnabled ?? !target.Enabled;
        ExternalDataSources = list;
        SyncLegacyPrimaryExternalRoot();
        return true;
    }

    public bool MoveExternalSource(string idOrPath, int delta)
    {
        if (string.IsNullOrWhiteSpace(idOrPath) || delta == 0)
            return false;
        var list = GetNormalizedExternalSources();
        int idx = list.FindIndex(s =>
            string.Equals(s.Id, idOrPath, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(s.Path, idOrPath, StringComparison.OrdinalIgnoreCase));
        if (idx < 0)
            return false;
        int targetIdx = Math.Clamp(idx + delta, 0, list.Count - 1);
        if (targetIdx == idx)
            return false;
        ByodExternalSourceEntry item = list[idx];
        list.RemoveAt(idx);
        list.Insert(targetIdx, item);
        ExternalDataSources = list;
        SyncLegacyPrimaryExternalRoot();
        return true;
    }

    public void ClearAllExternalSources()
    {
        ExternalDataSources.Clear();
        ExternalDataRoot = "";
    }

    public void SyncLegacyPrimaryExternalRoot()
    {
        ByodExternalSourceEntry? firstEnabledFolder = ExternalDataSources.FirstOrDefault(s =>
            s.Enabled && string.Equals(s.Kind, "folder", StringComparison.OrdinalIgnoreCase));
        ExternalDataRoot = firstEnabledFolder?.Path ?? "";
    }

    public static string GetSettingsPath(string savesRoot) =>
        Path.Combine(Path.GetFullPath(savesRoot), SettingsFileName);

    public static LauncherUserSettings Load(string savesRoot)
    {
        if (string.IsNullOrWhiteSpace(savesRoot))
            return new LauncherUserSettings();

        string path = GetSettingsPath(savesRoot);
        if (!File.Exists(path))
            return new LauncherUserSettings();

        try
        {
            string json = File.ReadAllText(path, Encoding.UTF8);
            LauncherUserSettings? parsed = JsonSerializer.Deserialize<LauncherUserSettings>(json, s_jsonOptions);
            if (parsed is null)
                return new LauncherUserSettings();
            parsed.ExternalDataSources = parsed.GetNormalizedExternalSources();
            return parsed;
        }
        catch
        {
            return new LauncherUserSettings();
        }
    }

    public void Save(string savesRoot)
    {
        if (string.IsNullOrWhiteSpace(savesRoot))
            return;

        ExternalDataSources = GetNormalizedExternalSources();
        SyncLegacyPrimaryExternalRoot();
        Directory.CreateDirectory(savesRoot);
        string path = GetSettingsPath(savesRoot);
        string json = JsonSerializer.Serialize(this, s_jsonOptions);
        File.WriteAllText(path, json, Encoding.UTF8);
    }
}
