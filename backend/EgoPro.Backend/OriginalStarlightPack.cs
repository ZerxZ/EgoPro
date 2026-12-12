using System.Text;
using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

/// <summary>
/// 100% 原创演示卡包与卡组加载适配器（遵循 AGENTS.md 第 3 节零科乐美素材铁律，卡号段 90000101+）。
/// 所有卡片定义由 <c>data/cards/**/*.erc</c>（及启用 Mod）提供，全部卡片效果脚本由 <c>data/cards/scripts/*.lua</c> 动态加载，
/// C# 源码内零硬编码卡表、零硬编码卡组、零内嵌 Lua 字符串。
/// </summary>
public static class OriginalStarlightPack
{
    public const int AriaAceCode = 90000101;
    public const int LeonAceCode = 90000102;

    public static IReadOnlyList<DiyCardEntry> ResolveAllCardEntries(EraGameContentSnapshot? content = null)
    {
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        return snap.Cards.Select(static c => c.ToDiyCardEntry()).ToList();
    }

    public static InMemoryCardRepository CreateCardRepository(EraGameContentSnapshot? content = null) =>
        new(ResolveAllCardEntries(content).Select(static e => e.ToCard()));

    public static InMemoryNamedCardRepository CreateNamedCardRepository(EraGameContentSnapshot? content = null) =>
        new(ResolveAllCardEntries(content).Select(static e => e.ToNamedCard()));

    /// <summary>
    /// 按 <see cref="EraCardDef.EffectScriptFile"/> 与 <c>data/cards/scripts/*.lua</c>（含启用 Mod）动态构建内存脚本提供器，支持实时热重载。
    /// </summary>
    public static InMemoryScriptProvider CreateScriptProvider(
        EraGameContentSnapshot? content = null,
        EgoProWorkspaceLocator? workspace = null)
    {
        var provider = new InMemoryScriptProvider();
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        IReadOnlyList<string> scriptDirs = EraGameContentRegistry.ProbeCardScriptDirectories(workspace);
        var registeredNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // 1. 按卡片 .erc 中显式声明的 set_script("c90000xxx.lua") 优先定位（先找 Mod/同级 scripts 目录，再找全局 cards/scripts）
        foreach (EraCardDef card in snap.Cards)
        {
            if (string.IsNullOrWhiteSpace(card.EffectScriptFile))
                continue;

            string rawScript = card.EffectScriptFile.Trim().Replace('\\', '/');
            string fileName = Path.GetFileName(rawScript);
            if (string.IsNullOrWhiteSpace(fileName))
                continue;

            string? resolvedPath = TryResolveCardScriptPath(card.SourceFile, rawScript, fileName, scriptDirs);
            if (resolvedPath is not null && TryRegisterScriptFile(provider, fileName, resolvedPath))
                registeredNames.Add(fileName);
        }

        // 2. 自动扫描 data/cards/scripts/（及 Mod 的 data/cards/scripts/）下其余 c*.lua 脚本
        for (int i = 0; i < scriptDirs.Count; i++)
        {
            string dir = scriptDirs[i];
            if (!Directory.Exists(dir))
                continue;

            foreach (string luaFile in Directory.EnumerateFiles(dir, "*.lua", SearchOption.TopDirectoryOnly)
                         .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(luaFile);
                if (registeredNames.Contains(fileName))
                    continue;
                if (TryRegisterScriptFile(provider, fileName, luaFile))
                    registeredNames.Add(fileName);
            }
        }

        return provider;
    }

    public static YdkDeckData CreateAriaStarterDeck(EraGameContentSnapshot? content = null) =>
        CreateDeckFromContent("builtin:starlight_aria", "Starlight_Aria", AriaAceCode, content);

    public static YdkDeckData CreateLeonVanguardDeck(EraGameContentSnapshot? content = null) =>
        CreateDeckFromContent("builtin:vanguard_leon", "Vanguard_Leon", LeonAceCode, content);

    internal static YdkDeckData CreateDeckFromContent(
        string deckId,
        string fallbackName,
        int fallbackCardCode,
        EraGameContentSnapshot? content = null)
    {
        EraGameContentSnapshot snap = content ?? EraGameContentRegistry.GetOrLoadDefault();
        EraStarterDeckDef? fromErc = snap.StarterDecks.FirstOrDefault(d =>
            string.Equals(d.Id, deckId, StringComparison.OrdinalIgnoreCase));
        if (fromErc is { MainCardCodes.Count: > 0 })
        {
            return new YdkDeckData(
                fallbackName,
                fromErc.MainCardCodes.ToList(),
                fromErc.ExtraCardCodes.ToList(),
                fromErc.SideCardCodes.ToList(),
                []);
        }

        EraStarterDeckDef? anyDeck = snap.StarterDecks.FirstOrDefault(static d => d.MainCardCodes.Count > 0);
        if (anyDeck is not null)
        {
            return new YdkDeckData(
                fallbackName,
                anyDeck.MainCardCodes.ToList(),
                anyDeck.ExtraCardCodes.ToList(),
                anyDeck.SideCardCodes.ToList(),
                []);
        }

        return new YdkDeckData(fallbackName, Enumerable.Repeat(fallbackCardCode, 40).ToList(), [], [], []);
    }

    private static string? TryResolveCardScriptPath(
        string cardSourceErcPath,
        string configuredRelative,
        string fileName,
        IReadOnlyList<string> scriptDirs)
    {
        // High priority: Mod / workspace script directories (already ordered Mod-first by ProbeCardScriptDirectories)
        for (int i = 0; i < scriptDirs.Count; i++)
        {
            string candidate = Path.Combine(scriptDirs[i], fileName);
            if (File.Exists(candidate))
                return candidate;
        }

        if (!string.IsNullOrWhiteSpace(cardSourceErcPath))
        {
            string? srcDir = Path.GetDirectoryName(cardSourceErcPath);
            if (!string.IsNullOrEmpty(srcDir))
            {
                string direct = Path.Combine(srcDir, configuredRelative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(direct))
                    return direct;

                string siblingScripts = Path.Combine(srcDir, "scripts", fileName);
                if (File.Exists(siblingScripts))
                    return siblingScripts;
            }
        }

        return null;
    }

    private static bool TryRegisterScriptFile(InMemoryScriptProvider provider, string scriptKey, string fullPath)
    {
        try
        {
            string luaText = File.ReadAllText(fullPath, Encoding.UTF8);
            if (string.IsNullOrWhiteSpace(luaText))
                return false;
            provider.RegisterText(scriptKey, luaText);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
