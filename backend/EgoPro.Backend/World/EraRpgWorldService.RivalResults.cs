using System.Globalization;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	// 只从已结束的世界对局进入。先写旗标，让本场的战后口上即可读取结果。
	private void RecordRivalResultLocked(RpgNpcState opponent, bool won, bool draw)
	{
		var script = _worldScriptEngine;
		if (script is null || !opponent.IsUnlocked || opponent.IsCardSpirit) return;

		bool MatchesSeat(string seat) =>
			script.TryInvokeString("world_intro_rival", out string id, seat)
			&& opponent.Id.Equals(id, StringComparison.OrdinalIgnoreCase);
		if (!MatchesSeat("first") && !MatchesSeat("second")) return;

		string countKey = $"{opponent.Id}.matches";
		int.TryParse(_state.ScriptFlags.GetValueOrDefault(countKey), NumberStyles.None,
			CultureInfo.InvariantCulture, out int matches);
		_state.ScriptFlags[countKey] = (Math.Min(int.MaxValue - 1, matches) + 1).ToString(CultureInfo.InvariantCulture);
		_state.ScriptFlags[$"{opponent.Id}.result"] = draw ? "draw" : won ? "win" : "lose";
	}
}
