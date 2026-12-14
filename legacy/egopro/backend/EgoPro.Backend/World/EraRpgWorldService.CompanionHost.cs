using EgoPro.Backend.Scripting;

namespace EgoPro.Backend;

public sealed partial class EraRpgWorldService
{
	/// <summary>脚本邀请必须精确命中同室已解锁的角色，不能代选当前焦点。</summary>
	bool IEraWorldScriptHost.InviteCharaCompanion(string charaId)
	{
		string message;
		lock (_sync)
		{
			var npc = _state.Npcs.FirstOrDefault(n => n.Id == charaId && n.IsUnlocked && n.CurrentRoomId == _state.CurrentRoomId);
			if (npc is null) return false;
			if (npc.IsFollowingPlayer) return true;
			var result = InviteCompanion(npc.Id);
			if (result.GetValueOrDefault("success") is not true) return false;
			message = result.GetValueOrDefault("message") as string ?? "";
		}
		// 由其他世界行动内嵌调用时，外层负责保存，避免持有世界锁进入存档服务。
		if (!Monitor.IsEntered(_sync)) OnAutoSaveRequested?.Invoke(message);
		return true;
	}
}
