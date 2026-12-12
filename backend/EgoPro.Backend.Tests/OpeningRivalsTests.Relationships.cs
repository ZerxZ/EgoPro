using EgoPro.Backend.Scripting;
using Xunit;

namespace EgoPro.Backend.Tests;

public sealed partial class OpeningRivalsTests
{
	[Theory]
	[InlineData(First, "walk_back", "run")]
	[InlineData(Second, "bookmark", "book")]
	public async Task PersonalRouteRequiresBondAndConsentAndOnlyAwardsOnce(string id, string choice, string marker)
	{
		Register(Dragon);
		Assert.NotEmpty(World.AdoptCrisisStarterDeck(""));
		Assert.True(World.SelectTargetNpcTyped(id).Success);
		var scene = _service.ResolveDialogueScene("vn_theater", World.GetExplorationSnapshot().FocusedTarget);
		Assert.Equal("vn_theater_" + id, scene.Entry);
		string path = EraScriptFileLocator.DiscoverScriptFiles().Single(file =>
			file.Replace('\\', '/').EndsWith(scene.Script, StringComparison.OrdinalIgnoreCase));
		Task<string[]> Open() => UntilChoiceOrEnd(Vn.StartEventAsync(path, scene.Entry));
		Assert.Equal(25, Host.GetCharaFavor(id));
		Assert.Contains("duel", await Open());
		Assert.False(Vn.CurrentLine!.Choices.Single(option => option.Id == "date").IsAllowed);
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync("leave")));
		Host.AddCharaFavor(id, 5);
		await Open();
		Assert.Contains(choice, await UntilChoiceOrEnd(Vn.SelectChoiceAsync("date")));
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync(choice)));
		Assert.True(Host.HasFlag($"{id}.{marker}"));
		Assert.Equal(42, Host.GetCharaFavor(id));
		await Open();
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync("date")));
		Assert.Equal(42, Host.GetCharaFavor(id));
		await Open();
		Assert.Contains("friends", await UntilChoiceOrEnd(Vn.SelectChoiceAsync("confess")));
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync("friends")));
		Assert.False(Host.HasFlag($"{id}.dating"));
		await Open();
		Assert.Contains("accept", await UntilChoiceOrEnd(Vn.SelectChoiceAsync("confess")));
		Assert.Empty(await UntilChoiceOrEnd(Vn.SelectChoiceAsync("accept")));
		Assert.True(Host.HasFlag($"{id}.dating"));
		Assert.False(Host.HasFlag($"{(id == First ? Second : First)}.dating"));
		Assert.True(_service.WorldSaves.SaveManualSlot(1).Success);
		Host.SetFlag($"{id}.dating", "0");
		Assert.True(_service.WorldSaves.LoadFromSlot(1).Success);
		Assert.Equal("1", Host.GetFlag($"{id}.dating"));
	}
}
