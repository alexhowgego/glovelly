using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Glovelly.Api.Staging;
using Glovelly.Api.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Xunit;

namespace Glovelly.Api.Tests;

public sealed class StagingTestSessionEndpointsTests
{
    [Fact]
    public async Task StagingRequiresSameOriginForBrowserStartAndSeparateCiCredentials()
    {
        await using var factory = CreateFactory("Staging");
        using var client = factory.CreateClient();
        var token = TestContext.Current.CancellationToken;

        using var crossSite = new HttpRequestMessage(HttpMethod.Post, StagingTestSessionEndpoints.Path);
        crossSite.Headers.Add("Origin", "https://elsewhere.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(crossSite, token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync(StagingTestSessionEndpoints.CiPath, null, token)).StatusCode);
        var idle = await client.GetFromJsonAsync<JsonElement>(StagingTestSessionEndpoints.Path, token);
        Assert.Equal(JsonValueKind.Null, idle.GetProperty("expiresAt").ValueKind);

        using var start = new HttpRequestMessage(HttpMethod.Post, StagingTestSessionEndpoints.Path);
        start.Headers.Add("Origin", "https://staging.example.test");
        using var response = await client.SendAsync(start, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.Equal(JsonValueKind.String, (await response.Content.ReadFromJsonAsync<JsonElement>(token)).GetProperty("expiresAt").ValueKind);
    }

    [Fact]
    public async Task ProductionCannotEnableSessionsThroughDisplayNameOrFeatureFlag()
    {
        await using var factory = CreateFactory("Production");
        using var client = factory.CreateClient();
        var token = TestContext.Current.CancellationToken;

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(StagingTestSessionEndpoints.Path, token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsync(StagingTestSessionEndpoints.CiPath, null, token)).StatusCode);
        var metadata = await client.GetFromJsonAsync<JsonElement>("/app/metadata", token);
        Assert.False(metadata.GetProperty("stagingTestSessionsEnabled").GetBoolean());
    }

    private static Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> CreateFactory(string environment) =>
        new GlovellyApiFactory().WithEnvironment(environment).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("App:PublicBaseUrl", "https://staging.example.test");
            builder.UseSetting("App:DeploymentName", "Staging");
            builder.UseSetting("StagingTestSessions:Enabled", "true");
            builder.UseSetting("StagingTestSessions:Bucket", "fake-bucket");
            builder.UseSetting("StagingTestSessions:CiSubject", "fake-subject");
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IStagingTestWindowStore>();
                services.AddSingleton<IStagingTestWindowStore, WindowStore>();
            });
        });

    private sealed class WindowStore : IStagingTestWindowStore
    {
        private StoredStagingTestWindow? _window;

        public Task<StoredStagingTestWindow?> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(_window);

        public Task<bool> TryWriteAsync(StagingTestWindow window, long expectedGeneration, CancellationToken cancellationToken)
        {
            _window = new StoredStagingTestWindow(window, expectedGeneration + 1);
            return Task.FromResult(true);
        }
    }
}
