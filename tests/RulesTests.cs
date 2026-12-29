using Jellyfin.Plugin.TranscodeCleanup;
using Xunit;

public class RulesTests
{
    private static readonly TimeSpan Limit = Rules.Limit(10);
    private static readonly JobState Gone = new(true, true, false, true, 0, false, TimeSpan.FromMinutes(10));

    [Fact]
    public void FinishedAndSilentIsAbandoned() => Assert.True(Rules.Abandoned(Gone, Limit));

    [Fact]
    public void AnySignOfUseKeepsIt()
    {
        JobState[] inUse =
        [
            Gone with { Hls = false }, Gone with { Finished = false }, Gone with { Live = true }, Gone with { Identified = false },
            Gone with { ActiveRequests = 1 }, Gone with { DevicePlaying = true }, Gone with { Silent = TimeSpan.FromMinutes(9.9) },
        ];
        Assert.All(inUse, j => Assert.False(Rules.Abandoned(j, Limit)));
    }

    [Theory]
    [InlineData(-1, 5)]
    [InlineData(0, 5)]
    [InlineData(30, 30)]
    [InlineData(999999, 1440)]
    public void LimitIsClamped(int set, int used) => Assert.Equal(TimeSpan.FromMinutes(used), Rules.Limit(set));
}
