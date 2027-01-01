using System.Net;
using System.Text.Json;
using Glovelly.Api.Staging;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Glovelly.Api.Tests;

public sealed class StagingWorkerDispatcherTests
{
    private const string SchedulerJobId = "glovelly-staging-worker-dispatcher";
    private const string ScheduledTime = "2026-12-31T12:00:03.788355Z";

    [Theory]
    [InlineData(SchedulerJobId, ScheduledTime, false, HttpStatusCode.NoContent, 0)]
    [InlineData(SchedulerJobId, ScheduledTime, true, HttpStatusCode.NoContent, 3)]
    [InlineData("another-job", ScheduledTime, true, HttpStatusCode.BadRequest, 0)]
    [InlineData(SchedulerJobId, null, true, HttpStatusCode.BadRequest, 0)]
    public async Task DispatchUsesTheSchedulerJobIdAndScheduledTime(
        string jobId, string? scheduledTime, bool active, HttpStatusCode expectedStatus, int expectedLaunches)
    {
        var fixture = new Fixture();
        fixture.Clock.Now = fixture.Clock.Now.AddSeconds(10);
        if (active)
        {
            fixture.ActiveWindow();
        }

        var token = TestContext.Current.CancellationToken;
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration["StagingDispatch:SchedulerJob"] = SchedulerJobId;
        builder.Services.AddSingleton(fixture.Dispatcher);
        await using var app = builder.Build();
        StagingDispatcherHost.MapDispatch(app);
        await app.StartAsync(token);

        using var client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/dispatch");
        request.Headers.Add("X-CloudScheduler-JobName", jobId);
        if (scheduledTime is not null)
        {
            request.Headers.Add("X-CloudScheduler-ScheduleTime", scheduledTime);
        }

        using var response = await client.SendAsync(request, token);
        Assert.Equal(expectedStatus, response.StatusCode);
        Assert.Equal(expectedLaunches, fixture.Transport.Attempts.Count);
    }

    [Fact]
    public async Task TickWithSecondsUsesTheExactSessionStartAndClaimsOncePerMinute()
    {
        var fixture = new Fixture();
        var minute = new DateTimeOffset(2026, 12, 31, 16, 35, 0, TimeSpan.Zero);
        var startsAt = minute.AddSeconds(2);
        var tick = minute.AddTicks(37_883_550);
        fixture.Clock.Now = minute.AddMinutes(1).AddSeconds(8);
        fixture.State.Window = new StagingTestWindow(
            Guid.NewGuid(), startsAt, startsAt.AddHours(2), "User", "tester");
        var token = TestContext.Current.CancellationToken;

        await fixture.Dispatcher.DispatchAsync(minute.AddSeconds(1), token);
        Assert.Empty(fixture.Transport.Claims);

        await fixture.Dispatcher.DispatchAsync(tick, token);
        await fixture.Dispatcher.DispatchAsync(tick.AddSeconds(1), token);
        await fixture.Dispatcher.DispatchAsync(minute.AddMinutes(1).AddSeconds(3), token);

        Assert.Equal(["calendar", "intake"], fixture.Transport.Attempts);
        Assert.All(fixture.Transport.Claims, claim => Assert.Equal(minute, claim.Item2));
    }

    [Fact]
    public async Task IdleInvalidAndExpiredStateDoNotClaimOrLaunchJobs()
    {
        var fixture = new Fixture();
        var token = TestContext.Current.CancellationToken;
        await fixture.Dispatcher.DispatchAsync(fixture.Clock.Now, token);
        fixture.ActiveWindow();
        fixture.Clock.Now += TimeSpan.FromHours(2);
        await fixture.Dispatcher.DispatchAsync(fixture.Clock.Now, token);

        fixture.State.Unavailable = true;
        await Assert.ThrowsAsync<JsonException>(() => fixture.Dispatcher.DispatchAsync(fixture.Clock.Now, token));
        Assert.Empty(fixture.Transport.Claims);
        Assert.Empty(fixture.Transport.Attempts);
    }

    [Fact]
    public async Task ReplayedOrStaleTickCannotDuplicateAnAmbiguousLaunch()
    {
        var fixture = new Fixture();
        fixture.ActiveWindow();
        fixture.Transport.FailCalendar = true;
        var token = TestContext.Current.CancellationToken;
        var slot = fixture.Clock.Now;
        await fixture.Dispatcher.DispatchAsync(slot, token);
        await fixture.Dispatcher.DispatchAsync(slot, token);
        Assert.Equal(["calendar", "intake", "lifecycle"], fixture.Transport.Attempts);

        fixture.Clock.Now += TimeSpan.FromMinutes(5);
        await fixture.Dispatcher.DispatchAsync(slot, token);
        await fixture.Dispatcher.DispatchAsync(fixture.Clock.Now, token);
        Assert.Equal(["calendar", "intake", "lifecycle", "calendar", "intake"], fixture.Transport.Attempts);
    }

    [Fact]
    public async Task ExpiryWhileClaimingPreventsLaunch()
    {
        var fixture = new Fixture();
        fixture.ActiveWindow();
        fixture.Transport.OnClaim = () => fixture.Clock.Now = fixture.State.Window!.ExpiresAt;

        await fixture.Dispatcher.DispatchAsync(fixture.Clock.Now, TestContext.Current.CancellationToken);

        Assert.Empty(fixture.Transport.Attempts);
        Assert.Single(fixture.Transport.Claims);
    }

    private sealed class Fixture
    {
        public TestClock Clock { get; } = new();
        public WindowStore State { get; } = new();
        public DispatchTransport Transport { get; } = new();
        public StagingWorkerDispatcher Dispatcher => new(
            new StagingTestSessions(State, Clock, NullLogger<StagingTestSessions>.Instance),
            [new("calendar", 5), new("intake", 5), new("lifecycle", 15)], Transport, Clock,
            NullLogger<StagingWorkerDispatcher>.Instance);

        public void ActiveWindow() => State.Window = new StagingTestWindow(
            Guid.NewGuid(), Clock.Now.AddMinutes(-1), Clock.Now.AddMinutes(119), "User", "tester");
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class WindowStore : IStagingTestWindowStore
    {
        public StagingTestWindow? Window { get; set; }
        public bool Unavailable { get; set; }

        public Task<StoredStagingTestWindow?> ReadAsync(CancellationToken cancellationToken) =>
            Unavailable
                ? throw new JsonException()
                : Task.FromResult(Window is null ? null : new StoredStagingTestWindow(Window, 1));

        public Task<bool> TryWriteAsync(StagingTestWindow window, long expectedGeneration, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class DispatchTransport : IStagingDispatchTransport
    {
        public HashSet<(string, DateTimeOffset)> Claims { get; } = [];
        public List<string> Attempts { get; } = [];
        public bool FailCalendar { get; set; }
        public Action? OnClaim { get; set; }

        public Task<bool> TryClaimAsync(StagingDispatchJob job, DateTimeOffset slot, CancellationToken cancellationToken)
        {
            OnClaim?.Invoke();
            return Task.FromResult(Claims.Add((job.ResourceName, slot)));
        }

        public Task<bool> TryLaunchAsync(StagingDispatchJob job, DateTimeOffset expiresAt, CancellationToken cancellationToken)
        {
            Attempts.Add(job.ResourceName);
            return FailCalendar && job.ResourceName == "calendar" ? throw new HttpRequestException() : Task.FromResult(true);
        }
    }
}
