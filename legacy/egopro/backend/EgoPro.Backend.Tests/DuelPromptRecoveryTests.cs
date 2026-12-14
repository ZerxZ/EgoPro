using Xunit;
using YGOProSharp.AgentBridge;
using static EgoPro.Backend.DuelClientPacketTracker;

namespace EgoPro.Backend.Tests;

public sealed class DuelPromptRecoveryTests
{
    private static SumCardMeta Value(int n, int alternate = 0) => new(0, "self", 4, 0, "", "", n, alternate);

    [Fact]
    public void SortTranslatesClickOrderToWireRanksAndRejectsPartialOrders()
    {
        Assert.Equal([1, 2, 0], DuelSortResponse.ToRanks([2, 0, 1], 3)!);
        Assert.Null(DuelSortResponse.ToRanks([1, 1, 0], 3));
        Assert.Null(DuelSortResponse.ToRanks([1, 2], 3));
        Assert.Null(DuelSortResponse.ToRanks([0, 3, 1], 3));
    }

    [Fact]
    public void SumUsesRequiredCardsAndAlternateValuesWithoutReusingCards()
    {
        var sum = new SelectSumMeta(true, 12, 1, 2, [Value(2, 4)], [Value(9), Value(2, 3), Value(5)]);
        Assert.Equal([1, 2], DuelAutoSelection.FindSum(sum, 1, 2)!);
        Assert.Null(DuelAutoSelection.FindSum(sum, 1, 1));
        Assert.Equal([0], DuelAutoSelection.FindSum(sum with { Exact = false, TargetSum = 10 }, 1, 1)!);
        Assert.Empty(DuelAutoSelection.FindSum(sum with { TargetSum = 4 }, 0, 2)!);
    }

    [Fact]
    public void WeightedTributeUsesFewestLegalCardsAndRealIndices()
    {
        AgentLegalActionChoice[] choices = [new(0, "tribute_card", ""), new(1, "tribute_card", ""), new(2, "cancel", "")];
        var request = new AgentPendingPrompt(1, "select_tribute", "", true, 2, 1, true, "", choices);
        Assert.Equal([1], DuelAutoSelection.Pick(request, [1, 2], null)!);
        Assert.Null(DuelAutoSelection.Pick(request, [1, 1], null));
        Assert.Null(DuelAutoSelection.Pick(request with { Choices = [choices[2]] }, [], null));
    }

    [Fact]
    public async Task RejectedInputRestoresOnlyCurrentPromptAndOldClicksCannotActInRematch()
    {
        var root = Directory.CreateTempSubdirectory("egopro-prompt-");
        try
        {
            await using var service = new DuelBackendService(explicitExternalRoot: root.FullName);
            var request = new StartDuelRequest(SolitaireHandTest: true, NoShuffleDeck: true, StartHand: 7);
            await service.StartDuelAsync(request);
            var first = await NextPrompt(service);
            string session = Assert.IsType<string>(first.Payload["session_id"]);
            Assert.False(await service.SubmitPromptResponseAsync(first.Id, int.MaxValue, expectedSessionId: session));
            var retry = await NextPrompt(service);
            Assert.Equal(first.Id, retry.Id);
            Assert.True(Assert.IsType<bool>(retry.Payload["manual_retry"]));
            Assert.False(await service.AutoStepCurrentPromptAsync(expectedPromptId: first.Id + 1, expectedSessionId: session));
            Assert.Equal(first.Id, service.GetCurrentObservation()!.PendingPrompt!.PromptId);
            await service.StartDuelAsync(request);
            var rematch = await NextPrompt(service);
            Assert.NotEqual(session, rematch.Payload["session_id"]);
            Assert.False(await service.SubmitPromptResponseAsync(rematch.Id, 0, expectedSessionId: session));
            Assert.False(await service.AutoStepCurrentPromptAsync(expectedPromptId: rematch.Id, expectedSessionId: session));
            var progress = Assert.IsType<DuelProgress>(service.GetDuelProgress());
            Assert.Equal(2, progress.StaleActions);
            Assert.Equal(rematch.Id, progress.LocalPromptId);
            Assert.Equal(rematch.Payload["after_seq_id"], progress.AfterSeq);
            Assert.Equal("presentation", progress.WaitingFor);
            service.AckPresentationSeq(progress.AfterSeq);
            Assert.Equal("local", service.GetDuelProgress()!.WaitingFor);
            Assert.Equal(rematch.Id, service.GetCurrentObservation()!.PendingPrompt!.PromptId);
            Assert.True(await service.AutoStepCurrentPromptAsync(expectedPromptId: rematch.Id, expectedSessionId: (string)rematch.Payload["session_id"]!));
            Assert.NotEqual(rematch.Id, service.GetCurrentObservation()!.PendingPrompt?.PromptId);
        }
        finally { root.Delete(recursive: true); }
    }

    private static async Task<BackendOutboundEvent> NextPrompt(DuelBackendService service)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        while (true)
        {
            while (service.TryDequeueEvent(out var e))
            {
                if (e?.Channel == BackendEventChannel.DuelPrompt) return e;
                Assert.NotEqual("duel_runtime_error", e?.EventType);
            }
            await Task.Delay(10, timeout.Token);
        }
    }
}
