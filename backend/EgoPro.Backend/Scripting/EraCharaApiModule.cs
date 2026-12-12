using EgoPro.Backend.Content;
using EraScript.Attributes;

namespace EgoPro.Backend.Scripting;

/// <summary>EraScript <c>Chara.*</c> 角色关系、调度与卡灵唤醒模块。</summary>
[EraModule("Chara")]
public sealed partial class EraCharaApiModule
{
    private readonly IEraWorldScriptHost _host;
    public EraCharaApiModule(IEraWorldScriptHost host) => _host = host;

    public bool Exists(string charaId) => _host.CharaExists(charaId);
    public string GetName(string charaId) => _host.GetCharaName(charaId);
    public string GetShortName(string charaId) => _host.GetCharaShortName(charaId);
    public string GetArchetype(string charaId) => _host.GetCharaArchetype(charaId);
    public int GetFavor(string charaId) => _host.GetCharaFavor(charaId);
    public int AddFavor(string charaId, int delta) => _host.AddCharaFavor(charaId, delta);
    public int GetMood(string charaId) => _host.GetCharaMood(charaId);
    public int AddMood(string charaId, int delta) => _host.AddCharaMood(charaId, delta);
    public int GetTalkStage(string charaId) => _host.GetCharaTalkStage(charaId);
    public int AdvanceTalkStage(string charaId) => _host.AdvanceCharaTalkStage(charaId);
    public int GetDuelDrive(string charaId) => _host.GetCharaDuelDrive(charaId);
    public int AddDuelDrive(string charaId, int delta) => _host.AddCharaDuelDrive(charaId, delta);
    public int IncrementDuelsFought(string charaId) => _host.IncrementCharaDuelsFought(charaId);
    public string GetRoom(string charaId) => _host.GetCharaRoom(charaId);
    public bool MoveTo(string charaId, string roomId) => _host.MoveCharaToRoom(charaId, roomId);
    public bool Summon(string charaId) => _host.SummonCharaSpirit(charaId);
    public bool UnlockSpirit(string charaId) => _host.UnlockCharaSpirit(charaId);
    public string AwakenNextLockedSpirit(string reason = "") => _host.AwakenNextLockedSpirit(reason);
    public bool IsFollowing(string charaId) => _host.IsCharaFollowing(charaId);
    public bool InviteCompanion(string charaId) => _host.InviteCharaCompanion(charaId);
    public int GetInteractionCount() => _host.GetInteractionCount();
    public string GetInteractionIdAt(int index) => _host.GetInteractionIdAt(index);
    public string GetInteractionNames() => _host.GetInteractionNames();
    public int GetRoomNpcCount(string roomId = "") => _host.GetRoomNpcCount(roomId);
    public string GetRoomNpcIdAt(int index, string roomId = "") => _host.GetRoomNpcIdAt(index, roomId);
    public string GetRoomNpcNamesSummary(string roomId = "") => _host.GetRoomNpcNamesSummary(roomId);
    public bool TryCompanionInterject(string targetId, string roomId = "") => _host.TryCompanionInterject(targetId, roomId);
}
