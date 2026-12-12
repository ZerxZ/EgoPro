using System.Globalization;
using System.Text;
using EgoPro.Backend.Content;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class DeckWorkspaceService
{
	public static (YdkDeckData Deck, DeckExtendedMetadata Metadata) ParseExtendedYdk(string content, string name = "")
	{
		YdkDeckData core = YdkSerializer.Parse(content ?? "", name);
		var pickups = new List<int>(3);
		int caseId = 0, protectorId = 0, fieldId = 0, graveId = 0, standId = 0, mateId = 0;

		string activeMetaSection = "";
		using StringReader reader = new(content ?? "");
		while (reader.ReadLine() is { } rawLine)
		{
			string line = rawLine.Trim();
			if (line.Length == 0) continue;
			if (line.Equals("#pickup", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "pickup"; continue; }
			if (line.Equals("#case", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "case"; continue; }
			if (line.Equals("#protector", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "protector"; continue; }
			if (line.Equals("#field", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "field"; continue; }
			if (line.Equals("#grave", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "grave"; continue; }
			if (line.Equals("#stand", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "stand"; continue; }
			if (line.Equals("#mate", StringComparison.OrdinalIgnoreCase)) { activeMetaSection = "mate"; continue; }
			if (line.Equals("#main", StringComparison.OrdinalIgnoreCase) ||
				line.Equals("#extra", StringComparison.OrdinalIgnoreCase) ||
				line.Equals("!side", StringComparison.OrdinalIgnoreCase))
			{
				activeMetaSection = "";
				continue;
			}

			if (activeMetaSection.Length > 0 && line.StartsWith('#') && !line.StartsWith("##", StringComparison.Ordinal))
			{
				if (int.TryParse(line[1..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int val) && val > 0)
				{
					switch (activeMetaSection)
					{
						case "pickup" when pickups.Count < 3: pickups.Add(val); break;
						case "case": caseId = val; break;
						case "protector": protectorId = val; break;
						case "field": fieldId = val; break;
						case "grave": graveId = val; break;
						case "stand": standId = val; break;
						case "mate": mateId = val; break;
					}
				}
			}
		}

		var meta = new DeckExtendedMetadata
		{
			PickupCodes = pickups.ToArray(),
			CaseId = caseId,
			ProtectorId = protectorId,
			FieldId = fieldId,
			GraveId = graveId,
			StandId = standId,
			MateId = mateId,
		};
		return (core, meta);
	}

	public static string SerializeExtendedYdk(YdkDeckData data, DeckExtendedMetadata? metadata = null)
	{
		var sb = new StringBuilder(512);
		sb.AppendLine("#created by EgoPro");
		sb.AppendLine("#main");
		for (int i = 0; i < data.Main.Count; i++)
			sb.AppendLine(data.Main[i].ToString(CultureInfo.InvariantCulture));
		sb.AppendLine("#extra");
		for (int i = 0; i < data.Extra.Count; i++)
			sb.AppendLine(data.Extra[i].ToString(CultureInfo.InvariantCulture));
		sb.AppendLine("!side");
		for (int i = 0; i < data.Side.Count; i++)
			sb.AppendLine(data.Side[i].ToString(CultureInfo.InvariantCulture));

		if (metadata is not null)
		{
			if (metadata.PickupCodes.Length > 0)
			{
				sb.AppendLine("#pickup");
				foreach (int p in metadata.PickupCodes.Take(3))
					if (p > 0) sb.Append('#').AppendLine(p.ToString(CultureInfo.InvariantCulture));
			}
			if (metadata.CaseId > 0) sb.AppendLine("#case").Append('#').AppendLine(metadata.CaseId.ToString(CultureInfo.InvariantCulture));
			if (metadata.ProtectorId > 0) sb.AppendLine("#protector").Append('#').AppendLine(metadata.ProtectorId.ToString(CultureInfo.InvariantCulture));
			if (metadata.FieldId > 0) sb.AppendLine("#field").Append('#').AppendLine(metadata.FieldId.ToString(CultureInfo.InvariantCulture));
			if (metadata.GraveId > 0) sb.AppendLine("#grave").Append('#').AppendLine(metadata.GraveId.ToString(CultureInfo.InvariantCulture));
			if (metadata.StandId > 0) sb.AppendLine("#stand").Append('#').AppendLine(metadata.StandId.ToString(CultureInfo.InvariantCulture));
			if (metadata.MateId > 0) sb.AppendLine("#mate").Append('#').AppendLine(metadata.MateId.ToString(CultureInfo.InvariantCulture));
		}

		return sb.ToString();
	}

	/// <summary>按格式解析卡组，失败时使用当前项目的本地化文案。</summary>
	public static bool TryParseAnyDeckText(
		string? rawText,
		string name,
		out YdkDeckData? deck,
		out DeckExtendedMetadata? metadata,
		out string? error,
		EraGameContentSnapshot? text = null)
	{
		deck = null;
		metadata = null;
		error = null;

		EraGameContentSnapshot content = text ?? EraGameContentRegistry.GetOrLoadDefault();
		if (string.IsNullOrWhiteSpace(rawText))
		{
			error = content.UiText("deck.workspace.import.empty");
			return false;
		}

		string trimmed = rawText.Trim();

		// 1. 尝试提取 ydke:// 链接（支持整段含前后杂文）
		int ydkeIdx = trimmed.IndexOf(DeckCodecs.YdkePrefix, StringComparison.OrdinalIgnoreCase);
		if (ydkeIdx >= 0)
		{
			string candidate = trimmed[ydkeIdx..].Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)[0];
			if (DeckCodecs.TryDecodeYdke(candidate, out YdkDeckData? decoded, out _, name) && decoded is not null)
			{
				deck = decoded;
				metadata = new DeckExtendedMetadata();
				return true;
			}
			error = content.UiText("deck.workspace.import.ydke_invalid");
			return false;
		}

		// 2. 尝试标准 .ydk 文本（含 #main / #extra / !side 或纯卡密行）
		if (trimmed.Contains("#main", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Contains("#extra", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Contains("!side", StringComparison.OrdinalIgnoreCase) ||
			trimmed.Contains('\n'))
		{
			(YdkDeckData parsed, DeckExtendedMetadata meta) = ParseExtendedYdk(trimmed, name);
			if (parsed.Main.Count + parsed.Extra.Count + parsed.Side.Count > 0)
			{
				deck = parsed;
				metadata = meta;
				return true;
			}
		}

		// 3. 尝试 Omega 分享码
		if (DeckCodecs.TryDecodeOmega(trimmed, cardRepository: null, out YdkDeckData? omegaDeck, out _, name) && omegaDeck is not null &&
			omegaDeck.Main.Count + omegaDeck.Extra.Count + omegaDeck.Side.Count > 0)
		{
			deck = omegaDeck;
			metadata = new DeckExtendedMetadata();
			return true;
		}

		error = content.UiText("deck.workspace.import.unrecognized");
		return false;
	}

	private static (int Main, int Extra, int Side, int[] Pickups) QuickInspectYdkFile(string path)
	{
		try
		{
			string content = File.ReadAllText(path, Encoding.UTF8);
			(YdkDeckData ydk, DeckExtendedMetadata meta) = ParseExtendedYdk(content);
			int[] pickups = meta.PickupCodes.Length > 0 ? meta.PickupCodes : PickFallbackCoverCodes(ydk);
			return (ydk.Main.Count, ydk.Extra.Count, ydk.Side.Count, pickups);
		}
		catch
		{
			return (0, 0, 0, []);
		}
	}

	public static (int Main, int Extra, int Side, int[] Pickups) QuickInspectDeckOption(DeckOptionInfo opt, ExternalDataMount mount, bool forBot)
	{
		if (!string.IsNullOrWhiteSpace(opt.FilePath) && File.Exists(opt.FilePath))
			return QuickInspectYdkFile(opt.FilePath);

		try
		{
			YdkDeckData deck = mount.LoadDeckData(opt.Id, forBot);
			return (deck.Main.Count, deck.Extra.Count, deck.Side.Count, PickFallbackCoverCodes(deck));
		}
		catch
		{
			return (0, 0, 0, []);
		}
	}

	private static int[] PickFallbackCoverCodes(YdkDeckData ydk)
	{
		var picked = new List<int>(3);
		// Prefer Extra Deck boss monsters first, then Main Deck ace cards
		for (int i = 0; i < ydk.Extra.Count && picked.Count < 3; i++)
		{
			int c = ydk.Extra[i];
			if (c > 0 && !picked.Contains(c))
				picked.Add(c);
		}
		for (int i = 0; i < ydk.Main.Count && picked.Count < 3; i++)
		{
			int c = ydk.Main[i];
			if (c > 0 && !picked.Contains(c))
				picked.Add(c);
		}
		return [.. picked];
	}
}
