using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	// -------------------------------------------------------------------------
	// Feed Helpers, Initialization & Serialization
	// -------------------------------------------------------------------------

	private void AppendNpcSpeechEntry(RpgNpcState npc, string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "npc_speech",
		Timestamp = FormatClock(),
		SpeakerId = npc.Id,
		SpeakerName = CharacterName(npc),
		AvatarKey = npc.AvatarKey,
		AccentHex = npc.AccentHex,
		Favorability = npc.Favorability,
		MoodGlyph = npc.Mood >= 75f ? "☀" : (npc.Mood >= 45f ? "☁" : "💧"),
		Text = text,
	});

	private void AppendPlayerSpeechEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "player_speech",
		Timestamp = FormatClock(),
		SpeakerId = "player",
		SpeakerName = CurrentPlayerProfile.Name,
		AvatarKey = "player",
		AccentHex = "#FBBF24",
		MoodGlyph = "☀",
		Text = text,
	});

	private void AppendNarrationEntry(string text, string highlightQuote = "") => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "narration",
		Timestamp = FormatClock(),
		Text = text,
		HighlightQuote = highlightQuote,
	});

	private void AppendThoughtEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "thought",
		Timestamp = FormatClock(),
		TagLabel = _worldContent.UiText("world.session.thought"),
		Text = text,
	});

	private void AppendIncidentEntry(string title, string text, string accentHex) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "incident",
		Timestamp = FormatClock(),
		TagLabel = title,
		AccentHex = accentHex,
		Text = text,
	});

	private void AppendSystemEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "system",
		Timestamp = FormatClock(),
		Text = text,
	});

	private void AppendDividerEntry(string text) => AddFeedEntry(new RpgFeedEntry
	{
		Kind = "divider",
		Timestamp = FormatClock(),
		Text = text,
	});

	private void AddFeedEntry(RpgFeedEntry entry)
	{
		_feedSeq++;
		entry.Seq = _feedSeq;
		_state.RecentFeed.Add(entry);
		while (_state.RecentFeed.Count > MaxFeedEntries)
			_state.RecentFeed.RemoveAt(0);
	}
}
