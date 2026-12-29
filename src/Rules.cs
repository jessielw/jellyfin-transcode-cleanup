namespace Jellyfin.Plugin.TranscodeCleanup;

/// <summary>What is known about one transcode at one moment.</summary>
public sealed record JobState(
    bool Hls, bool Finished, bool Live, bool Identified, int ActiveRequests, bool DevicePlaying, TimeSpan Silent);

/// <summary>Decides whether a transcode is abandoned. Anything unclear counts as in use.</summary>
public static class Rules
{
    public const int MinimumMinutes = 5;

    public static TimeSpan Limit(int minutes) => TimeSpan.FromMinutes(Math.Clamp(minutes, MinimumMinutes, 1440));

    public static bool Abandoned(JobState job, TimeSpan limit) =>
        job is { Hls: true, Finished: true, Live: false, Identified: true, ActiveRequests: <= 0, DevicePlaying: false }
        && job.Silent >= limit;
}
