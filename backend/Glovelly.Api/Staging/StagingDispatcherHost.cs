using System.Globalization;
using System.Text.RegularExpressions;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;

namespace Glovelly.Api.Staging;

internal static partial class StagingDispatcherHost
{
    public static async Task RunAsync(string[] args)
    {
        var builder = WebApplication.CreateSlimBuilder(args);
        if (!builder.Environment.IsStaging())
        {
            throw new InvalidOperationException("The staging dispatcher requires the Staging host environment.");
        }

        var settings = builder.Configuration.GetSection("StagingDispatch");
        var project = ResourceSegment(settings, "Project");
        var region = ResourceSegment(settings, "Region");
        var jobPrefix = $"projects/{project}/locations/{region}/jobs/";
        StagingDispatchJob[] jobs =
        [
            new(jobPrefix + ResourceSegment(settings, "CalendarJob"), 5),
            new(jobPrefix + ResourceSegment(settings, "IntakeJob"), 5),
            new(jobPrefix + ResourceSegment(settings, "LifecycleJob"), 15)
        ];
        if (jobs.Select(job => job.ResourceName).Distinct().Count() != jobs.Length)
        {
            throw new InvalidOperationException("Staging dispatch job targets must be distinct.");
        }

        var sessionBucket = ResourceSegment(settings, "SessionBucket");
        var claimsBucket = ResourceSegment(settings, "ClaimsBucket");
        if (sessionBucket == claimsBucket)
        {
            throw new InvalidOperationException("Staging session and dispatch claim buckets must be distinct.");
        }

        var credentials = (await GoogleCredential.GetApplicationDefaultAsync()).CreateScoped("https://www.googleapis.com/auth/cloud-platform");
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<IReadOnlyList<StagingDispatchJob>>(jobs);
        builder.Services.AddSingleton(_ => StorageClient.Create(credentials));
        builder.Services.AddSingleton<IStagingTestWindowStore>(provider =>
            new GcsStagingTestWindowStore(provider.GetRequiredService<StorageClient>(), sessionBucket));
        builder.Services.AddHttpClient("staging-run", client => client.Timeout = TimeSpan.FromSeconds(15))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        builder.Services.AddSingleton<IStagingDispatchTransport>(provider => new StagingDispatchTransport(
            provider.GetRequiredService<StorageClient>(), claimsBucket, credentials,
            provider.GetRequiredService<IHttpClientFactory>().CreateClient("staging-run"),
            provider.GetRequiredService<TimeProvider>()));
        builder.Services.AddSingleton<StagingTestSessions>();
        builder.Services.AddSingleton<StagingWorkerDispatcher>();

        var app = builder.Build();
        MapDispatch(app);
        await app.RunAsync();
    }

    internal static void MapDispatch(WebApplication app)
    {
        var schedulerJobId = ResourceSegment(app.Configuration.GetSection("StagingDispatch"), "SchedulerJob");
        // Cloud Run IAM authenticates the dedicated Scheduler identity before requests reach this private service.
        app.MapPost("/dispatch", async (HttpContext context, StagingWorkerDispatcher dispatcher) =>
        {
            // The job-name header carries the short ID, not the Scheduler API resource path.
            if (!string.Equals(context.Request.Headers["X-CloudScheduler-JobName"], schedulerJobId, StringComparison.Ordinal) ||
                !DateTimeOffset.TryParse(context.Request.Headers["X-CloudScheduler-ScheduleTime"], CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal, out var slot))
            {
                return Results.BadRequest();
            }

            try
            {
                await dispatcher.DispatchAsync(slot, context.RequestAborted);
                return Results.NoContent();
            }
            catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested)
            {
                app.Logger.LogWarning("Staging worker dispatch failed ({FailureType}).", exception.GetType().Name);
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
        });
    }

    private static string ResourceSegment(IConfiguration settings, string key) =>
        settings[key] is { } value && ResourceSegmentPattern().IsMatch(value)
            ? value
            : throw new InvalidOperationException($"StagingDispatch:{key} is not a valid resource segment.");

    [GeneratedRegex(@"\A[a-z0-9][a-z0-9-]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex ResourceSegmentPattern();
}
