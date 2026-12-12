using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;
using EgoPro.Backend.World;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	private string DefaultWorldDeck => _worldContent.BotDeckId;
	string IEraWorldScriptHost.DefaultBotDeckId => DefaultWorldDeck;
	string IEraWorldScriptHost.ResolveStoryText(string key) => _worldContent.UiText(key);

	void IEraWorldScriptHost.EmitStorySay(string speakerId, string text)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(speakerId, StringComparison.OrdinalIgnoreCase));
			if (npc is not null)
			{
				AppendNpcSpeechEntry(npc, text);
			}
			else
			{
				AddFeedEntry(new RpgFeedEntry
				{
					Kind = "npc_speech",
					SpeakerId = speakerId,
					SpeakerName = CharacterNameById(speakerId),
					AccentHex = _openWorld.FindCharacter(speakerId)?.AccentHex ?? "#38E1FF",
					Text = text,
				});
			}
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryPlayerSay(string text)
	{
		lock (_sync)
		{
			AppendPlayerSpeechEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryNarration(string text)
	{
		lock (_sync)
		{
			AppendNarrationEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryNarrationQuote(string text, string highlightQuote)
	{
		lock (_sync)
		{
			AppendNarrationEntry(text, highlightQuote);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryThought(string text)
	{
		lock (_sync)
		{
			AppendThoughtEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryIncidentLog(string title, string text, string accentHex)
	{
		lock (_sync)
		{
			AppendIncidentEntry(title, text, string.IsNullOrWhiteSpace(accentHex) ? "#38E1FF" : accentHex);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStorySystemLog(string text)
	{
		lock (_sync)
		{
			AppendSystemEntry(text);
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.EmitStoryToast(string text)
	{
		lock (_sync)
		{
			_lastStatusMessage = text;
			_snapshotRevision++;
		}
	}

	void IEraWorldScriptHost.SetStatusMessage(string statusMessage)
	{
		lock (_sync)
		{
			_lastStatusMessage = statusMessage ?? "";
			_snapshotRevision++;
		}
	}

	bool IEraWorldScriptHost.QueueStoryDuel(string npcId, string deckId, string wagerKind)
	{
		lock (_sync)
		{
			if (PrepareStoryDuel(npcId, deckId, wagerKind) is not { } launch) return false;
			_queuedScriptDuel = launch;
			return true;
		}
	}

	// 剧场等待台词结束后再交付邀约，不与世界指令共用待办。
	internal PendingExplorationDuelLaunch? PrepareStoryDuel(string npcId, string deckId, string wagerKind)
	{
		lock (_sync)
		{
			RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.IsUnlocked && n.Id.Equals(npcId, StringComparison.OrdinalIgnoreCase));
			if (npc is null) return null;
			string botDeck = string.IsNullOrWhiteSpace(deckId) ? npc.PreferredDeckId : deckId;
			return new PendingExplorationDuelLaunch(
				ModeKey: "single_1v1",
				OpponentName: CharacterName(npc),
				BotDeckId: botDeck,
				PartnerName: "",
				PartnerDeckId: "",
				Opp2DeckId: "",
				NpcId: npc.Id,
				PartnerNpcId: "",
				IncidentId: "",
				ShopCustomerId: "",
				WagerKind: string.IsNullOrWhiteSpace(wagerKind) ? "friendly" : wagerKind);
		}
	}

	bool IEraWorldScriptHost.ShowStoryCg(string cgId, string caption)
	{
		EraCgGalleryService? gallery = _cgGallery;
		if (gallery is null || string.IsNullOrWhiteSpace(cgId))
			return false;

		(bool shown, bool newlyUnlocked, EraCgViewEntry? entry) = gallery.ShowEventCg(cgId, caption);
		if (!shown || entry is null)
			return false;

		lock (_sync)
		{
			if (newlyUnlocked)
			{
				AppendSystemEntry(_worldContent.FormatText("world.story.cg_title", ("entryTitle", entry.Title)));
				_lastStatusMessage = _worldContent.FormatText("world.story.cg_caption", ("entryTitle", entry.Title));
			}
			_snapshotRevision++;
		}
		return true;
	}

	void IEraWorldScriptHost.HideStoryCg()
	{
		EraCgGalleryService? gallery = _cgGallery;
		if (gallery is null)
			return;
		if (gallery.HideEventCg())
			Interlocked.Increment(ref _snapshotRevision);
	}

	bool IEraWorldScriptHost.UnlockStoryCg(string cgId)
	{
		EraCgGalleryService? gallery = _cgGallery;
		if (gallery is null || string.IsNullOrWhiteSpace(cgId))
			return false;

		(bool found, bool newlyUnlocked, EraCgViewEntry? entry) = gallery.UnlockCg(cgId);
		if (!found)
			return false;

		if (newlyUnlocked && entry is not null)
		{
			lock (_sync)
			{
				AppendSystemEntry(_worldContent.FormatText("world.story.collect_title", ("entryTitle", entry.Title)));
				_lastStatusMessage = _worldContent.FormatText("world.story.collected", ("entryTitle", entry.Title));
				_snapshotRevision++;
			}
		}
		return true;
	}

	bool IEraWorldScriptHost.HasStoryCg(string cgId) =>
		_cgGallery?.IsUnlocked(cgId) ?? false;
}
