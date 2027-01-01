using System.Net.Http.Headers;
using Glovelly.Api.Auth;
using Glovelly.Api.Configuration;
using Google.Apis.Auth;
using Google.Cloud.Storage.V1;

namespace Glovelly.Api.Staging;

internal sealed record StagingTestSessionOptions(string Bucket, string CiSubject)
{
    public static StagingTestSessionOptions? From(IHostEnvironment environment, IConfiguration configuration)
    {
        if (!environment.IsStaging() || !configuration.GetValue<bool>("StagingTestSessions:Enabled"))
        {
            return null;
        }

        return new StagingTestSessionOptions(
            Require(configuration, "StagingTestSessions:Bucket"),
            Require(configuration, "StagingTestSessions:CiSubject"));
    }

    private static string Require(IConfiguration configuration, string key) =>
        configuration[key]?.Trim() is { Length: > 0 } value
            ? value
            : throw new InvalidOperationException($"{key} must be set when staging test sessions are enabled.");
}

internal static class StagingTestSessionEndpoints
{
    internal const string Path = "/app/staging-test-session";
    internal const string CiPath = Path + "/ci";

    public static void AddStagingTestSessions(this IServiceCollection services, StagingTestSessionOptions options)
    {
        services.AddSingleton<IStagingTestWindowStore>(_ =>
            new GcsStagingTestWindowStore(StorageClient.Create(), options.Bucket));
        services.AddSingleton<StagingTestSessions>();
    }

    public static void MapStagingTestSessions(this WebApplication app, StartupSettings startup, StagingTestSessionOptions options)
    {
        var browser = app.MapGroup(Path).RequireAuthorization(AdministrativePermissions.StartStagingTestSession);
        var origin = startup.PublicBaseUri.GetLeftPart(UriPartial.Authority);
        var ciAudience = startup.BuildPublicUrl(CiPath);

        browser.MapGet("", (HttpContext context, StagingTestSessions sessions) =>
            ReadOrStartAsync(context, () => sessions.GetActiveAsync(context.RequestAborted)));

        browser.MapPost("", (HttpContext context, ICurrentUserAccessor users, StagingTestSessions sessions) =>
        {
            if (!string.Equals(context.Request.Headers.Origin.ToString(), origin, StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Results.StatusCode(StatusCodes.Status403Forbidden));
            }

            var userId = users.TryGetUserId(context.User);
            return userId is null
                ? Task.FromResult(Results.StatusCode(StatusCodes.Status403Forbidden))
                : ReadOrStartAsync(context, async () => await sessions.StartAsync("User", userId.Value.ToString(), context.RequestAborted));
        });

        app.MapPost(CiPath, async (HttpContext context, StagingTestSessions sessions) =>
        {
            if (!AuthenticationHeaderValue.TryParse(context.Request.Headers.Authorization.ToString(), out var header) ||
                !header.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(header.Parameter))
            {
                return Results.Unauthorized();
            }

            return await ReadOrStartAsync(context, async () =>
            {
                var payload = await GoogleJsonWebSignature.ValidateAsync(header.Parameter,
                    new GoogleJsonWebSignature.ValidationSettings { Audience = [ciAudience] });
                if (!string.Equals(payload.Subject, options.CiSubject, StringComparison.Ordinal))
                {
                    throw new InvalidJwtException("Unexpected test session principal.");
                }

                return await sessions.StartAsync("CI", payload.Subject, context.RequestAborted);
            });
        }).AllowAnonymous();
    }

    private static async Task<IResult> ReadOrStartAsync(HttpContext context, Func<Task<StagingTestWindow?>> operation)
    {
        context.Response.Headers.CacheControl = "no-store";
        try
        {
            var window = await operation();
            var serverTime = context.RequestServices.GetRequiredService<TimeProvider>().GetUtcNow();
            return Results.Ok(new { expiresAt = window?.ExpiresAt, serverTime });
        }
        catch (InvalidJwtException)
        {
            return Results.Unauthorized();
        }
        catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested)
        {
            context.RequestServices.GetRequiredService<ILogger<StagingTestSessions>>()
                .LogWarning("Staging test session request failed ({FailureType}).", exception.GetType().Name);
            return Results.Problem("Staging test session status is temporarily unavailable.", statusCode: 503);
        }
    }
}
