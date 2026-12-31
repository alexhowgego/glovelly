using System.Text.Json;

namespace Glovelly.Api.Staging;

internal sealed record StagingTestWindow(Guid Id, DateTimeOffset StartedAt, DateTimeOffset ExpiresAt, string ActorType, string ActorId);

internal sealed record StoredStagingTestWindow(StagingTestWindow Window, long Generation);

internal interface IStagingTestWindowStore
{
    Task<StoredStagingTestWindow?> ReadAsync(CancellationToken cancellationToken);
    Task<bool> TryWriteAsync(StagingTestWindow window, long expectedGeneration, CancellationToken cancellationToken);
}

internal sealed class StagingTestSessions(
    IStagingTestWindowStore store,
    TimeProvider clock,
    ILogger<StagingTestSessions> logger)
{
    internal static readonly TimeSpan Duration = TimeSpan.FromHours(2);
    private static readonly TimeSpan AllowedStartClockSkew = TimeSpan.FromSeconds(5);

    public async Task<StagingTestWindow?> GetActiveAsync(CancellationToken cancellationToken)
    {
        var current = await ReadValidatedAsync(cancellationToken);
        return current?.Window.ExpiresAt > clock.GetUtcNow() ? current.Window : null;
    }

    public async Task<StagingTestWindow> StartAsync(string actorType, string actorId, CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            var current = await ReadValidatedAsync(cancellationToken);
            var now = clock.GetUtcNow();
            if (current?.Window.ExpiresAt > now)
            {
                return current.Window;
            }

            var window = new StagingTestWindow(Guid.NewGuid(), now, now + Duration, actorType, actorId);
            if (await store.TryWriteAsync(window, current?.Generation ?? 0, cancellationToken))
            {
                logger.LogInformation(
                    "Staging test session {WindowId} started at {StartedAt} by {ActorType} {ActorId}; expires at {ExpiresAt}.",
                    window.Id, window.StartedAt, window.ActorType, window.ActorId, window.ExpiresAt);
                return window;
            }
        }

        return await GetActiveAsync(cancellationToken) ??
               throw new InvalidOperationException("The staging test session changed repeatedly.");
    }

    private async Task<StoredStagingTestWindow?> ReadValidatedAsync(CancellationToken cancellationToken)
    {
        var current = await store.ReadAsync(cancellationToken);
        if (current is { Window: var window } &&
            (current.Generation <= 0 || window.Id == Guid.Empty ||
             window.StartedAt - clock.GetUtcNow() > AllowedStartClockSkew ||
             window.ExpiresAt - window.StartedAt != Duration || window.ActorType is not ("User" or "CI") ||
             string.IsNullOrWhiteSpace(window.ActorId)))
        {
            throw new JsonException("The staging test session record is invalid.");
        }

        return current;
    }
}
