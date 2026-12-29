using System.Text.RegularExpressions;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Configuration;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.Session;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.TranscodeCleanup;

/// <summary>
/// Jellyfin drops a transcode's cleanup timer when FFmpeg finishes, so the files stay if the player then disappears.
/// This finds those transcodes and asks Jellyfin to end them, which also deletes their files. It never deletes files
/// itself, and it ignores files that Jellyfin has no transcode for.
/// </summary>
public sealed partial class CleanupService(
    ITranscodeManager transcodes,
    ISessionManager sessions,
    IServerConfigurationManager config,
    ILogger<CleanupService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    /// <summary>When each job's download position last moved, and whether the job was already logged.</summary>
    private readonly Dictionary<string, (long? Position, DateTime Moved, bool Logged)> _seen = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            try
            {
                await CheckAsync(Plugin.Instance?.Configuration ?? new Settings()).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not check for abandoned transcodes");
            }
        }
    }

    private async Task CheckAsync(Settings settings)
    {
        var folder = config.GetTranscodePath();
        var jobs = Directory.EnumerateFiles(folder, "*.m3u8")
            .Where(f => PlaylistPattern().IsMatch(Path.GetFileName(f)))
            .Select(f => transcodes.GetTranscodingJob(f, TranscodingJobType.Hls))
            .OfType<TranscodingJob>()
            .Where(j => j.Id is not null)
            .ToList();
        foreach (var id in _seen.Keys.Except(jobs.Select(j => j.Id!)).ToList())
        {
            _seen.Remove(id);
        }

        var limit = Rules.Limit(settings.SilentMinutes);
        var states = jobs.Select(j => (Job: j, Abandoned: Rules.Abandoned(Describe(j), limit))).ToList();

        // Jellyfin ends every transcode of a play session together, so all of them must be abandoned.
        foreach (var session in states.GroupBy(s => s.Job.PlaySessionId).Where(g => g.All(s => s.Abandoned)))
        {
            var job = session.First().Job;
            if (settings.DeleteFiles)
            {
                logger.LogInformation("Ending abandoned transcode {Path}", job.Path);
                await transcodes.KillTranscodingJobs(job.DeviceId!, job.PlaySessionId, _ => true).ConfigureAwait(false);
            }
            else if (!_seen[job.Id!].Logged)
            {
                logger.LogInformation("Abandoned transcode found, not deleted because deleting is off: {Path}", job.Path);
                _seen[job.Id!] = _seen[job.Id!] with { Logged = true };
            }
        }
    }

    private JobState Describe(TranscodingJob job)
    {
        var now = DateTime.UtcNow;
        var position = job.DownloadPositionTicks;
        if (!_seen.TryGetValue(job.Id!, out var seen) || seen.Position != position || !job.HasExited)
        {
            _seen[job.Id!] = seen = (position, now, false);
        }

        var device = sessions.Sessions
            .Where(s => string.Equals(s.DeviceId, job.DeviceId, StringComparison.OrdinalIgnoreCase))
            .ToList();
        var contact = device.Select(s => s.LastActivityDate).Append(seen.Moved).Max();
        return new JobState(
            Hls: job.Type == TranscodingJobType.Hls,
            Finished: job.HasExited,
            Live: job.IsLiveOutput || !string.IsNullOrEmpty(job.LiveStreamId),
            // An empty play session ID would make Jellyfin end everything on the device.
            Identified: !string.IsNullOrWhiteSpace(job.PlaySessionId) && !string.IsNullOrWhiteSpace(job.DeviceId),
            ActiveRequests: job.ActiveRequestCount,
            DevicePlaying: device.Any(s => s.NowPlayingItem is not null),
            Silent: now - contact);
    }

    [GeneratedRegex(@"^[0-9a-f]{32}\.m3u8$")]
    private static partial Regex PlaylistPattern();
}
