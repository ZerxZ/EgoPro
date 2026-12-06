using System.Text;
using System.Text.RegularExpressions;

namespace EgoPro.Backend.Studio;

public enum StudioBlockKind : byte
{
	EventHeader = 0,
	SceneBg = 1,
	Audio = 2,
	Dialogue = 3,
	SpineCue = 4,
	Choice = 5,
	DuelTrigger = 6,
	Variable = 7,
	Comment = 8,
	RawCode = 9,
	Condition = 10,
	FlowControl = 11,
}

public sealed class StudioScriptBlock
{
	public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
	public StudioBlockKind Kind { get; set; } = StudioBlockKind.Dialogue;
	public string Title { get; set; } = "";
	public string Speaker { get; set; } = "player";
	public string Expression { get; set; } = "normal";
	public string Text { get; set; } = "";
	public string Param1 { get; set; } = ""; // e.g. side / bg name / bgm path / opponent / var key / cond op
	public string Param2 { get; set; } = ""; // e.g. spine_key / transition / volume / deck / var op / syntax style
	public string Param3 { get; set; } = ""; // e.g. gesture / duration_ms / loop / branch target / var value
	public string Indent { get; set; } = ""; // preserves original tab/space indentation for lossless .erk roundtrip
	public string RawLine { get; set; } = "";

	public StudioScriptBlock Clone() => new()
	{
		Id = Guid.NewGuid().ToString("N")[..8],
		Kind = Kind,
		Title = Title,
		Speaker = Speaker,
		Expression = Expression,
		Text = Text,
		Param1 = Param1,
		Param2 = Param2,
		Param3 = Param3,
		Indent = Indent,
		RawLine = RawLine,
	};
}

public sealed class StudioScriptDocument
{
	public string FilePath { get; set; } = "";
	public string RelativePath { get; set; } = "";
	public string Title { get; set; } = "";
	public string OwnerScope { get; set; } = "core"; // "core" or mod folder name
	public string RawSource { get; set; } = "";
	public List<StudioScriptBlock> Blocks { get; set; } = [];
	public List<string> Speakers { get; set; } = [];
	public int BranchCount { get; set; }
	public bool IsDirty { get; set; }
}

public sealed record StudioMapNode(
	string Id,
	string Title,
	string Kind, // "chapter" | "branch" | "duel" | "ending"
	string Subtitle,
	float X,
	float Y,
	string ScriptPath,
	int BlockIndex,
	IReadOnlyList<string> Speakers,
	int BranchCount,
	int BlockCount);

public sealed record StudioMapEdge(
	string FromId,
	string ToId,
	string Label,
	string Kind); // "main" | "branch" | "duel"

public sealed record StudioNarrativeMap(
	IReadOnlyList<StudioMapNode> Nodes,
	IReadOnlyList<StudioMapEdge> Edges,
	IReadOnlyList<StudioBranchIndexItem> BranchIndex);

public sealed record StudioBranchIndexItem(
	string ChapterTitle,
	string ScriptPath,
	int BlockIndex,
	string PromptText,
	IReadOnlyList<string> OptionLabels);

public sealed record StudioVariableEntry(
	string Key,
	string DisplayName,
	string ValueType, // "数值" | "文本" | "布尔"
	string Scope,     // "系统变量" | "角色变量" | "项目变量"
	string Retention, // "当前存档" | "跨存档" | "实时状态"
	string DefaultValue,
	int ReferenceCount);

public sealed record StudioAssetItem(
	string RelativePath,
	string FullPath,
	string FileName,
	string Category, // "image" | "spine" | "audio" | "script" | "character" | "localization" | "package" | "other"
	long SizeBytes,
	int ReferenceCount);

public sealed record StudioAssetReport(
	long TotalBytes,
	int TotalFiles,
	int ReferencedFiles,
	int OrphanFiles,
	IReadOnlyDictionary<string, (int Count, long Bytes)> CategoryStats,
	IReadOnlyList<StudioAssetItem> TopLargest,
	IReadOnlyList<StudioAssetItem> AllItems);

/// <summary>
/// 纯 C# 可视化剧本积木解析/序列化引擎、叙事地图构建器与资产引用审计服务（零 Godot 依赖）。
/// </summary>
public static partial class StudioScriptAndAssetService
{
	[GeneratedRegex("""@EVENT\s*(?:\(\s*"([^"]+)"\s*\)|"([^"]+)")""", RegexOptions.IgnoreCase)]
	private static partial Regex RxEvent();

	[GeneratedRegex("""@KOJO\s*(?:\(\s*"([^"]+)"\s*\)|([A-Za-z_][A-Za-z0-9_.-]*))""", RegexOptions.IgnoreCase)]
	private static partial Regex RxKojo();

	[GeneratedRegex("""@TALK\s*\((.*)\)""", RegexOptions.IgnoreCase)]
	private static partial Regex RxTalk();

	[GeneratedRegex("""say\s*\(\s*([^,]+)\s*,\s*"([^"]*)"\s*,\s*"([^"]*)"\s*\)""", RegexOptions.IgnoreCase)]
	private static partial Regex RxSay();

	[GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_]*)\.([A-Za-z_][A-Za-z0-9_]*)\s*:\s*(.+)$")]
	private static partial Regex RxDotDialogue();

	[GeneratedRegex("""vn_spine_cue\s*\((.*)\)""", RegexOptions.IgnoreCase)]
	private static partial Regex RxSpineCue();

	[GeneratedRegex("""@CHOICE\s*\((.*)\)""", RegexOptions.IgnoreCase)]
	private static partial Regex RxChoice();

	[GeneratedRegex(@"^@CHOICE\s+""([^""]+)""\s*(.*)$", RegexOptions.IgnoreCase)]
	private static partial Regex RxEraChoice();

	[GeneratedRegex("""@DUEL\s*\((.*)\)""", RegexOptions.IgnoreCase)]
	private static partial Regex RxDuel();

	[GeneratedRegex(@"^@DO\s+([A-Za-z_][A-Za-z0-9_.]*)\s*(\+=|-=|\*=|/=|=)\s*(.+)$", RegexOptions.IgnoreCase)]
	private static partial Regex RxDoAssign();

	[GeneratedRegex(@"^@(IF|ELIF|ELSE)\b(.*)$", RegexOptions.IgnoreCase)]
	private static partial Regex RxCondition();

	[GeneratedRegex(@"^@(RETURN|GOTO|CALL)\b(.*)$", RegexOptions.IgnoreCase)]
	private static partial Regex RxFlowCtrl();

	[GeneratedRegex(@"^(?:export\s+)?function\s+([A-Za-z_][A-Za-z0-9_]*)\s*\(", RegexOptions.IgnoreCase)]
	private static partial Regex RxExportFunc();

	[GeneratedRegex(@"(\w+)\s*:\s*""([^""]*)""")]
	private static partial Regex RxNamedStringArg();

	[GeneratedRegex(@"(\w+)\s*=\s*""([^""]*)""")]
	private static partial Regex RxKvAttr();

	// =========================================================================
	// 1. Script Discovery, Block Parsing & Lossless Serialization
	// =========================================================================

	public static List<StudioScriptDocument> ScanScripts(string rootDir, string ownerScope = "core")
	{
		var docs = new List<StudioScriptDocument>();
		if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
			return docs;

		string fullRoot = Path.GetFullPath(rootDir);
		string[] dirs =
		[
			Path.Combine(fullRoot, "scripts"),
			Path.Combine(fullRoot, "content", "kojo"),
			Path.Combine(fullRoot, "content", "scripts"),
		];

		var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (string d in dirs)
		{
			if (!Directory.Exists(d))
				continue;

			foreach (string file in Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories)
						 .OrderBy(static p => p, StringComparer.OrdinalIgnoreCase))
			{
				string ext = Path.GetExtension(file);
				if (!ext.Equals(".erk", StringComparison.OrdinalIgnoreCase) &&
					!ext.Equals(".ers", StringComparison.OrdinalIgnoreCase))
					continue;

				string full = Path.GetFullPath(file);
				if (!seen.Add(full))
					continue;

				string src = "";
				try { src = File.ReadAllText(full, Encoding.UTF8); }
				catch { continue; }

				docs.Add(BuildDocument(full, Path.GetRelativePath(fullRoot, full).Replace('\\', '/'), ownerScope, src));
			}
		}

		return docs;
	}

	public static StudioScriptDocument BuildDocument(string fullPath, string relativePath, string ownerScope, string source)
	{
		var blocks = ParseBlocks(source);
		var speakers = blocks
			.Where(static b => b.Kind == StudioBlockKind.Dialogue && !string.IsNullOrWhiteSpace(b.Speaker))
			.Select(static b => b.Speaker)
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();

		string title = blocks.FirstOrDefault(static b => b.Kind == StudioBlockKind.EventHeader)?.Title
			?? Path.GetFileNameWithoutExtension(fullPath);

		return new StudioScriptDocument
		{
			FilePath = fullPath,
			RelativePath = relativePath,
			Title = string.IsNullOrWhiteSpace(title) ? Path.GetFileNameWithoutExtension(fullPath) : title,
			OwnerScope = ownerScope,
			RawSource = source,
			Blocks = blocks,
			Speakers = speakers,
			BranchCount = blocks.Count(static b => b.Kind == StudioBlockKind.Choice),
		};
	}

	public static (bool Success, StudioScriptDocument? Doc, string Message) CreateScriptFile(
		string rootDir,
		string fileStem,
		string chapterTitle,
		string ownerScope = "core")
	{
		if (string.IsNullOrWhiteSpace(rootDir))
			return (false, null, "工程目录无效。");

		string cleanStem = StudioManifestService.SanitizeFolderKey(fileStem);
		if (string.IsNullOrWhiteSpace(cleanStem))
			cleanStem = "chapter_" + DateTime.UtcNow.ToString("HHmmss");

		string scriptsDir = Path.Combine(rootDir, "scripts");
		Directory.CreateDirectory(scriptsDir);
		string filePath = Path.Combine(scriptsDir, cleanStem + ".erk");
		if (File.Exists(filePath))
			return (false, null, $"剧本文件已存在：{cleanStem}.erk");

		string title = string.IsNullOrWhiteSpace(chapterTitle) ? cleanStem : chapterTitle.Trim();
		string starter = $$"""
			// {{title}} — EraScript v1.0 交互式剧情与决斗口上脚本
			@EVENT("{{cleanStem}}")
			@KOJO on_{{cleanStem}}
				// @SCENE name="星光决斗大厅" transition="fade" ms="600"
				// @BGM file="bgm/theme.ogg" volume="75" loop="true"
				aria.smile: 欢迎来到新章节「{{title}}」！准备好进入实战演出了吗？
				@CHOICE "continue" 「继续展开剧情！」
					aria.excited: 太棒了，让我们全力以赴吧！
					@DO aria.favor += 3
				@CHOICE "duel" 「直接开始立体决斗试炼！」
					leon.smirk: 很有气势，拿出你最强的卡组来一决胜负吧。
					@DO aria.favor += 2
				@RETURN true
			""";

		File.WriteAllText(filePath, starter, new UTF8Encoding(false));
		string rel = Path.GetRelativePath(Path.GetFullPath(rootDir), Path.GetFullPath(filePath)).Replace('\\', '/');
		var doc = BuildDocument(Path.GetFullPath(filePath), rel, ownerScope, starter);
		return (true, doc, $"✓ 已新建剧本：{rel}");
	}

	public static (bool Success, string Message) SaveDocument(StudioScriptDocument doc, bool syncBlocksToSource = true)
	{
		if (string.IsNullOrWhiteSpace(doc.FilePath))
			return (false, "剧本文件路径为空。");

		if (syncBlocksToSource)
			doc.RawSource = SerializeBlocks(doc.Blocks);

		string? dir = Path.GetDirectoryName(doc.FilePath);
		if (!string.IsNullOrWhiteSpace(dir))
			Directory.CreateDirectory(dir);

		File.WriteAllText(doc.FilePath, doc.RawSource, new UTF8Encoding(false));
		doc.IsDirty = false;
		doc.BranchCount = doc.Blocks.Count(static b => b.Kind == StudioBlockKind.Choice);
		doc.Speakers = doc.Blocks
			.Where(static b => b.Kind == StudioBlockKind.Dialogue && !string.IsNullOrWhiteSpace(b.Speaker))
			.Select(static b => b.Speaker)
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToList();
		return (true, $"✓ 已保存剧本：{doc.RelativePath}");
	}

	public static List<StudioScriptBlock> ParseBlocks(string? source)
	{
		var list = new List<StudioScriptBlock>();
		if (string.IsNullOrEmpty(source))
			return list;

		string[] lines = source.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
		for (int i = 0; i < lines.Length; i++)
		{
			string raw = lines[i];
			string trimmed = raw.Trim();
			if (trimmed.Length == 0)
				continue;

			int leadLen = raw.Length - raw.TrimStart().Length;
			string indent = leadLen > 0 ? raw[..leadLen] : "";

			// 1. Metadata directives encoded in comments (// @SCENE, // @BGM, // @SE, // @SET / // @VAR)
			if (StartsWithDirective(trimmed, "// @SCENE"))
			{
				var kv = ParseKvAttrs(trimmed);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.SceneBg,
					Title = kv.GetValueOrDefault("name", "场景切换"),
					Param1 = kv.GetValueOrDefault("name", "默认场景"),
					Param2 = kv.GetValueOrDefault("transition", "fade"),
					Param3 = kv.GetValueOrDefault("ms", "600"),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}
			if (StartsWithDirective(trimmed, "// @BGM") ||
				StartsWithDirective(trimmed, "// @SE"))
			{
				var kv = ParseKvAttrs(trimmed);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Audio,
					Title = StartsWithDirective(trimmed, "// @SE") ? "音效 SE" : "背景音乐 BGM",
					Param1 = kv.GetValueOrDefault("file", "bgm/theme.ogg"),
					Param2 = kv.GetValueOrDefault("volume", "80"),
					Param3 = kv.GetValueOrDefault("loop", "true"),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}
			if (StartsWithDirective(trimmed, "// @SET") ||
				StartsWithDirective(trimmed, "// @VAR"))
			{
				var kv = ParseKvAttrs(trimmed);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Variable,
					Title = "SET",
					Param1 = kv.GetValueOrDefault("key", "favor"),
					Param2 = kv.GetValueOrDefault("op", "+="),
					Param3 = kv.GetValueOrDefault("value", "5"),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 2. @EVENT / @KOJO / export function header
			var mEv = RxEvent().Match(trimmed);
			if (mEv.Success)
			{
				string evName = !string.IsNullOrEmpty(mEv.Groups[1].Value) ? mEv.Groups[1].Value : mEv.Groups[2].Value;
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.EventHeader,
					Title = evName,
					Param1 = "EVENT",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}
			var mKj = RxKojo().Match(trimmed);
			if (mKj.Success)
			{
				bool hasParen = !string.IsNullOrEmpty(mKj.Groups[1].Value);
				string kjName = hasParen ? mKj.Groups[1].Value : mKj.Groups[2].Value;
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.EventHeader,
					Title = kjName,
					Param1 = "KOJO",
					Param2 = hasParen ? "paren" : "bare",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 3. @IF / @ELIF / @ELSE conditions
			var mCond = RxCondition().Match(trimmed);
			if (mCond.Success)
			{
				string op = mCond.Groups[1].Value.ToUpperInvariant();
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Condition,
					Title = op == "ELSE" ? "否则分支" : "条件分支",
					Param1 = op,
					Text = mCond.Groups[2].Value.Trim(),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 4. @DO var += val
			var mDo = RxDoAssign().Match(trimmed);
			if (mDo.Success)
			{
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Variable,
					Title = "DO",
					Param1 = mDo.Groups[1].Value.Trim(),
					Param2 = mDo.Groups[2].Value.Trim(),
					Param3 = mDo.Groups[3].Value.Trim(),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 5. @RETURN / @GOTO / @CALL
			var mFlow = RxFlowCtrl().Match(trimmed);
			if (mFlow.Success)
			{
				string fk = mFlow.Groups[1].Value.ToUpperInvariant();
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.FlowControl,
					Title = fk == "RETURN" ? "结束返回" : (fk == "GOTO" ? "跳转到事件" : "调用子剧情"),
					Param1 = fk,
					Text = mFlow.Groups[2].Value.Trim(),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 6. @CHOICE(...) or EraScript v1.0 @CHOICE "id" 「label」
			var mCh = RxChoice().Match(trimmed);
			if (mCh.Success)
			{
				var named = ParseNamedStringArgs(mCh.Groups[1].Value);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Choice,
					Title = "分支选项",
					Text = named.GetValueOrDefault("prompt", "做出选择"),
					Param1 = named.GetValueOrDefault("options", "选项 A|选项 B"),
					Param2 = "inline",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}
			var mEraCh = RxEraChoice().Match(trimmed);
			if (mEraCh.Success)
			{
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Choice,
					Title = "交互选项",
					Param1 = mEraCh.Groups[1].Value.Trim(),
					Text = mEraCh.Groups[2].Value.Trim(),
					Param2 = "era",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 7. @DUEL(...)
			var mDuel = RxDuel().Match(trimmed);
			if (mDuel.Success)
			{
				var named = ParseNamedStringArgs(mDuel.Groups[1].Value);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.DuelTrigger,
					Title = "触发立体决斗",
					Param1 = named.GetValueOrDefault("opponent", "leon"),
					Param2 = named.GetValueOrDefault("deck", "builtin:vanguard_leon"),
					Param3 = named.GetValueOrDefault("mode", "single_1v1"),
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 8. @TALK(...), say(...), or EraScript v1.0 unified dot-expression `speaker.expr: text`
			var mTalk = RxTalk().Match(trimmed);
			if (mTalk.Success)
			{
				var named = ParseNamedStringArgs(mTalk.Groups[1].Value);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Dialogue,
					Speaker = named.GetValueOrDefault("speaker", "player"),
					Expression = named.GetValueOrDefault("expr", "normal"),
					Text = named.GetValueOrDefault("text", ""),
					Param1 = "talk",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}
			var mSay = RxSay().Match(trimmed);
			if (mSay.Success)
			{
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Dialogue,
					Speaker = mSay.Groups[1].Value.Trim().Trim('"', '\''),
					Expression = mSay.Groups[2].Value,
					Text = mSay.Groups[3].Value,
					Param1 = "say",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}
			var mDot = RxDotDialogue().Match(trimmed);
			if (mDot.Success)
			{
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Dialogue,
					Speaker = mDot.Groups[1].Value.Trim(),
					Expression = mDot.Groups[2].Value.Trim(),
					Text = mDot.Groups[3].Value.Trim(),
					Param1 = "dot",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 9. vn_spine_cue(...)
			var mSp = RxSpineCue().Match(trimmed);
			if (mSp.Success)
			{
				string[] parts = SplitCsvLite(mSp.Groups[1].Value);
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.SpineCue,
					Title = "Spine 动态立绘",
					Param1 = parts.Length > 0 ? parts[0] : "left",
					Param2 = parts.Length > 1 ? parts[1] : "",
					Expression = parts.Length > 3 ? parts[3] : "normal",
					Param3 = parts.Length > 4 ? parts[4] : "",
					Text = parts.Length > 2 ? parts[2] : "idle",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 10. EraScript .ers function entry
			var mFn = RxExportFunc().Match(trimmed);
			if (mFn.Success)
			{
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.EventHeader,
					Title = mFn.Groups[1].Value,
					Param1 = "FUNC",
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 11. Heading or note comment
			if (trimmed.StartsWith('#') || trimmed.StartsWith("//", StringComparison.Ordinal))
			{
				string noteText = trimmed.StartsWith("//", StringComparison.Ordinal) ? trimmed[2..].Trim() : trimmed[1..].Trim();
				list.Add(new StudioScriptBlock
				{
					Kind = StudioBlockKind.Comment,
					Title = trimmed.StartsWith('#') ? "章节注释" : "笔记",
					Text = noteText,
					Indent = indent,
					RawLine = raw,
				});
				continue;
			}

			// 12. Fallback: preserve arbitrary EraScript line losslessly
			list.Add(new StudioScriptBlock
			{
				Kind = StudioBlockKind.RawCode,
				Title = "EraScript 代码",
				Text = raw,
				Indent = indent,
				RawLine = raw,
			});
		}

		return list;
	}

	public static string SerializeBlocks(IReadOnlyList<StudioScriptBlock> blocks)
	{
		var sb = new StringBuilder();
		for (int i = 0; i < blocks.Count; i++)
		{
			var b = blocks[i];
			string ind = b.Indent ?? "";
			string line = b.Kind switch
			{
				StudioBlockKind.EventHeader when string.Equals(b.Param1, "FUNC", StringComparison.OrdinalIgnoreCase) =>
					!string.IsNullOrWhiteSpace(b.RawLine) ? b.RawLine : $"{ind}export function {b.Title}() {{",
				StudioBlockKind.EventHeader when string.Equals(b.Param1, "KOJO", StringComparison.OrdinalIgnoreCase) =>
					string.Equals(b.Param2, "bare", StringComparison.OrdinalIgnoreCase)
						? $"{ind}@KOJO {b.Title}"
						: $"{ind}@KOJO(\"{Escape(b.Title)}\")",
				StudioBlockKind.EventHeader =>
					$"{ind}@EVENT(\"{Escape(b.Title)}\")",
				StudioBlockKind.SceneBg =>
					$"{ind}// @SCENE name=\"{Escape(b.Param1)}\" transition=\"{Escape(string.IsNullOrWhiteSpace(b.Param2) ? "fade" : b.Param2)}\" ms=\"{Escape(string.IsNullOrWhiteSpace(b.Param3) ? "600" : b.Param3)}\"",
				StudioBlockKind.Audio =>
					$"{ind}// @BGM file=\"{Escape(b.Param1)}\" volume=\"{Escape(string.IsNullOrWhiteSpace(b.Param2) ? "80" : b.Param2)}\" loop=\"{Escape(string.IsNullOrWhiteSpace(b.Param3) ? "true" : b.Param3)}\"",
				StudioBlockKind.Dialogue when string.Equals(b.Param1, "dot", StringComparison.OrdinalIgnoreCase) =>
					$"{ind}{(string.IsNullOrWhiteSpace(b.Speaker) ? "player" : b.Speaker)}.{(string.IsNullOrWhiteSpace(b.Expression) ? "normal" : b.Expression)}: {b.Text}",
				StudioBlockKind.Dialogue =>
					$"{ind}@TALK(speaker: \"{Escape(string.IsNullOrWhiteSpace(b.Speaker) ? "player" : b.Speaker)}\", expr: \"{Escape(string.IsNullOrWhiteSpace(b.Expression) ? "normal" : b.Expression)}\", text: \"{Escape(b.Text)}\")",
				StudioBlockKind.SpineCue =>
					$"{ind}vn_spine_cue(\"{Escape(string.IsNullOrWhiteSpace(b.Param1) ? "left" : b.Param1)}\", \"{Escape(b.Param2)}\", \"{Escape(string.IsNullOrWhiteSpace(b.Text) ? "idle" : b.Text)}\", \"{Escape(string.IsNullOrWhiteSpace(b.Expression) ? "normal" : b.Expression)}\", \"{Escape(b.Param3)}\", \"\", 0.22)",
				StudioBlockKind.Choice when string.Equals(b.Param2, "era", StringComparison.OrdinalIgnoreCase) =>
					$"{ind}@CHOICE \"{Escape(string.IsNullOrWhiteSpace(b.Param1) ? "opt" : b.Param1)}\" {b.Text}",
				StudioBlockKind.Choice =>
					$"{ind}@CHOICE(prompt: \"{Escape(b.Text)}\", options: \"{Escape(string.IsNullOrWhiteSpace(b.Param1) ? "选项 A|选项 B" : b.Param1)}\")",
				StudioBlockKind.DuelTrigger =>
					$"{ind}@DUEL(opponent: \"{Escape(string.IsNullOrWhiteSpace(b.Param1) ? "leon" : b.Param1)}\", deck: \"{Escape(b.Param2)}\", mode: \"{Escape(string.IsNullOrWhiteSpace(b.Param3) ? "single_1v1" : b.Param3)}\")",
				StudioBlockKind.Variable when string.Equals(b.Title, "DO", StringComparison.OrdinalIgnoreCase) =>
					$"{ind}@DO {b.Param1} {(string.IsNullOrWhiteSpace(b.Param2) ? "+=" : b.Param2)} {b.Param3}",
				StudioBlockKind.Variable =>
					$"{ind}// @SET key=\"{Escape(b.Param1)}\" op=\"{Escape(string.IsNullOrWhiteSpace(b.Param2) ? "+=" : b.Param2)}\" value=\"{Escape(b.Param3)}\"",
				StudioBlockKind.Condition =>
					string.Equals(b.Param1, "ELSE", StringComparison.OrdinalIgnoreCase)
						? $"{ind}@ELSE"
						: $"{ind}@{(string.IsNullOrWhiteSpace(b.Param1) ? "IF" : b.Param1)} {b.Text}",
				StudioBlockKind.FlowControl =>
					string.IsNullOrWhiteSpace(b.Text)
						? $"{ind}@{(string.IsNullOrWhiteSpace(b.Param1) ? "RETURN" : b.Param1)}"
						: $"{ind}@{(string.IsNullOrWhiteSpace(b.Param1) ? "RETURN" : b.Param1)} {b.Text}",
				StudioBlockKind.Comment =>
					string.Equals(b.Title, "章节注释", StringComparison.Ordinal) ? $"{ind}# {b.Text}" : $"{ind}// {b.Text}",
				_ => string.IsNullOrEmpty(b.Text) ? b.RawLine : b.Text,
			};
			sb.AppendLine(line);
		}
		return sb.ToString();
	}

	// =========================================================================
	// 2. Story Flowchart (单剧本细粒度流程图) & Narrative Map (全局叙事地图)
	// =========================================================================

	public readonly record struct PlayableChoiceOption(
		string Id,
		string Label,
		int ChoiceBlockIndex,
		int FirstBodyBlockIndex,
		int NextSiblingOrEndBlockIndex);

	/// <summary>
	/// 收集从 <paramref name="startChoiceIndex"/> 开始的连续 EraScript v1.0 <c>@CHOICE "id" 「文本」</c> 选项组及其各自跳转体范围，
	/// 供「实时舞台预览播放器」点击选项直接跳转与「剧情流程图」扇出布局共用。
	/// </summary>
	public static List<PlayableChoiceOption> CollectEraChoiceGroup(IReadOnlyList<StudioScriptBlock> blocks, int startChoiceIndex)
	{
		var result = new List<PlayableChoiceOption>();
		if (startChoiceIndex < 0 || startChoiceIndex >= blocks.Count)
			return result;

		var first = blocks[startChoiceIndex];
		if (first.Kind != StudioBlockKind.Choice)
			return result;

		if (!string.Equals(first.Param2, "era", StringComparison.OrdinalIgnoreCase))
		{
			string[] opts = first.Param1.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
			if (opts.Length == 0) opts = ["选项 A", "选项 B"];
			for (int k = 0; k < opts.Length; k++)
			{
				result.Add(new PlayableChoiceOption(
					$"opt_{k}",
					opts[k],
					startChoiceIndex,
					Math.Min(startChoiceIndex + 1, blocks.Count - 1),
					Math.Min(startChoiceIndex + 1, blocks.Count)));
			}
			return result;
		}

		int baseIndent = CountIndentWidth(first.Indent);
		int cursor = startChoiceIndex;

		while (cursor < blocks.Count)
		{
			var cb = blocks[cursor];
			if (cb.Kind != StudioBlockKind.Choice ||
				!string.Equals(cb.Param2, "era", StringComparison.OrdinalIgnoreCase) ||
				CountIndentWidth(cb.Indent) != baseIndent)
				break;

			int bodyStart = cursor + 1;
			int bodyEnd = bodyStart;
			while (bodyEnd < blocks.Count)
			{
				var nb = blocks[bodyEnd];
				if (nb.Kind == StudioBlockKind.EventHeader)
					break;
				int nInd = CountIndentWidth(nb.Indent);
				if (nInd <= baseIndent && nb.Kind != StudioBlockKind.Comment)
					break;
				bodyEnd++;
			}

			string cleanLabel = cb.Text.Trim().Trim('「', '」', '"');
			if (string.IsNullOrWhiteSpace(cleanLabel))
				cleanLabel = cb.Param1;

			result.Add(new PlayableChoiceOption(
				cb.Param1,
				cleanLabel,
				cursor,
				bodyStart < bodyEnd ? bodyStart : bodyEnd,
				bodyEnd));

			cursor = bodyEnd;
		}

		// Recompute shared exit index (the block right after the entire @CHOICE group)
		int groupExit = cursor;
		for (int i = 0; i < result.Count; i++)
		{
			var item = result[i];
			result[i] = item with { NextSiblingOrEndBlockIndex = groupExit };
		}
		return result;
	}

	/// <summary>
	/// 构建单个剧本的细粒度可视化 **剧情流程图**（自动按 <c>@EVENT/@KOJO</c> 分泳道，支持 <c>@IF/@ELSE</c> 条件分叉、
	/// <c>@CHOICE</c> 多选项扇出、对白聚合节点、<c>@DUEL</c> 决斗、<c>@DO</c> 变量与 <c>@RETURN</c> 汇合，零节点重叠）。
	/// </summary>
	public static StudioNarrativeMap BuildStoryFlowchart(StudioScriptDocument? doc, bool horizontalLayout = true)
	{
		var nodes = new List<StudioMapNode>();
		var edges = new List<StudioMapEdge>();
		var branches = new List<StudioBranchIndexItem>();

		if (doc is null || doc.Blocks.Count == 0)
			return new StudioNarrativeMap(nodes, edges, branches);

		// Partition script into Event/Kojo lanes
		var lanes = new List<(string LaneTitle, string KojoSub, int StartIdx, int EndIdx)>();
		int i = 0;
		while (i < doc.Blocks.Count)
		{
			if (doc.Blocks[i].Kind == StudioBlockKind.EventHeader)
			{
				int start = i;
				string title = doc.Blocks[i].Title;
				string sub = doc.Blocks[i].Param1;
				i++;
				if (i < doc.Blocks.Count && doc.Blocks[i].Kind == StudioBlockKind.EventHeader &&
					string.Equals(doc.Blocks[i].Param1, "KOJO", StringComparison.OrdinalIgnoreCase) &&
					!string.Equals(sub, "KOJO", StringComparison.OrdinalIgnoreCase))
				{
					sub = doc.Blocks[i].Title;
					i++;
				}
				while (i < doc.Blocks.Count && doc.Blocks[i].Kind != StudioBlockKind.EventHeader)
					i++;
				lanes.Add((title, sub, start, i));
			}
			else
			{
				int start = i;
				while (i < doc.Blocks.Count && doc.Blocks[i].Kind != StudioBlockKind.EventHeader)
					i++;
				bool hasContent = false;
				for (int k = start; k < i; k++)
				{
					if (doc.Blocks[k].Kind != StudioBlockKind.Comment) { hasContent = true; break; }
				}
				if (hasContent)
					lanes.Add((doc.Title, "主流程", start, i));
			}
		}

		if (lanes.Count == 0)
			lanes.Add((doc.Title, "剧本流程", 0, doc.Blocks.Count));

		const float colPitchH = 248f;
		const float rowPitchH = 104f;
		const float laneGapH = 44f;
		const float colPitchV = 226f;
		const float rowPitchV = 114f;
		const float laneGapV = 54f;

		float laneCursor = 42f;
		int seqId = 0;

		for (int l = 0; l < lanes.Count; l++)
		{
			var (laneTitle, kojoSub, startIdx, endIdx) = lanes[l];
			var laneNodes = new List<(StudioMapNode Node, int StepCol, int SubRow)>();
			var frontier = new List<string>();
			int stepCol = 0;
			int maxSubRows = 1;

			string entryId = $"fn_{seqId++}";
			laneNodes.Add((new StudioMapNode(
				Id: entryId,
				Title: laneTitle,
				Kind: "event",
				Subtitle: string.IsNullOrWhiteSpace(kojoSub) ? "事件入口" : $"入口 · {kojoSub}",
				X: 0f, Y: 0f,
				ScriptPath: doc.FilePath,
				BlockIndex: startIdx,
				Speakers: [],
				BranchCount: 0,
				BlockCount: Math.Max(1, endIdx - startIdx)), 0, 0));
			frontier.Add(entryId);
			stepCol = 1;

			int b = startIdx;
			// Skip leading EVENT/KOJO headers already folded into entry node
			while (b < endIdx && doc.Blocks[b].Kind == StudioBlockKind.EventHeader)
				b++;

			while (b < endIdx)
			{
				var blk = doc.Blocks[b];
				if (blk.Kind == StudioBlockKind.Comment || blk.Kind == StudioBlockKind.RawCode)
				{
					b++;
					continue;
				}

				// A. @IF / @ELSE Condition Split
				if (blk.Kind == StudioBlockKind.Condition && string.Equals(blk.Param1, "IF", StringComparison.OrdinalIgnoreCase))
				{
					int baseInd = CountIndentWidth(blk.Indent);
					string condId = $"fn_{seqId++}";
					laneNodes.Add((new StudioMapNode(
						Id: condId,
						Title: "条件分支 @IF",
						Kind: "condition",
						Subtitle: string.IsNullOrWhiteSpace(blk.Text) ? "条件判断" : blk.Text,
						X: 0f, Y: 0f,
						ScriptPath: doc.FilePath,
						BlockIndex: b,
						Speakers: [],
						BranchCount: 2,
						BlockCount: 1), stepCol, 0));
					foreach (string f in frontier)
						edges.Add(new StudioMapEdge(f, condId, "", "main"));

					// Scan True body & optional Else body
					int tStart = b + 1;
					int tEnd = tStart;
					while (tEnd < endIdx && CountIndentWidth(doc.Blocks[tEnd].Indent) > baseInd)
						tEnd++;

					int eStart = -1, eEnd = -1;
					int afterCond = tEnd;
					if (afterCond < endIdx && doc.Blocks[afterCond].Kind == StudioBlockKind.Condition &&
						string.Equals(doc.Blocks[afterCond].Param1, "ELSE", StringComparison.OrdinalIgnoreCase))
					{
						eStart = afterCond + 1;
						eEnd = eStart;
						while (eEnd < endIdx && CountIndentWidth(doc.Blocks[eEnd].Indent) > baseInd)
							eEnd++;
						afterCond = eEnd;
					}

					var nextFrontier = new List<string>();
					if (tEnd > tStart)
					{
						string tId = $"fn_{seqId++}";
						var (tTitle, tSub, tSpks) = SummarizeBlockRange(doc.Blocks, tStart, tEnd, "条件成立分支");
						laneNodes.Add((new StudioMapNode(tId, tTitle, "dialogue", tSub, 0f, 0f, doc.FilePath, tStart, tSpks, 0, tEnd - tStart), stepCol + 1, 0));
						edges.Add(new StudioMapEdge(condId, tId, "成立", "cond_true"));
						nextFrontier.Add(tId);
					}
					else
					{
						nextFrontier.Add(condId);
					}

					if (eStart >= 0 && eEnd > eStart)
					{
						string eId = $"fn_{seqId++}";
						var (eTitle, eSub, eSpks) = SummarizeBlockRange(doc.Blocks, eStart, eEnd, "否则分支");
						laneNodes.Add((new StudioMapNode(eId, eTitle, "dialogue", eSub, 0f, 0f, doc.FilePath, eStart, eSpks, 0, eEnd - eStart), stepCol + 1, 1));
						edges.Add(new StudioMapEdge(condId, eId, "否则", "cond_false"));
						nextFrontier.Add(eId);
						maxSubRows = Math.Max(maxSubRows, 2);
					}

					frontier = nextFrontier;
					stepCol += 2;
					b = afterCond;
					continue;
				}

				// B. @CHOICE Group (EraScript v1.0 multi-choice OR inline @CHOICE)
				if (blk.Kind == StudioBlockKind.Choice)
				{
					var opts = CollectEraChoiceGroup(doc.Blocks, b);
					if (opts.Count > 0)
					{
						branches.Add(new StudioBranchIndexItem(
							laneTitle,
							doc.FilePath,
							b,
							string.Equals(blk.Param2, "era", StringComparison.OrdinalIgnoreCase) ? $"{laneTitle} 互动分支" : blk.Text,
							opts.Select(static o => o.Label).ToList()));

						var nextFrontier = new List<string>();
						bool anyOutcome = false;
						int showCount = Math.Min(opts.Count, 5);
						maxSubRows = Math.Max(maxSubRows, showCount);

						for (int k = 0; k < showCount; k++)
						{
							var opt = opts[k];
							string chId = $"fn_{seqId++}";
							string badge = $"选项 {(char)('A' + k)}";
							laneNodes.Add((new StudioMapNode(
								Id: chId,
								Title: opt.Label,
								Kind: "branch",
								Subtitle: $"{badge} · {opt.Id}",
								X: 0f, Y: 0f,
								ScriptPath: doc.FilePath,
								BlockIndex: opt.ChoiceBlockIndex,
								Speakers: [],
								BranchCount: opts.Count,
								BlockCount: 1), stepCol, k));
							foreach (string f in frontier)
								edges.Add(new StudioMapEdge(f, chId, badge, "branch"));

							// Check if EraScript choice has indented body lines before next sibling
							int bodyEnd = k + 1 < opts.Count ? opts[k + 1].ChoiceBlockIndex : opt.NextSiblingOrEndBlockIndex;
							if (string.Equals(blk.Param2, "era", StringComparison.OrdinalIgnoreCase) && opt.FirstBodyBlockIndex < bodyEnd)
							{
								anyOutcome = true;
								string outId = $"fn_{seqId++}";
								var (oTitle, oSub, oSpks) = SummarizeBlockRange(doc.Blocks, opt.FirstBodyBlockIndex, bodyEnd, "选项回应");
								laneNodes.Add((new StudioMapNode(
									Id: outId,
									Title: oTitle,
									Kind: "dialogue",
									Subtitle: oSub,
									X: 0f, Y: 0f,
									ScriptPath: doc.FilePath,
									BlockIndex: opt.FirstBodyBlockIndex,
									Speakers: oSpks,
									BranchCount: 0,
									BlockCount: bodyEnd - opt.FirstBodyBlockIndex), stepCol + 1, k));
								edges.Add(new StudioMapEdge(chId, outId, "演出", "main"));
								nextFrontier.Add(outId);
							}
							else
							{
								nextFrontier.Add(chId);
							}
						}

						frontier = nextFrontier;
						stepCol += anyOutcome ? 2 : 1;
						b = Math.Max(b + 1, opts[^1].NextSiblingOrEndBlockIndex);
						continue;
					}
				}

				// C. Aggregate consecutive Dialogue / Scene / Audio / Spine beats into 1 crisp story node
				if (blk.Kind is StudioBlockKind.Dialogue or StudioBlockKind.SceneBg or StudioBlockKind.Audio or StudioBlockKind.SpineCue)
				{
					int runStart = b;
					while (b < endIdx && doc.Blocks[b].Kind is StudioBlockKind.Dialogue or StudioBlockKind.SceneBg or StudioBlockKind.Audio or StudioBlockKind.SpineCue)
						b++;

					string dId = $"fn_{seqId++}";
					var (dTitle, dSub, dSpks) = SummarizeBlockRange(doc.Blocks, runStart, b, "剧情演出");
					laneNodes.Add((new StudioMapNode(dId, dTitle, "dialogue", dSub, 0f, 0f, doc.FilePath, runStart, dSpks, 0, b - runStart), stepCol, 0));
					foreach (string f in frontier)
						edges.Add(new StudioMapEdge(f, dId, "", "main"));
					frontier = [dId];
					stepCol++;
					continue;
				}

				// D. Duel Trigger
				if (blk.Kind == StudioBlockKind.DuelTrigger)
				{
					string dlId = $"fn_{seqId++}";
					laneNodes.Add((new StudioMapNode(
						dlId, $"⚔ 立体决斗 · {blk.Param1}", "duel",
						string.IsNullOrWhiteSpace(blk.Param2) ? "决斗触发" : blk.Param2,
						0f, 0f, doc.FilePath, b, [], 0, 1), stepCol, 0));
					foreach (string f in frontier)
						edges.Add(new StudioMapEdge(f, dlId, "决斗", "duel"));
					frontier = [dlId];
					stepCol++;
					b++;
					continue;
				}

				// E. Standalone Variable Mutation (@DO / @SET)
				if (blk.Kind == StudioBlockKind.Variable)
				{
					string vId = $"fn_{seqId++}";
					laneNodes.Add((new StudioMapNode(
						vId, $"变量 · {blk.Param1}", "variable",
						$"{blk.Param1} {blk.Param2} {blk.Param3}",
						0f, 0f, doc.FilePath, b, [], 0, 1), stepCol, 0));
					foreach (string f in frontier)
						edges.Add(new StudioMapEdge(f, vId, "变更", "main"));
					frontier = [vId];
					stepCol++;
					b++;
					continue;
				}

				// F. Flow Control (@RETURN / @GOTO / @CALL)
				if (blk.Kind == StudioBlockKind.FlowControl)
				{
					string endId = $"fn_{seqId++}";
					bool isJump = !string.Equals(blk.Param1, "RETURN", StringComparison.OrdinalIgnoreCase);
					laneNodes.Add((new StudioMapNode(
						endId,
						isJump ? $"↗ {blk.Param1} {blk.Text}" : "⏹ 剧情结束",
						"ending",
						isJump ? "流程跳转" : $"@RETURN {blk.Text}",
						0f, 0f, doc.FilePath, b, [], 0, 1), stepCol, 0));
					foreach (string f in frontier)
						edges.Add(new StudioMapEdge(f, endId, isJump ? "跳转" : "", isJump ? "jump" : "main"));
					frontier = [endId];
					stepCol++;
					b++;
					continue;
				}

				b++;
			}

			// Materialize lane coordinates cleanly (Horizontal L->R or Vertical T->B)
			foreach (var (node, col, subRow) in laneNodes)
			{
				float x = horizontalLayout
					? 44f + col * colPitchH
					: laneCursor + subRow * colPitchV;
				float y = horizontalLayout
					? laneCursor + subRow * rowPitchH
					: 44f + col * rowPitchV;
				nodes.Add(node with { X = x, Y = y });
			}

			laneCursor += horizontalLayout
				? Math.Max(1, maxSubRows) * rowPitchH + laneGapH
				: Math.Max(1, maxSubRows) * colPitchV + laneGapV;
		}

		return new StudioNarrativeMap(nodes, edges, branches);
	}

	public static StudioNarrativeMap BuildNarrativeMap(IReadOnlyList<StudioScriptDocument> docs, bool horizontalLayout = true)
	{
		var nodes = new List<StudioMapNode>();
		var edges = new List<StudioMapEdge>();
		var branches = new List<StudioBranchIndexItem>();

		float docOffset = 46f;
		string? prevChapterId = null;

		for (int i = 0; i < docs.Count; i++)
		{
			var doc = docs[i];
			string chId = $"ch_{i}";
			float baseX = horizontalLayout ? 46f : docOffset;
			float baseY = horizontalLayout ? docOffset : 46f;

			nodes.Add(new StudioMapNode(
				Id: chId,
				Title: doc.Title,
				Kind: "chapter",
				Subtitle: $"{doc.RelativePath} · {doc.Blocks.Count} 块",
				X: baseX,
				Y: baseY,
				ScriptPath: doc.FilePath,
				BlockIndex: 0,
				Speakers: doc.Speakers,
				BranchCount: doc.BranchCount,
				BlockCount: doc.Blocks.Count));

			if (prevChapterId is not null)
				edges.Add(new StudioMapEdge(prevChapterId, chId, "下一章", "main"));
			prevChapterId = chId;

			int col = 1;
			int maxBranchRows = 1;
			string currentParent = chId;
			string currentEventTitle = doc.Title;

			int bIdx = 0;
			while (bIdx < doc.Blocks.Count)
			{
				var blk = doc.Blocks[bIdx];
				if (blk.Kind == StudioBlockKind.EventHeader && string.Equals(blk.Param1, "EVENT", StringComparison.OrdinalIgnoreCase))
				{
					currentEventTitle = blk.Title;
					string evId = $"ev_{i}_{bIdx}";
					float ex = horizontalLayout ? 46f + col * 244f : docOffset;
					float ey = horizontalLayout ? docOffset : 46f + col * 116f;
					nodes.Add(new StudioMapNode(evId, blk.Title, "event", "事件入口 @EVENT", ex, ey, doc.FilePath, bIdx, [], 0, 1));
					edges.Add(new StudioMapEdge(currentParent, evId, "", "main"));
					currentParent = evId;
					col++;
					bIdx++;
					continue;
				}

				if (blk.Kind == StudioBlockKind.Choice)
				{
					var opts = CollectEraChoiceGroup(doc.Blocks, bIdx);
					if (opts.Count > 0)
					{
						string prompt = string.Equals(blk.Param2, "era", StringComparison.OrdinalIgnoreCase)
							? $"{currentEventTitle} 交互分支"
							: (string.IsNullOrWhiteSpace(blk.Text) ? "分支选项" : blk.Text);
						branches.Add(new StudioBranchIndexItem(currentEventTitle, doc.FilePath, bIdx, prompt, opts.Select(static o => o.Label).ToList()));

						string brId = $"br_{i}_{bIdx}";
						float bx = horizontalLayout ? 46f + col * 244f : docOffset;
						float by = horizontalLayout ? docOffset : 46f + col * 116f;
						nodes.Add(new StudioMapNode(brId, prompt, "branch", $"{opts.Count} 个选项", bx, by, doc.FilePath, bIdx, [], opts.Count, opts.Count));
						edges.Add(new StudioMapEdge(currentParent, brId, "分支", "branch"));

						int showOpts = Math.Min(opts.Count, 3);
						maxBranchRows = Math.Max(maxBranchRows, showOpts);
						for (int o = 0; o < showOpts; o++)
						{
							string optId = $"opt_{i}_{bIdx}_{o}";
							float ox = horizontalLayout ? 46f + (col + 1) * 244f : docOffset + o * 220f;
							float oy = horizontalLayout ? docOffset + o * 98f : 46f + (col + 1) * 116f;
							nodes.Add(new StudioMapNode(optId, opts[o].Label, "ending", $"选项 {(char)('A' + o)}", ox, oy, doc.FilePath, opts[o].ChoiceBlockIndex, [], 0, 1));
							edges.Add(new StudioMapEdge(brId, optId, $"{(char)('A' + o)}", "branch"));
						}
						col += 2;
						bIdx = Math.Max(bIdx + 1, opts[^1].NextSiblingOrEndBlockIndex);
						continue;
					}
				}

				if (blk.Kind == StudioBlockKind.DuelTrigger)
				{
					string dId = $"duel_{i}_{bIdx}";
					float dx = horizontalLayout ? 46f + col * 244f : docOffset;
					float dy = horizontalLayout ? docOffset : 46f + col * 116f;
					nodes.Add(new StudioMapNode(dId, $"⚔ 决斗 · {blk.Param1}", "duel", string.IsNullOrWhiteSpace(blk.Param2) ? "立体决斗" : blk.Param2, dx, dy, doc.FilePath, bIdx, [], 0, 1));
					edges.Add(new StudioMapEdge(currentParent, dId, "触发决斗", "duel"));
					currentParent = dId;
					col++;
				}

				bIdx++;
			}

			docOffset += horizontalLayout
				? Math.Max(1, maxBranchRows) * 98f + 56f
				: Math.Max(1, maxBranchRows) * 220f + 56f;
		}

		return new StudioNarrativeMap(nodes, edges, branches);
	}

	private static (string Title, string Subtitle, List<string> Speakers) SummarizeBlockRange(
		IReadOnlyList<StudioScriptBlock> blocks, int start, int end, string fallbackTitle)
	{
		var speakers = new List<string>();
		int dlgCount = 0;
		string firstSnippet = "";
		string varDelta = "";

		for (int i = start; i < end && i < blocks.Count; i++)
		{
			var b = blocks[i];
			if (b.Kind == StudioBlockKind.Dialogue)
			{
				dlgCount++;
				if (!string.IsNullOrWhiteSpace(b.Speaker) && !speakers.Contains(b.Speaker, StringComparer.OrdinalIgnoreCase))
					speakers.Add(b.Speaker);
				if (string.IsNullOrEmpty(firstSnippet) && !string.IsNullOrWhiteSpace(b.Text))
					firstSnippet = b.Text;
			}
			else if (b.Kind == StudioBlockKind.Variable && string.IsNullOrEmpty(varDelta))
			{
				varDelta = $"{b.Param1} {b.Param2} {b.Param3}";
			}
			else if (b.Kind == StudioBlockKind.SceneBg && string.IsNullOrEmpty(firstSnippet))
			{
				firstSnippet = $"场景：{b.Param1}";
			}
		}

		string title = speakers.Count > 0
			? $"💬 {string.Join(" · ", speakers.Take(2))} ({dlgCount} 句)"
			: (!string.IsNullOrEmpty(varDelta) ? $"⚙ {varDelta}" : fallbackTitle);
		string sub = !string.IsNullOrEmpty(firstSnippet)
			? (string.IsNullOrEmpty(varDelta) ? firstSnippet : $"{varDelta} · {firstSnippet}")
			: (!string.IsNullOrEmpty(varDelta) ? varDelta : $"{Math.Max(1, end - start)} 条指令");

		return (title, sub, speakers);
	}

	private static int CountIndentWidth(string? indent)
	{
		if (string.IsNullOrEmpty(indent)) return 0;
		int w = 0;
		foreach (char ch in indent)
			w += ch == '\t' ? 4 : 1;
		return w;
	}

	public static List<StudioVariableEntry> BuildVariableCatalog(
		IReadOnlyList<StudioScriptDocument> docs,
		IReadOnlyList<ErcCharacterRecord> characters)
	{
		var list = new List<StudioVariableEntry>
		{
			new("player.name", "玩家名称", "文本", "系统变量", "当前存档", EraGenderRules.DefaultPlayerName, 1),
			new("player.gender", "玩家性别", "文本", "系统变量", "当前存档", "male (四性别体系)", 1),
			new("duel.turn", "当前决斗回合", "数值", "系统变量", "实时状态", "1", 0),
			new("duel.self_lp", "我方生命值 (LP)", "数值", "系统变量", "实时状态", "8000", 0),
			new("duel.opp_lp", "敌方生命值 (LP)", "数值", "系统变量", "实时状态", "8000", 0),
			new("duel.phase", "当前决斗阶段", "文本", "系统变量", "实时状态", "Main1", 0),
			new("current_locale", "当前语言 (I18N)", "文本", "系统变量", "跨存档", "zh-CN", 1),
			new("chara.favor", $"角色好感度 ({characters.Count} 名角色)", "数值", "角色变量", "当前存档", "各角色不同", characters.Count),
			new("chara.stamina", $"角色体力池 ({characters.Count} 名角色)", "数值", "角色变量", "当前存档", "1200", characters.Count),
			new("chara.energy", $"角色精力池 ({characters.Count} 名角色)", "数值", "角色变量", "当前存档", "1000", characters.Count),
		};

		var customVars = new Dictionary<string, (string DefVal, int Count)>(StringComparer.OrdinalIgnoreCase);
		foreach (var doc in docs)
		{
			foreach (var b in doc.Blocks)
			{
				if (b.Kind == StudioBlockKind.Variable && !string.IsNullOrWhiteSpace(b.Param1))
				{
					if (customVars.TryGetValue(b.Param1, out var cur))
						customVars[b.Param1] = (cur.DefVal, cur.Count + 1);
					else
						customVars[b.Param1] = (string.IsNullOrWhiteSpace(b.Param3) ? "0" : b.Param3, 1);
				}
			}
		}

		foreach (var kv in customVars.OrderBy(static p => p.Key, StringComparer.OrdinalIgnoreCase))
		{
			bool isNum = double.TryParse(kv.Value.DefVal, out _);
			list.Add(new StudioVariableEntry(
				kv.Key, kv.Key, isNum ? "数值" : "文本", "项目变量", "当前存档", kv.Value.DefVal, kv.Value.Count));
		}

		return list;
	}

	// =========================================================================
	// 3. Asset Overview & Reference Audit (LetsGal Screenshot #4)
	// =========================================================================

	public static StudioAssetReport ScanProjectAssets(
		string rootDir,
		IReadOnlyList<StudioScriptDocument> docs,
		IReadOnlyList<ErcCharacterRecord> characters)
	{
		var items = new List<StudioAssetItem>();
		var catStats = new Dictionary<string, (int Count, long Bytes)>(StringComparer.OrdinalIgnoreCase);

		if (string.IsNullOrWhiteSpace(rootDir) || !Directory.Exists(rootDir))
			return new StudioAssetReport(0, 0, 0, 0, catStats, [], []);

		// Collect text corpus for fast reference auditing
		var refCorpus = new StringBuilder();
		foreach (var d in docs)
			refCorpus.AppendLine(d.RawSource);
		foreach (var c in characters)
		{
			refCorpus.AppendLine(c.Key);
			refCorpus.AppendLine(c.AvatarPath);
			refCorpus.AppendLine(c.PortraitPath);
			foreach (string ep in c.ExpressionPortraits.Values)
				refCorpus.AppendLine(ep);
			if (c.PrimaryCardCode > 0) refCorpus.AppendLine(c.PrimaryCardCode.ToString());
		}
		string corpus = refCorpus.ToString();

		string fullRoot = Path.GetFullPath(rootDir);
		string[] scanSubDirs = ["scripts", "data", "localization", "package", "assets", "mods", "content"];

		foreach (string sub in scanSubDirs)
		{
			string dir = Path.Combine(fullRoot, sub);
			if (!Directory.Exists(dir))
				continue;

			try
			{
				foreach (string file in Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories))
				{
					var fi = new FileInfo(file);
					string ext = fi.Extension.ToLowerInvariant();
					if (ext is ".import" or ".uid" or ".tmp")
						continue;

					string rel = Path.GetRelativePath(fullRoot, fi.FullName).Replace('\\', '/');
					string cat = ClassifyAssetExtension(ext, rel);
					int refCount = EstimateRefCount(cat, fi.Name, Path.GetFileNameWithoutExtension(fi.Name), rel, corpus);

					items.Add(new StudioAssetItem(rel, fi.FullName, fi.Name, cat, fi.Length, refCount));

					if (catStats.TryGetValue(cat, out var prev))
						catStats[cat] = (prev.Count + 1, prev.Bytes + fi.Length);
					else
						catStats[cat] = (1, fi.Length);
				}
			}
			catch
			{
			}
		}

		long totalBytes = items.Sum(static x => x.SizeBytes);
		int referenced = items.Count(static x => x.ReferenceCount > 0);
		int orphan = items.Count - referenced;
		var top5 = items.OrderByDescending(static x => x.SizeBytes).Take(5).ToList();

		return new StudioAssetReport(totalBytes, items.Count, referenced, orphan, catStats, top5, items);
	}

	public static string FormatBytes(long bytes)
	{
		if (bytes >= 1024L * 1024L) return $"{bytes / (1024.0 * 1024.0):0.1} MB";
		if (bytes >= 1024L) return $"{bytes / 1024.0:0.1} KB";
		return $"{bytes} B";
	}

	private static string ClassifyAssetExtension(string ext, string relPath) => ext switch
	{
		".erc" => "character",
		".erk" or ".ers" => "script",
		".atlas" or ".skel" => "spine",
		".png" or ".webp" or ".jpg" or ".jpeg" => relPath.Contains("/spine/", StringComparison.OrdinalIgnoreCase) ? "spine" : "image",
		".ogg" or ".wav" or ".mp3" => "audio",
		".po" or ".csv" or ".tsv" or ".zip" => "localization",
		".pck" => "package",
		".json" => relPath.Contains("/spine/", StringComparison.OrdinalIgnoreCase) ? "spine" : "other",
		_ => "other",
	};

	private static int EstimateRefCount(string category, string fileName, string stem, string relPath, string corpus)
	{
		// Characters, scripts, manifests & localization are first-class entry files
		if (category is "character" or "script" or "localization" or "package")
			return 1;
		if (fileName.Equals("mod.json", StringComparison.OrdinalIgnoreCase) ||
			fileName.Equals("egopro.project.json", StringComparison.OrdinalIgnoreCase) ||
			fileName.Equals("mod_load_order.json", StringComparison.OrdinalIgnoreCase))
			return 1;

		if (corpus.Contains(relPath, StringComparison.OrdinalIgnoreCase) ||
			corpus.Contains(fileName, StringComparison.OrdinalIgnoreCase) ||
			(!string.IsNullOrWhiteSpace(stem) && stem.Length >= 3 && corpus.Contains(stem, StringComparison.OrdinalIgnoreCase)))
			return 1;

		return 0;
	}

	private static Dictionary<string, string> ParseNamedStringArgs(string raw)
	{
		var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (Match m in RxNamedStringArg().Matches(raw))
			dict[m.Groups[1].Value] = m.Groups[2].Value.Replace("\\\"", "\"", StringComparison.Ordinal);
		return dict;
	}

	private static Dictionary<string, string> ParseKvAttrs(string raw)
	{
		var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		foreach (Match m in RxKvAttr().Matches(raw))
			dict[m.Groups[1].Value] = m.Groups[2].Value.Replace("\\\"", "\"", StringComparison.Ordinal);
		return dict;
	}

	private static string[] SplitCsvLite(string raw)
	{
		var list = new List<string>();
		var cur = new StringBuilder();
		bool inQuote = false;
		for (int i = 0; i < raw.Length; i++)
		{
			char ch = raw[i];
			if (ch == '"') { inQuote = !inQuote; continue; }
			if (ch == ',' && !inQuote) { list.Add(cur.ToString().Trim()); cur.Clear(); continue; }
			cur.Append(ch);
		}
		if (cur.Length > 0) list.Add(cur.ToString().Trim());
		return [.. list];
	}

	private static bool StartsWithDirective(string line, string directive)
	{
		if (!line.StartsWith(directive, StringComparison.OrdinalIgnoreCase))
			return false;
		return line.Length == directive.Length || char.IsWhiteSpace(line[directive.Length]);
	}

	private static string Escape(string? s)
		=> (s ?? "").Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
}
