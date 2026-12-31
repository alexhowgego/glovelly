using System.Text.Json;
using Glovelly.Api.Auth;
using Glovelly.Api.Configuration;

namespace Glovelly.Api.Endpoints;

internal static class AppMetadataEndpoints
{
    public static IEndpointRouteBuilder MapAppMetadataEndpoints(
        this IEndpointRouteBuilder app,
        StartupSettings settings,
        bool stagingTestSessionsEnabled)
    {
        var release = LoadRelease(settings);
        var revision = Environment.GetEnvironmentVariable("K_REVISION");
        var metadata = app.MapGroup("/app");

        metadata.MapGet("/metadata", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            var deploymentName = string.IsNullOrWhiteSpace(settings.DeploymentName)
                ? null
                : settings.DeploymentName.Trim();
            var title = string.Equals(deploymentName, "Staging", StringComparison.OrdinalIgnoreCase)
                ? "Glovelly - Staging"
                : "Glovelly";

            return Results.Ok(new
            {
                title,
                revision,
                releaseVersion = release?.Version,
                deploymentName,
                stagingTestSessionsEnabled,
                commitId = string.IsNullOrWhiteSpace(settings.BuildCommitId)
                    ? null
                    : settings.BuildCommitId.Trim(),
                buildTimestamp = string.IsNullOrWhiteSpace(settings.BuildTimestamp)
                    ? null
                    : settings.BuildTimestamp.Trim(),
            });
        }).AllowAnonymous();

        metadata.MapGet("/release-notes", (HttpContext context) =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return release is null
                ? Results.NotFound()
                : Results.Ok(new { release.Version, release.Notes });
        }).RequireAuthorization(GlovellyPolicies.GlovellyUser);

        app.MapGet("/health", () => Results.Ok(new
        {
            status = "ok",
            deploymentName = string.IsNullOrWhiteSpace(settings.DeploymentName)
                ? null
                : settings.DeploymentName.Trim(),
        })).AllowAnonymous();

        return app;
    }

    private static ReleaseInformation? LoadRelease(StartupSettings settings)
    {
        if (settings.IsDevelopment || settings.IsStaging || string.IsNullOrWhiteSpace(settings.ReleaseVersion))
        {
            return null;
        }

        using var contents = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "release-info.json"));
        var release = JsonSerializer.Deserialize<ReleaseInformation>(contents, JsonSerializerOptions.Web);
        if (release?.Version != settings.ReleaseVersion || string.IsNullOrWhiteSpace(release.Notes))
        {
            throw new InvalidOperationException("The configured release version does not match the bundled release notes.");
        }

        return release;
    }

    private sealed record ReleaseInformation(string Version, string Notes);
}
