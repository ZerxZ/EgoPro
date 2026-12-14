using EgoPro.Backend.Content;
using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	// -------------------------------------------------------------------------
	// Time Clock & Autonomous Room-Level NPC Daily Routines
	// -------------------------------------------------------------------------

	// 日界和就寝共用一条结算路径。先用昨日营业额算分红，再补货、更新供货与热度和清零日营业额。
	private (int Packs, int StaffCoins, int StaffCount, string StaffSummary) SettleNewDay()
	{
		_state.Day++;
		SettleProperties();
		var restock = _cardShop.RestockAllBoxes(isDailyAutoRestock: true);
		int packs = restock.GetValueOrDefault("restocked_packs") is int count ? count : 0;
		var favor = _state.Npcs.Where(n => n.AssignedToShop).ToDictionary(n => n.Id, n => n.Favorability);
		var income = _cardShop.ApplyDailyStaffPassiveRevenue(favor);
		_state.WeatherIndex = _rng.Next(s_weathers.Length);
		return (packs, income.CoinsEarned, income.StaffCount, income.Summary);
	}

	private void AdvanceTimeInternal(int minutes)
	{
		if (minutes <= 0)
			return;

		const int dayMinutes = 24 * 60;
		// 每次脚本调用最多推进 31 天，避免恶意输入触发无界的结算循环。
		minutes = Math.Min(minutes, dayMinutes * 31);
		int remaining = minutes;
		_state.MinuteOfDay = Math.Clamp(_state.MinuteOfDay, 0, dayMinutes - 1);
		float simulationRate = _cardShop.WorldSecondsPerMinute;
		while (remaining >= dayMinutes - _state.MinuteOfDay)
		{
			int beforeMidnight = dayMinutes - _state.MinuteOfDay;
			_cardShop.TickWorld(beforeMidnight * simulationRate);
			remaining -= beforeMidnight;
			_state.MinuteOfDay = 0;
			var settlement = SettleNewDay();
			AppendSystemEntry(_worldContent.FormatText("world.clock.midnight", ("day", _state.Day), ("getWeekdayLabel", GetWeekdayLabel()), ("getWeatherLabel", GetWeatherLabel())));
			if (settlement.StaffSummary.Length > 0) AppendSystemEntry(settlement.StaffSummary);
		}
		_state.MinuteOfDay += remaining;
		OnWorldClockChanged?.Invoke(_state.Day, GetFieldTimeSlot());

		float simSeconds = minutes * simulationRate;
		_cardShop.TickWorld(remaining * simulationRate);
		string activeDist = GetCurrentRoomInternal().DistrictId;
		if (_storyteller.Tick(simSeconds, activeDist))
		{
			var stSnap = _storyteller.GetSnapshot();
			if (stSnap.TryGetValue("incidents", out var listObj) && listObj is List<object?> list && list.Count > 0)
			{
				if (list[^1] is IReadOnlyDictionary<string, object?> latest)
				{
					string incRoom = ResolveRoomForIncident(latest);
					string rName = _roomsById.TryGetValue(incRoom, out var rd) ? rd.Name : _worldContent.UiText("world.clock.district");
					AppendIncidentEntry(
						_worldContent.FormatText("world.clock.bulletin", ("title", latest["title"])),
						_worldContent.FormatText("world.clock.location", ("room", rName)),
						latest["accent_hex"]?.ToString() ?? "#38E1FF");
				}
			}
		}

		TickNpcRoomRoutines(minutes, emitPlayerRoomLogs: true);
	}

	private string FormatClock()
	{
		int h = (_state.MinuteOfDay / 60) % 24;
		int m = _state.MinuteOfDay % 60;
		return $"{h:D2}:{m:D2}";
	}

	// 星域按日历日内单调推进的四个时段同步。显示文本不参与结算。
	private string GetFieldTimeSlot() => FieldPeriod().Name;

	private (string Name, int End) FieldPeriod() => (_state.MinuteOfDay / 60) switch
	{
		< 12 => ("morning", 12 * 60),
		< 18 => ("noon", 18 * 60),
		< 21 => ("dusk", 21 * 60),
		_ => ("night", 24 * 60),
	};

	private string GetTimeSlotLabel()
	{
		int h = (_state.MinuteOfDay / 60) % 24;
		return h switch
		{
			< 6 => _worldContent.UiText("world.clock.late"),
			< 9 => _worldContent.UiText("world.clock.dawn"),
			< 12 => _worldContent.UiText("world.clock.morning_time"),
			< 14 => _worldContent.UiText("world.clock.noon"),
			< 18 => _worldContent.UiText("world.clock.afternoon"),
			< 21 => _worldContent.UiText("world.clock.evening"),
			_ => _worldContent.UiText("world.clock.night"),
		};
	}

	private string GetWeekdayLabel() => _worldContent.UiText(s_weekdays[Math.Max(0, _state.Day - 1) % s_weekdays.Length]);
	private string GetWeatherLabel() => _worldContent.UiText(s_weathers[Math.Clamp(_state.WeatherIndex, 0, s_weathers.Length - 1)]);
}
