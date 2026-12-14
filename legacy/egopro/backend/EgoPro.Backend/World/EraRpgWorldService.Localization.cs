using EgoPro.Backend.Content;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	// 只重建展示用的名称和地图索引。姓名、日志与其他存档字段继续保留原始值。
	public void RefreshLocalizedContent()
	{
		lock (_sync)
		{
			SyncDynamicWorldTablesLocked();
			_snapshotRevision++;
		}
	}

	private string CharacterName(RpgNpcState npc)
	{
		EraCharaDef? source = _openWorld.FindCharacter(npc.Id);
		return source is not null && source.Name == npc.Name
			? _worldContent.UiText($"chara.{source.Id}.name", source.Name)
			: npc.Name;
	}

	private string CharacterTitle(RpgNpcState npc) =>
		_worldContent.UiText($"chara.{npc.Id}.title", string.IsNullOrWhiteSpace(npc.Title)
			? _worldContent.UiText("world.profile.generic_title") : npc.Title);

	private string CharacterShortName(RpgNpcState npc) =>
		_openWorld.FindCharacter(npc.Id)?.Name == npc.Name
			? _worldContent.UiText($"chara.{npc.Id}.short_name", CharacterName(npc).Split('·')[^1].Trim())
			: npc.Name.Split('·')[^1].Trim();

	private string CharacterNameById(string id, bool shortName = false)
	{
		RpgNpcState? npc = _state.Npcs.FirstOrDefault(n => n.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
		if (npc is not null)
			return shortName ? CharacterShortName(npc) : CharacterName(npc);
		EraCharaDef? source = _openWorld.FindCharacter(id);
		return source is null ? id : shortName
			? _worldContent.UiText($"chara.{id}.short_name", source.ShortName)
			: _worldContent.UiText($"chara.{id}.name", source.Name);
	}

	private string CityName(EraCityDef? city) => city is null
		? _worldContent.UiText("world.profile.city")
		: _worldContent.UiText($"city.{city.CityId}.name", city.Name);
}
