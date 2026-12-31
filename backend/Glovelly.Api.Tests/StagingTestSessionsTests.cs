using System.Text.Json;
using Glovelly.Api.Staging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Glovelly.Api.Tests;

public sealed class StagingTestSessionsTests
{
    [Fact]
    public async Task SessionIsSharedAndCannotBeRenewedUntilExpiry()
    {
        var clock = new TestClock();
        var store = new WindowStore();
        var sessions = new StagingTestSessions(store, clock, NullLogger<StagingTestSessions>.Instance);
        var token = TestContext.Current.CancellationToken;

        Assert.Null(await sessions.GetActiveAsync(token));
        var first = await sessions.StartAsync("User", "tester", token);
        clock.Now += TimeSpan.FromMinutes(99);
        Assert.Equal(first, await sessions.StartAsync("CI", "principal", token));
        Assert.Equal("tester", store.Current!.Window.ActorId);
        Assert.Equal(1, store.Current.Generation);

        clock.Now = first.ExpiresAt;
        Assert.Null(await sessions.GetActiveAsync(token));
        var second = await sessions.StartAsync("CI", "principal", token);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(clock.Now.AddHours(2), second.ExpiresAt);
    }

    [Fact]
    public async Task CompareAndSwapConflictReturnsWinningWindowWithoutExtension()
    {
        var clock = new TestClock();
        var winner = new StagingTestWindow(Guid.NewGuid(), clock.Now, clock.Now.AddHours(2), "CI", "principal");
        var store = new WindowStore { ConcurrentWinner = winner };
        var sessions = new StagingTestSessions(store, clock, NullLogger<StagingTestSessions>.Instance);

        Assert.Equal(winner, await sessions.StartAsync("User", "tester", TestContext.Current.CancellationToken));
        Assert.Equal(1, store.Current!.Generation);
    }

    [Fact]
    public async Task ReaderBehindWriterReturnsTheExistingSessionWithoutRenewingIt()
    {
        var clock = new TestClock();
        var store = new WindowStore();
        var sessions = new StagingTestSessions(store, clock, NullLogger<StagingTestSessions>.Instance);
        var token = TestContext.Current.CancellationToken;
        var window = await sessions.StartAsync("User", "tester", token);

        clock.Now -= TimeSpan.FromSeconds(5);

        Assert.Equal(window, await sessions.GetActiveAsync(token));
        Assert.Equal(window, await sessions.StartAsync("CI", "principal", token));
        Assert.Equal(1, store.Current!.Generation);

        clock.Now = window.ExpiresAt;
        Assert.Null(await sessions.GetActiveAsync(token));
    }

    [Fact]
    public async Task StartTimeOutsideClockSkewToleranceIsRejected()
    {
        var clock = new TestClock();
        var startedAt = clock.Now.AddSeconds(6);
        var invalid = new StagingTestWindow(Guid.NewGuid(), startedAt, startedAt.AddHours(2), "User", "tester");
        var store = new WindowStore { Current = new StoredStagingTestWindow(invalid, 1) };
        var sessions = new StagingTestSessions(store, clock, NullLogger<StagingTestSessions>.Instance);
        var token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<JsonException>(() => sessions.GetActiveAsync(token));
        await Assert.ThrowsAsync<JsonException>(() => sessions.StartAsync("CI", "principal", token));
        Assert.Equal(invalid, store.Current!.Window);
    }

    [Fact]
    public async Task InvalidRecordIsNotTreatedAsIdle()
    {
        var clock = new TestClock();
        var invalid = new StagingTestWindow(Guid.NewGuid(), clock.Now, clock.Now.AddDays(1), "User", "tester");
        var store = new WindowStore { Current = new StoredStagingTestWindow(invalid, 1) };
        var sessions = new StagingTestSessions(store, clock, NullLogger<StagingTestSessions>.Instance);
        var token = TestContext.Current.CancellationToken;

        await Assert.ThrowsAsync<JsonException>(() => sessions.GetActiveAsync(token));
        await Assert.ThrowsAsync<JsonException>(() => sessions.StartAsync("User", "tester", token));
        Assert.Equal(invalid, store.Current!.Window);
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class WindowStore : IStagingTestWindowStore
    {
        public StoredStagingTestWindow? Current { get; set; }
        public StagingTestWindow? ConcurrentWinner { get; init; }

        public Task<StoredStagingTestWindow?> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Current);

        public Task<bool> TryWriteAsync(StagingTestWindow window, long expectedGeneration, CancellationToken cancellationToken)
        {
            if (ConcurrentWinner is not null)
            {
                Current = new StoredStagingTestWindow(ConcurrentWinner, expectedGeneration + 1);
                return Task.FromResult(false);
            }

            Assert.Equal(expectedGeneration, Current?.Generation ?? 0);
            Current = new StoredStagingTestWindow(window, expectedGeneration + 1);
            return Task.FromResult(true);
        }
    }
}
