using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EgoPro.Backend;

/// <summary>
/// 便携式启动器本地用户配置（保存在 <c>saves/launcher_settings.json</c>，随绿包便携且绝不入库/不随发行包分发）：
/// 记录用户通过「设置」界面自行选择的本机 MDPro3 / YGOPro 外部素材目录、玩家性别与界面语种。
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
    public int SchemaVersion { get; set; } = 1;

    /// <summary>用户通过设置面板选择的本机 MDPro3 / YGOPro / YGOPro2 根目录路径（BYOD 只读挂载）。</summary>
    [JsonPropertyName("external_data_root")]
    public string ExternalDataRoot { get; set; } = "";

    /// <summary>当用户主动点击「恢复内置原创」时设为 true，阻止启动时自动回退探测本机默认目录。</summary>
    [JsonPropertyName("disable_auto_detect_external_data")]
    public bool DisableAutoDetectExternalData { get; set; }

    /// <summary>Android 端是否已在首次启动时弹出过一次「所有文件访问权限」授权引导（避免用户拒绝后每次启动死循环弹窗；用户仍可随时在设置页一键授权）。</summary>
    [JsonPropertyName("android_storage_permission_prompted")]
    public bool AndroidStoragePermissionPrompted { get; set; }

    [JsonPropertyName("player_name")]
    public string PlayerName { get; set; } = EraGenderRules.DefaultPlayerName;

    [JsonPropertyName("player_gender")]
    public string PlayerGender { get; set; } = EraGenderRules.DefaultPlayerGender.ToKey();

    [JsonPropertyName("locale")]
    public string Locale { get; set; } = "zh-CN";

    /// <summary>回合思考计时器（秒）。默认 0 = 无限时间，除非用户在设置中显式开启倒计时。</summary>
    [JsonPropertyName("turn_timer_seconds")]
    public int TurnTimerSeconds { get; set; } = 0;

    /// <summary>决斗模式："single_1v1" (默认 1v1, 8000 LP) 或 "tag_2v2" (2v2 双打, 16000 LP)。</summary>
    [JsonPropertyName("duel_mode")]
    public string DuelMode { get; set; } = "single_1v1";

    /// <summary>OCG 规则引擎核心："native" (原生 C++ ocgcore) 或 "ego_ocg" (纯 C# 托管 EgoOcg 引擎)。</summary>
    [JsonPropertyName("ocg_engine")]
    public string OcgEngine { get; set; } = "native";

    /// <summary>召唤全屏名牌特写策略（参考 YGOPro2）："ace" (默认仅王牌/额外/Lv≥5 或 ATK≥1800) | "all" (全部) | "off" (关闭全屏仅留3D拍桌)。</summary>
    [JsonPropertyName("summon_cutin_mode")]
    public string SummonCutinMode { get; set; } = "ace";

    /// <summary>3D 体素决斗盘 Spine 怪兽投影开关（桌面端同屏上限 6，移动端上限 2；无素材或超额时自动平滑回退 3D 浮雕立牌）。</summary>
    [JsonPropertyName("spine_3d_board_enabled")]
    public bool Spine3DBoardEnabled { get; set; } = true;

    /// <summary>智能免点（参考 YGOPro2 smartSelect）：唯一可选解放/卡组同名必选/单一表示形式/单选项自动跳过确认。</summary>
    [JsonPropertyName("smart_auto_select")]
    public bool SmartAutoSelect { get; set; } = true;

    /// <summary>居中自动选格（参考 YGOPro2 handPosition）：非拖拽出牌时按中→左→右顺序自动落位，加速连招。</summary>
    [JsonPropertyName("auto_place_zone")]
    public bool AutoPlaceZone { get; set; } = false;

    /// <summary>全局 UI 字体缩放倍率：0 = 自动（桌面 1.26x 舒适大字，移动端 1.08x），或用户手动指定 1.00 / 1.26 / 1.42 / 1.58。</summary>
    [JsonPropertyName("ui_font_scale")]
    public float UiFontScale { get; set; } = 0f;

    /// <summary>全局 UI 界面主题标识："cyber_lime" | "azure_starlight" | "crimson_obsidian" | "sakura_twilight" | "emerald_tactical" | "ivory_daylight"。</summary>
    [JsonPropertyName("ui_theme")]
    public string UiTheme { get; set; } = "cyber_lime";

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
            return parsed ?? new LauncherUserSettings();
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

        Directory.CreateDirectory(savesRoot);
        string path = GetSettingsPath(savesRoot);
        string json = JsonSerializer.Serialize(this, s_jsonOptions);
        File.WriteAllText(path, json, Encoding.UTF8);
    }
}
