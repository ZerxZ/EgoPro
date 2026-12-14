using YGOProSharp.Abstractions.Ocg.Enums;
using YGOProSharp.Core;
using YGOProSharp.Core.Cards;

namespace EgoPro.Backend;

public sealed partial class DeckEditSession
{
	public DeckBreakdownStats ComputeBreakdown()
	{
		int mMon = 0, mSp = 0, mTr = 0;
		for (int i = 0; i < Main.Count; i++)
		{
			if (!_namedCards.TryGetCard(Main[i], out NamedCard? c)) continue;
			if (c.HasType(CardType.Trap)) mTr++;
			else if (c.HasType(CardType.Spell)) mSp++;
			else mMon++;
		}

		int eFus = 0, eSyn = 0, eXyz = 0, eLnk = 0;
		for (int i = 0; i < Extra.Count; i++)
		{
			if (!_namedCards.TryGetCard(Extra[i], out NamedCard? c)) continue;
			if (c.HasType(CardType.Link)) eLnk++;
			else if (c.HasType(CardType.Xyz)) eXyz++;
			else if (c.HasType(CardType.Synchro)) eSyn++;
			else if (c.HasType(CardType.Fusion)) eFus++;
		}

		int sMon = 0, sSp = 0, sTr = 0;
		for (int i = 0; i < Side.Count; i++)
		{
			if (!_namedCards.TryGetCard(Side[i], out NamedCard? c)) continue;
			if (c.HasType(CardType.Trap)) sTr++;
			else if (c.HasType(CardType.Spell)) sSp++;
			else sMon++;
		}

		return new DeckBreakdownStats(
			Main.Count, mMon, mSp, mTr,
			Extra.Count, eFus, eSyn, eXyz, eLnk,
			Side.Count, sMon, sSp, sTr);
	}

	public DeckValidationSummary Validate()
	{
		var opts = new DeckValidationOptions
		{
			Sizes = DeckSizeLimits.Standard,
			AllowedScope = DeckAllowedScope.Any,
			CheckContent = true,
		};
		DeckValidationResult res = DeckValidator.Validate(ToYdkDeckData(), _cardRepo, ActiveBanlist, opts);
		if (res.IsValid)
			return new DeckValidationSummary(true, res.Errors, []);

		var msgs = new List<string>(res.Errors.Count);
		foreach (DeckValidationError err in res.Errors)
		{
			string cardName = err.CardId > 0 && _namedCards.TryGetCard(err.CardId, out NamedCard? c)
				? c.Name
				: (err.CardId > 0 ? $"#{err.CardId}" : "");

			string msg = err.Kind switch
			{
				DeckErrorKind.MainCount => Content.FormatText("deck.workspace.validation.main", ("min", err.Minimum), ("max", err.Maximum), ("current", err.Current)),
				DeckErrorKind.ExtraCount => Content.FormatText("deck.workspace.validation.extra", ("max", err.Maximum), ("current", err.Current)),
				DeckErrorKind.SideCount => Content.FormatText("deck.workspace.validation.side", ("max", err.Maximum), ("current", err.Current)),
				DeckErrorKind.BanlistLimit => Content.FormatText("deck.workspace.validation.banlist", ("name", cardName), ("current", err.Current), ("max", err.Maximum)),
				DeckErrorKind.CardCount => Content.FormatText("deck.workspace.validation.copies", ("name", cardName), ("current", err.Current), ("max", err.Maximum)),
				DeckErrorKind.UnknownCard => Content.FormatText("deck.workspace.validation.unknown_card", ("id", err.CardId)),
				DeckErrorKind.ForbiddenType => Content.FormatText("deck.workspace.validation.forbidden_type", ("name", cardName)),
				_ => Content.FormatText("deck.workspace.validation.invalid", ("kind", err.Kind)),
			};
			if (!msgs.Contains(msg))
				msgs.Add(msg);
		}
		return new DeckValidationSummary(false, res.Errors, msgs);
	}
}
