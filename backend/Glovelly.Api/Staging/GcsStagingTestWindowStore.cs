using System.Net;
using System.Text.Json;
using Google;
using Google.Cloud.Storage.V1;

namespace Glovelly.Api.Staging;

internal sealed class GcsStagingTestWindowStore(StorageClient storage, string bucket) : IStagingTestWindowStore
{
    private const string Key = "staging-test-session.json";

    public async Task<StoredStagingTestWindow?> ReadAsync(CancellationToken cancellationToken)
    {
        using var content = new MemoryStream();
        Google.Apis.Storage.v1.Data.Object metadata;
        try
        {
            metadata = await storage.GetObjectAsync(bucket, Key, cancellationToken: cancellationToken);
        }
        catch (GoogleApiException exception) when (exception.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        await storage.DownloadObjectAsync(bucket, Key, content,
            new DownloadObjectOptions { Generation = metadata.Generation }, cancellationToken: cancellationToken);
        content.Position = 0;
        var window = await JsonSerializer.DeserializeAsync<StagingTestWindow>(content, cancellationToken: cancellationToken)
            ?? throw new JsonException("The staging test session record is empty.");
        return new StoredStagingTestWindow(window, metadata.Generation.GetValueOrDefault());
    }

    public async Task<bool> TryWriteAsync(StagingTestWindow window, long expectedGeneration, CancellationToken cancellationToken)
    {
        using var content = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(window));
        try
        {
            await storage.UploadObjectAsync(bucket, Key, "application/json", content,
                new UploadObjectOptions { IfGenerationMatch = expectedGeneration }, cancellationToken: cancellationToken);
            return true;
        }
        catch (GoogleApiException exception) when (exception.HttpStatusCode == HttpStatusCode.PreconditionFailed)
        {
            return false;
        }
    }
}
