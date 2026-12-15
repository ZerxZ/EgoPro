using EraScript.Ast;
using EraScript.Config;
using EraScript.Kojo;
using EraScript.Localization;

namespace EgoPro.Content;

/// <summary>每次构建独立校验。以编译后的原文为准，译文只参与可见文本投影。</summary>
public sealed class StoryLocalization
{
    private readonly HashSet<string> _bound = new(StringComparer.Ordinal);
    private readonly List<ParaTranzEntry> _template = [];

    private readonly PackLanguages? _languages;
    private readonly string? _locale;
    private readonly string? _exportOwner;

    internal StoryLocalization(PackLanguages? languages, string? locale, string? exportOwner = null)
    {
        if (locale != null && EraResourceResolver.NormalizeLocale(locale) == null)
            throw new InvalidDataException($"无效语言标签 {locale}");
        _languages = languages;
        _locale = locale;
        _exportOwner = exportOwner;
    }

    /// <summary>供独立模块提交单声明配置，宿主在所有模块读取完毕后统一校验。</summary>
    public ConfigDecl TranslateConfig(string path, ConfigDecl source, EraConfigKindDescriptor descriptor) =>
        ConfigTexts.Bind(this, path, [source], _ => descriptor)(source);

    internal bool NeedsSource(string path) => _languages != null && (_exportOwner == null
        ? _languages.HasTranslations(path) : _languages.Owner(path) == _exportOwner);

    internal Func<string, string> Bind(string path, IReadOnlyDictionary<string, string> values,
        Action<string, string>? validate = null)
    {
        if (_languages == null || (_exportOwner == null && !_languages.HasTranslations(path)))
            return key => values[key];
        _bound.Add(path);
        string source = _languages.SourcePath(path);
        string prefix = source + ":";
        var entries = values.Select(pair => new ParaTranzEntry(prefix + pair.Key, pair.Value, "", source)).ToArray();
        if (_exportOwner != null)
        {
            if (_languages.Owner(path) == _exportOwner) _template.AddRange(entries);
            return key => values[key];
        }
        var catalog = new EraTranslationCatalog(entries);
        foreach (var (tag, translations) in _languages.Variants(path))
        {
            try
            {
                foreach (var entry in translations)
                {
                    if (values.TryGetValue(entry.Key[prefix.Length..], out var original) && original != entry.Original)
                        throw new InvalidDataException($"原文已更新，请核对 {entry.Key}");
                }
                catalog.AddLocale(tag, translations);
                if (validate != null)
                    foreach (var entry in translations)
                        if (!string.IsNullOrWhiteSpace(entry.Translation)) validate(entry.Key, entry.Translation);
            }
            catch (InvalidDataException ex)
            {
                throw new InvalidDataException($"{_languages.Owner(path)}/localization/{tag}.json {ex.Message}", ex);
            }
        }
        if (_locale == null) return key => values[key];
        var localized = catalog.ResolveAll(_locale, PackLanguages.FallbackLocale).ToDictionary(e => e.Key, e => e.Translation, StringComparer.Ordinal);
        return key => localized[prefix + key];
    }

    public void Validate() => CheckSources(storyOnly: false);

    internal void ValidateStory() => CheckSources(storyOnly: true);

    private void CheckSources(bool storyOnly)
    {
        if (_languages == null || _exportOwner != null) return;
        foreach (string path in _languages.Paths)
        {
            if (storyOnly && path.StartsWith("data/cards/", StringComparison.Ordinal)) continue;
            if (!_bound.Contains(path)) throw new InvalidDataException($"{_languages.SourcePath(path)} 没有可翻译的文本");
        }
    }

    public string Export() => _template.Count > 0
        ? ParaTranzExtractor.ToJson(_template.OrderBy(entry => entry.Key, StringComparer.Ordinal).ToArray())
        : throw new InvalidDataException($"找不到内容包或没有可翻译的文本 {_exportOwner}");

    internal static string LineKey(EraDialoguePlan plan, string speaker) =>
        plan.Id ?? EraDialogueCursor.ContentKey(plan, speaker)[..16];
}
