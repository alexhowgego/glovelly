using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;

namespace Glovelly.Api.Staging;

internal sealed record StagingDispatchJob(string ResourceName, int IntervalMinutes);

internal interface IStagingDispatchTransport
{
    Task<bool> TryClaimAsync(StagingDispatchJob job, DateTimeOffset slot, CancellationToken cancellationToken);
    Task<bool> TryLaunchAsync(StagingDispatchJob job, DateTimeOffset expiresAt, CancellationToken cancellationToken);
}

internal sealed class StagingWorkerDispatcher(
    StagingTestSessions sessions,
    IReadOnlyList<StagingDispatchJob> jobs,
    IStagingDispatchTransport transport,
    TimeProvider clock,
    ILogger<StagingWorkerDispatcher> logger)
{
    public async Task DispatchAsync(DateTimeOffset scheduledAt, CancellationToken cancellationToken)
    {
        var scheduledUtc = scheduledAt.ToUniversalTime();
        var now = clock.GetUtcNow();
        if (scheduledUtc.Minute % 5 != 0 || scheduledUtc > now || now - scheduledUtc >= TimeSpan.FromMinutes(5))
        {
            return;
        }

        var window = await sessions.GetActiveAsync(cancellationToken);
        if (window is null || scheduledUtc < window.StartedAt)
        {
            return;
        }

        // Scheduler timestamps can include seconds. Use the minute only for cadence and dispatch claims.
        var slot = scheduledUtc.AddTicks(-(scheduledUtc.Ticks % TimeSpan.TicksPerMinute));
        foreach (var job in jobs)
        {
            if (clock.GetUtcNow() >= window.ExpiresAt)
            {
                return;
            }

            if (slot.Minute % job.IntervalMinutes != 0 ||
                !await transport.TryClaimAsync(job, slot, cancellationToken))
            {
                continue;
            }

            if (clock.GetUtcNow() >= window.ExpiresAt)
            {
                return;
            }

            try
            {
                if (!await transport.TryLaunchAsync(job, window.ExpiresAt, cancellationToken))
                {
                    return;
                }
                logger.LogInformation("Submitted staging job {Job} for slot {Slot} in window {WindowId}.",
                    job.ResourceName, slot, window.Id);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                // Leave the claim in place: the provider may already have accepted the launch.
                logger.LogWarning("Staging job {Job} launch failed or is unconfirmed for slot {Slot} ({FailureType}).",
                    job.ResourceName, slot, exception.GetType().Name);
            }
        }
    }
}

internal sealed class StagingDispatchTransport(
    StorageClient storage,
    string claimsBucket,
    ITokenAccess credentials,
    HttpClient client,
    TimeProvider clock) : IStagingDispatchTransport
{
    public async Task<bool> TryClaimAsync(StagingDispatchJob job, DateTimeOffset slot, CancellationToken cancellationToken)
    {
        var jobName = job.ResourceName[(job.ResourceName.LastIndexOf('/') + 1)..];
        var key = $"{jobName}/{slot.ToString("yyyyMMddHHmm", CultureInfo.InvariantCulture)}";
        using var content = new MemoryStream();
        try
        {
            await storage.UploadObjectAsync(claimsBucket, key, "application/octet-stream", content,
                new UploadObjectOptions { IfGenerationMatch = 0 }, cancellationToken: cancellationToken);
            return true;
        }
        catch (GoogleApiException exception) when (exception.HttpStatusCode == HttpStatusCode.PreconditionFailed)
        {
            return false;
        }
    }

    public async Task<bool> TryLaunchAsync(StagingDispatchJob job, DateTimeOffset expiresAt, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"https://run.googleapis.com/v2/{job.ResourceName}:run")
        {
            Content = JsonContent.Create(new { })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer",
            await credentials.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken));
        if (clock.GetUtcNow() >= expiresAt)
        {
            return false;
        }

        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return true;
    }
}
