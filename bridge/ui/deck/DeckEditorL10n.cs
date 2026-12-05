using EgoPro.Backend;

namespace EgoPro.GodotBridge.UI;

/// <summary>
/// 卡组编辑器多语种本地化查表助手（优先消费外部工作区 <c>localization/</c> ParaTranz/PO/CSV/ZIP 覆盖，
/// 缺省自动按当前语言回退内置 <c>zh-CN</c> / <c>en-US</c> / <c>ja-JP</c> 词条）。
/// </summary>
public static class DeckEditorL10n
{
	private static readonly Dictionary<string, (string En, string Ja)> s_defaults = new(StringComparer.OrdinalIgnoreCase)
	{
		["deck_editor.back"] = ("← Back", "← 戻る"),
		["deck_editor.rename"] = ("Rename", "改名"),
		["deck_editor.clone_local"] = ("Clone Local", "ローカル複製"),
		["deck_editor.undo"] = ("↶ Undo", "↶ 元に戻す"),
		["deck_editor.redo"] = ("↷ Redo", "↷ やり直す"),
		["deck_editor.sort"] = ("Sort [S]", "ソート [S]"),
		["deck_editor.shuffle"] = ("Shuffle [R]", "シャッフル [R]"),
		["deck_editor.clear"] = ("Clear", "クリア"),
		["deck_editor.test_hand"] = ("Test/Stats", "試手/分析"),
		["deck_editor.cosmetics"] = ("Look", "外観"),
		["deck_editor.save"] = ("Save", "保存"),
		["deck_editor.save_dirty"] = ("Save *", "保存 *"),
		["deck_editor.start_duel"] = ("✦ Duel", "✦ デュエル"),
		["deck_editor.inspector"] = ("Card Info", "カード詳細"),
		["deck_editor.main_deck"] = ("Main Deck", "メインデッキ"),
		["deck_editor.extra_deck"] = ("Extra Deck", "EXデッキ"),
		["deck_editor.side_deck"] = ("Side Deck", "サイドデッキ"),
		["deck_editor.tab_catalog"] = ("Catalog", "カード一覧"),
		["deck_editor.tab_bookmarks"] = ("★ Saved", "★ お気に入り"),
		["deck_editor.tab_history"] = ("History", "履歴"),
		["deck_editor.filter"] = ("Filter", "絞り込み"),
		["deck_editor.reset"] = ("Reset", "リセット"),
		["deck_editor.related"] = ("Related", "関連カード"),
		["deck_editor.bookmark"] = ("☆ Save", "☆ 登録"),
		["deck_editor.bookmarked"] = ("★ Saved", "★ 登録済"),
		["deck_editor.pickup"] = ("Cover", "表紙設定"),
		["deck_editor.pickup_on"] = ("★ Cover", "★ 表紙"),
		["deck_editor.expand"] = ("Expand", "拡大"),
		["deck_editor.change_side_title"] = ("⚔ Match Side Decking", "⚔ マッチ サイドチェンジ"),
		["deck_editor.change_side_confirm"] = ("✓ Confirm Side & Next Game", "✓ サイド確定・次戦へ"),
		["deck_editor.change_side_reset"] = ("Reset Side", "元に戻す"),
		["deck_editor.opp_exposed_title"] = ("👁 Opponent Revealed Cards", "👁 相手公開カード情報"),
	};

	public static string Tr(DuelBackendService? svc, string key, string zhFallback)
	{
		string locale = svc?.ActiveLocale ?? "zh-CN";
		string langFallback = zhFallback;
		if (s_defaults.TryGetValue(key, out (string En, string Ja) pair))
		{
			if (locale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
				langFallback = pair.En;
			else if (locale.StartsWith("ja", StringComparison.OrdinalIgnoreCase))
				langFallback = pair.Ja;
		}
		return svc is not null ? svc.Translate(key, langFallback) : langFallback;
	}
}
