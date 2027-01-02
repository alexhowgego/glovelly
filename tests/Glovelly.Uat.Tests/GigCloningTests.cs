using Microsoft.Playwright;
using System.Text.Json;
using Xunit;

namespace Glovelly.Uat.Tests;

public sealed class GigCloningTests : InvoiceUatTestBase
{
    [Theory]
    [InlineData("Confirmed", false)]
    [InlineData("Completed", false)]
    [InlineData("Cancelled", false)]
    [InlineData("Draft", false)]
    [InlineData("Confirmed", true)]
    public Task CloningGig_CreatesDraftWithConfirmedTitleAndDate(string sourceStatus, bool editOptionsOnMobile) => RunWithDiagnosticsAsync(
        nameof(CloningGig_CreatesDraftWithConfirmedTitleAndDate),
        async () =>
        {
            var runId = CreateRunId();
            var clientName = $"{runId} Clone Client";
            var gigTitle = $"{runId} {sourceStatus} Source Gig";
            var sourceDate = DateTime.UtcNow.AddDays(14);
            var originalDate = sourceDate.ToString("yyyy-MM-dd");
            var expectedDate = editOptionsOnMobile ? sourceDate.AddDays(7).ToString("yyyy-MM-dd") : originalDate;
            var expectedTitle = editOptionsOnMobile ? $"{runId} Renamed Draft" : gigTitle;

            await AuthenticateWithUatSecretAsync();
            await CreateClientAsync(clientName);
            await CreateGigAsync(clientName, gigTitle, originalDate, status: sourceStatus);

            var cloneRequests = 0;
            Page.Request += (_, request) =>
            {
                if (IsGigCreate(request)) Interlocked.Increment(ref cloneRequests);
            };
            if (editOptionsOnMobile)
                await Page.SetViewportSizeAsync(390, 844);

            var openClone = Page.GetByRole(AriaRole.Button, new() { Name = "Clone gig", Exact = true });
            var dialog = Page.GetByRole(AriaRole.Dialog, new() { Name = "Clone gig", Exact = true });
            var title = dialog.GetByLabel("New gig title");
            var date = dialog.GetByLabel("New gig date");
            var confirm = dialog.GetByRole(AriaRole.Button, new() { Name = "Clone gig", Exact = true });
            await openClone.ClickAsync();
            await Assertions.Expect(title).ToHaveValueAsync(gigTitle);
            await Assertions.Expect(date).ToHaveValueAsync(originalDate);
            await Assertions.Expect(dialog.GetByRole(AriaRole.Checkbox)).ToHaveCountAsync(0);

            if (editOptionsOnMobile)
            {
                await title.FillAsync(expectedTitle);
                await date.FillAsync(expectedDate);
                await dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel", Exact = true }).ClickAsync();
                await Assertions.Expect(dialog).ToBeHiddenAsync();
                await Assertions.Expect(openClone).ToBeFocusedAsync();
                await Assertions.Expect(Page.GetByTestId("gig-form")).ToBeHiddenAsync();
                Assert.Equal(0, Volatile.Read(ref cloneRequests));

                await openClone.ClickAsync();
                await Assertions.Expect(title).ToHaveValueAsync(gigTitle);
                await Assertions.Expect(date).ToHaveValueAsync(originalDate);
                await title.FillAsync("   ");
                await confirm.ClickAsync();
                await Assertions.Expect(title).ToBeFocusedAsync();
                Assert.Equal(0, Volatile.Read(ref cloneRequests));

                await title.FillAsync($"  {expectedTitle}  ");
                await date.FillAsync(expectedDate);
            }

            var response = await Page.RunAndWaitForResponseAsync(
                () => confirm.ClickAsync(),
                value => IsGigCreate(value.Request));

            Assert.True(response.Ok, $"Expected gig clone to succeed, got HTTP {response.Status} for {response.Url}.");
            using var payload = JsonDocument.Parse(await response.TextAsync());
            var clonedGig = payload.RootElement;
            Assert.Equal("Draft", clonedGig.GetProperty("status").GetString());
            Assert.Equal(expectedTitle, clonedGig.GetProperty("title").GetString());
            Assert.Equal(expectedDate, clonedGig.GetProperty("date").GetString());
            await Assertions.Expect(Page.GetByTestId("gig-form")).ToBeVisibleAsync();
            await Assertions.Expect(Page.GetByTestId("gig-status-select")).ToHaveValueAsync("Draft");
            await Assertions.Expect(Page.GetByTestId("gig-title-input")).ToHaveValueAsync(expectedTitle);
            await Assertions.Expect(Page.GetByTestId("gig-date-input")).ToHaveValueAsync(expectedDate);
            Assert.Equal(1, Volatile.Read(ref cloneRequests));
        });

    private static bool IsGigCreate(IRequest request) =>
        request.Method == "POST" && new Uri(request.Url).AbsolutePath == "/gigs";
}
