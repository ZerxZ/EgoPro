using EgoPro.Simulation;
using Xunit;

namespace EgoPro.World.Tests;

public sealed class IdleClockTests
{
    [Fact]
    public void LevelsUseWorldBoundariesEvenAcrossMidnight()
    {
        long today = new WorldMoment(31, 0).TotalMinutes;
        long[] next = [543, 545, 555, 570, 600, 720, 720, 1440];
        for (int level = 1; level <= next.Length; level++)
            Assert.Equal(today + next[level - 1], IdleClock.Next(level, today + 542));
        Assert.Equal(today + 1080, IdleClock.Next(7, today + 720));
        Assert.Equal(today + 1260, IdleClock.Next(7, today + 1080));
        Assert.Equal(today + 1440, IdleClock.Next(7, today + 1260));
        Assert.Equal(long.MaxValue, IdleClock.Next(9, today));
        Assert.Throws<ArgumentOutOfRangeException>(() => IdleClock.Next(10, today));
    }

    [Fact]
    public void FinestActiveLevelWinsButWakeCannotBypassProtectedStay()
    {
        Assert.Equal(1, IdleClock.Effective(9, true, true, 28));
        Assert.Equal(2, IdleClock.Effective(9, true, false, 30));
        Assert.Equal(3, IdleClock.Effective(9, true, false, 31));
        Assert.Equal(8, IdleClock.Effective(8, false, true, null));
        Assert.Equal(1, IdleClock.Effective(1, true, false, 10));
        Assert.False(IdleClock.Due(1, 120, 9, long.MaxValue, 121, true));
        Assert.True(IdleClock.Due(1, 121, 9, long.MaxValue, 121, false));
        Assert.False(IdleClock.Due(9, 5000, 9, long.MaxValue, 121, false));
        Assert.True(IdleClock.Due(9, 5000, 9, long.MaxValue, 121, true));
    }
}
