using System.Net;
using System.Net.Http.Json;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Glovelly.Api.Tests.Infrastructure;
using Glovelly.Api.Data;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Glovelly.Api.Tests;

public sealed class GigInvoiceGenerationTests : IClassFixture<GlovellyApiFactory>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _client;
    private readonly GlovellyApiFactory _factory;

    public GigInvoiceGenerationTests(GlovellyApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task GenerateInvoice_FractionalMileage_RoundsLinesAndAdjustmentCancelsExactly(int lineCount)
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var client = await db.Clients.FindAsync([TestData.FoxAndFinchId], TestContext.Current.CancellationToken);
            client!.MileageRate = 0.45m;
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        _factory.MileageEstimation.Result = Glovelly.Api.Services.MileageEstimateResult.Success(
            distanceMeters: 118.9m * 1609.344m,
            durationSeconds: 3600,
            originLabel: "BS1 1AA",
            destinationLabel: "Town Hall",
            provider: "test-routes",
            calculatedAtUtc: DateTimeOffset.UtcNow);

        var createResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Fractional mileage rounding",
            date = "2026-06-20",
            venue = "Town Hall",
            fee = 0m,
            travelMiles = 0m,
            wasDriving = true,
            status = 1,
        }, TestContext.Current.CancellationToken);
        createResponse.EnsureSuccessStatusCode();
        var gig = await createResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var gigId = gig.GetProperty("id").GetGuid();
        var estimateResponse = await _client.PostAsJsonAsync($"/gigs/{gigId}/mileage-estimate", new
        {
            originPostcode = "BS1 1AA",
            destination = "Town Hall",
            roundTrip = true,
        }, TestContext.Current.CancellationToken);
        estimateResponse.EnsureSuccessStatusCode();
        var estimate = await estimateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var miles = estimate.GetProperty("distanceMiles").GetDecimal();
        Assert.Equal(118.9m, miles);

        var saveResponse = await _client.PutAsJsonAsync($"/gigs/{gigId}", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Fractional mileage rounding",
            date = "2026-06-20",
            venue = "Town Hall",
            fee = 0m,
            travelMiles = miles,
            wasDriving = true,
            status = 1,
        }, TestContext.Current.CancellationToken);
        saveResponse.EnsureSuccessStatusCode();
        var generateResponse = await _client.PostAsync($"/gigs/{gigId}/generate-invoice", null, TestContext.Current.CancellationToken);
        generateResponse.EnsureSuccessStatusCode();
        var invoice = await generateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var invoiceId = invoice.GetProperty("id").GetGuid();
        var mileage = Assert.Single(invoice.GetProperty("lines").EnumerateArray());
        Assert.Equal(miles, mileage.GetProperty("quantity").GetDecimal());
        Assert.Equal(0.45m, mileage.GetProperty("unitPrice").GetDecimal());
        Assert.Equal(53.51m, mileage.GetProperty("lineTotal").GetDecimal());

        if (lineCount == 2)
        {
            var lineResponse = await _client.PostAsJsonAsync("/invoice-lines", new
            {
                invoiceId,
                sortOrder = 10,
                type = "Mileage",
                description = "Additional fractional mileage",
                quantity = miles,
                unitPrice = 0.45m,
            }, TestContext.Current.CancellationToken);
            lineResponse.EnsureSuccessStatusCode();
            var regenerateResponse = await _client.PostAsync($"/invoices/{invoiceId}/regenerate-pdf", null, TestContext.Current.CancellationToken);
            regenerateResponse.EnsureSuccessStatusCode();
            invoice = await regenerateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        }

        Assert.Equal(53.51m * lineCount, invoice.GetProperty("total").GetDecimal());
        var pdfBytes = await _client.GetByteArrayAsync($"/invoices/{invoiceId}/pdf", TestContext.Current.CancellationToken);
        var pdfText = Encoding.ASCII.GetString(pdfBytes);
        Assert.Contains("GBP 53.51", pdfText);
        Assert.Contains("(DRAFT)", pdfText);
        Assert.Contains($"GBP {(53.51m * lineCount).ToString("0.00", CultureInfo.InvariantCulture)}", pdfText);

        var adjustmentResponse = await _client.PostAsJsonAsync($"/invoices/{invoiceId}/adjustments", new
        {
            amount = -invoice.GetProperty("total").GetDecimal(),
            reason = "Cancel displayed total",
        }, TestContext.Current.CancellationToken);
        adjustmentResponse.EnsureSuccessStatusCode();
        var adjusted = await adjustmentResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.Equal(0m, adjusted.GetProperty("total").GetDecimal());
        Assert.Equal(0m, adjusted.GetProperty("lines").EnumerateArray().Sum(line => line.GetProperty("lineTotal").GetDecimal()));
        var adjustedPdf = Encoding.ASCII.GetString(await _client.GetByteArrayAsync($"/invoices/{invoiceId}/pdf", TestContext.Current.CancellationToken));
        Assert.Contains("GBP 0.00", adjustedPdf);
        Assert.Contains("(DRAFT)", adjustedPdf);
        Assert.DoesNotContain("GBP -0.01", adjustedPdf);
        var refreshedGig = await _client.GetFromJsonAsync<JsonElement>($"/gigs/{gigId}", TestContext.Current.CancellationToken);
        Assert.Equal(miles, refreshedGig.GetProperty("travelMiles").GetDecimal());
    }

    [Fact]
    public async Task GenerateInvoice_FromGig_CreatesInvoiceLinesPdfAndGigLink()
    {
        var sellerProfileResponse = await _client.PutAsJsonAsync("/seller-profile", new
        {
            sellerName = "Glovelly Music Ltd",
            addressLine1 = "1 Chapel Street",
            city = "Manchester",
            country = "United Kingdom",
            email = "accounts@glovelly.test",
            accountName = "Glovelly Music Ltd",
            sortCode = "12-34-56",
            accountNumber = "12345678",
            paymentReferenceNote = "Use the invoice number as your reference.",
        }, TestContext.Current.CancellationToken);
        sellerProfileResponse.EnsureSuccessStatusCode();

        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "One-off corporate booking",
            date = "2026-06-20",
            venue = "King's House",
            fee = 500.00m,
            travelMiles = 15.5m,
            passengerCount = 1,
            notes = "Invoice generation flow",
            wasDriving = true,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);

        createGigResponse.EnsureSuccessStatusCode();

        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var gigId = createdGig.GetProperty("id").GetGuid();

        var generateResponse = await _client.PostAsync($"/gigs/{gigId}/generate-invoice", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, generateResponse.StatusCode);

        var invoice = await generateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        Assert.Equal("Draft", invoice.GetProperty("status").GetString());
        Assert.Equal(TestData.FoxAndFinchId, invoice.GetProperty("clientId").GetGuid());
        Assert.Equal("In respect of One-off corporate booking at King's House on 2026-06-20.", invoice.GetProperty("description").GetString());
        Assert.False(string.IsNullOrWhiteSpace(invoice.GetProperty("invoiceNumber").GetString()));
        Assert.False(invoice.TryGetProperty("pdfBlob", out _));
        Assert.Contains(
            $"users/{TestAuthContext.UserId:N}/",
            invoice.GetProperty("pdfStorageKey").GetString());
        Assert.Contains(
            $"/invoices/{invoice.GetProperty("id").GetGuid():D}/generations/",
            invoice.GetProperty("pdfStorageKey").GetString());
        Assert.Equal("application/pdf", invoice.GetProperty("pdfContentType").GetString());
        Assert.True(invoice.GetProperty("pdfSizeBytes").GetInt64() > 0);
        Assert.Equal(JsonValueKind.String, invoice.GetProperty("pdfGeneratedAt").ValueKind);
        Assert.Equal("Current", invoice.GetProperty("documentState").GetString());
        Assert.Equal(
            invoice.GetProperty("documentRevision").GetInt32(),
            invoice.GetProperty("pdfDocumentRevision").GetInt32());
        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(today, invoice.GetProperty("invoiceDate").GetString());
        Assert.Equal(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            invoice.GetProperty("dueDate").GetString());

        var lines = invoice.GetProperty("lines").EnumerateArray().OrderBy(line => line.GetProperty("sortOrder").GetInt32()).ToArray();
        Assert.Equal(3, lines.Length);

        Assert.Equal("PerformanceFee", lines[0].GetProperty("type").GetString());
        Assert.Equal(500.00m, lines[0].GetProperty("lineTotal").GetDecimal());
        Assert.Equal("Mileage", lines[1].GetProperty("type").GetString());
        Assert.Equal(15.5m, lines[1].GetProperty("quantity").GetDecimal());
        Assert.Equal("PassengerMileage", lines[2].GetProperty("type").GetString());
        Assert.Equal(15.5m, lines[2].GetProperty("quantity").GetDecimal());
        Assert.Equal(510.39m, invoice.GetProperty("total").GetDecimal());

        var refreshedGigResponse = await _client.GetAsync($"/gigs/{gigId}", TestContext.Current.CancellationToken);
        refreshedGigResponse.EnsureSuccessStatusCode();

        var refreshedGig = await refreshedGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.Equal(invoice.GetProperty("id").GetGuid(), refreshedGig.GetProperty("invoiceId").GetGuid());
        Assert.True(refreshedGig.GetProperty("isInvoiced").GetBoolean());
        Assert.False(string.IsNullOrWhiteSpace(refreshedGig.GetProperty("invoicedAt").GetString()));

        var pdfResponse = await _client.GetAsync($"/invoices/{invoice.GetProperty("id").GetGuid()}/pdf", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
        Assert.Equal("application/pdf", pdfResponse.Content.Headers.ContentType?.MediaType);
        Assert.Equal(
            $"{invoice.GetProperty("invoiceNumber").GetString()}.pdf",
            pdfResponse.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var pdfBytes = await pdfResponse.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        Assert.True(pdfBytes.Length > 0);

        var pdfText = Encoding.ASCII.GetString(pdfBytes);
        Assert.Contains("Invoice", pdfText);
        Assert.Contains("(DRAFT)", pdfText);
        Assert.Contains("Bill to", pdfText);
        Assert.Contains("Description", pdfText);
        Assert.Contains("Qty", pdfText);
        Assert.Contains("Rate", pdfText);
        Assert.Contains("Amount", pdfText);
        Assert.Contains("Total due", pdfText);
        Assert.Contains("Payment details", pdfText);
        Assert.Contains("Glovelly Music Ltd", pdfText);
        Assert.Contains("Account number: 12345678", pdfText);
        Assert.Contains("Payment note: Use the invoice number as your reference.", pdfText);
        Assert.Contains("Performance fee for One-off corporate booking", pdfText);
        Assert.Contains(
            $"GBP {invoice.GetProperty("total").GetDecimal().ToString("0.00", CultureInfo.InvariantCulture)}",
            pdfText);
    }

    [Fact]
    public async Task GenerateIssueAndRegenerateInvoice_PreservesSupportedPdfText()
    {
        const string title = "Winter Concert — Late Set";
        const string venue = "Cafe\u0301 (East) \\ 東京 £25";
        var token = TestContext.Current.CancellationToken;
        var createResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title,
            date = "2026-06-20",
            venue,
            fee = 100m,
            status = 1,
        }, token);
        createResponse.EnsureSuccessStatusCode();
        var gig = await createResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, token);
        var gigId = gig.GetProperty("id").GetGuid();

        var generateResponse = await _client.PostAsync($"/gigs/{gigId}/generate-invoice", null, token);
        Assert.Equal(HttpStatusCode.Created, generateResponse.StatusCode);
        var invoice = await generateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, token);
        var invoiceId = invoice.GetProperty("id").GetGuid();

        Assert.Contains($"{title} at {venue}", invoice.GetProperty("description").GetString());
        Assert.Contains("(DRAFT)", await AssertPdfTextAsync());

        var issueResponse = await _client.PutAsJsonAsync($"/invoices/{invoiceId}/status", new { status = "Issued" }, token);
        issueResponse.EnsureSuccessStatusCode();
        var issued = await issueResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, token);
        Assert.DoesNotContain("(DRAFT)", await AssertPdfTextAsync());

        var regenerateResponse = await _client.PostAsync($"/invoices/{invoiceId}/regenerate-pdf", null, token);
        regenerateResponse.EnsureSuccessStatusCode();
        var regenerated = await regenerateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, token);
        Assert.Equal("Current", regenerated.GetProperty("documentState").GetString());
        Assert.NotEqual(issued.GetProperty("pdfStorageKey").GetString(), regenerated.GetProperty("pdfStorageKey").GetString());
        Assert.DoesNotContain("(DRAFT)", await AssertPdfTextAsync());

        var storedGig = await _client.GetFromJsonAsync<JsonElement>($"/gigs/{gigId}", JsonOptions, token);
        Assert.Equal(title, storedGig.GetProperty("title").GetString());
        Assert.Equal(venue, storedGig.GetProperty("venue").GetString());

        async Task<string> AssertPdfTextAsync()
        {
            var pdfBytes = await _client.GetByteArrayAsync($"/invoices/{invoiceId}/pdf", token);
            var pdfText = Encoding.ASCII.GetString(pdfBytes);
            Assert.Contains("/BaseFont /Helvetica /Encoding /WinAnsiEncoding", pdfText);
            Assert.Contains("/BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding", pdfText);
            Assert.Contains(@"(In respect of Winter Concert \227 Late Set at Caf\351 \(East\) \\ ?? \24325", pdfText);
            Assert.Contains(@"(Performance fee for Winter Concert \227 Late Set", pdfText);
            return pdfText;
        }
    }

    [Fact]
    public async Task GenerateInvoice_FromGig_WhenAlreadyInvoiced_ReturnsConflict()
    {
        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Already linked booking",
            date = "2026-06-21",
            venue = "Town Hall",
            fee = 280.00m,
            travelMiles = 0m,
            notes = "First invoice should win",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);

        createGigResponse.EnsureSuccessStatusCode();

        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var gigId = createdGig.GetProperty("id").GetGuid();

        var firstResponse = await _client.PostAsync($"/gigs/{gigId}/generate-invoice", content: null, TestContext.Current.CancellationToken);
        firstResponse.EnsureSuccessStatusCode();

        var duplicateResponse = await _client.PostAsync($"/gigs/{gigId}/generate-invoice", content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Conflict, duplicateResponse.StatusCode);

        var conflict = await duplicateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.Equal("This gig has already been invoiced.", conflict.GetProperty("message").GetString());
        Assert.Equal(JsonValueKind.String, conflict.GetProperty("invoiceId").ValueKind);
    }

    [Fact]
    public async Task GenerateInvoice_FromGig_UsesUserDefaultPaymentWindow()
    {
        var updateSettingsResponse = await _client.PutAsJsonAsync("/auth/me/settings", new
        {
            displayName = "Test Admin",
            mileageRate = 0.45m,
            passengerMileageRate = 0.10m,
            defaultPaymentWindowDays = 30,
            invoiceFilenamePattern = "{InvoiceNumber}",
            invoiceReplyToEmail = (string?)null,
        }, TestContext.Current.CancellationToken);
        updateSettingsResponse.EnsureSuccessStatusCode();

        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Payment window booking",
            date = "2026-06-21",
            venue = "The Hall",
            fee = 300.00m,
            travelMiles = 0m,
            passengerCount = 0,
            notes = "",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        createGigResponse.EnsureSuccessStatusCode();

        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var generateResponse = await _client.PostAsync(
            $"/gigs/{createdGig.GetProperty("id").GetGuid()}/generate-invoice",
            content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, generateResponse.StatusCode);

        var invoice = await generateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var expectedInvoiceDate = DateOnly.FromDateTime(DateTime.UtcNow);
        Assert.Equal(
            expectedInvoiceDate.AddDays(30).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            invoice.GetProperty("dueDate").GetString());
    }

    [Fact]
    public async Task GenerateInvoice_FromGig_UsesAppMileageDefaultsWhenUserAndClientRatesAreMissing()
    {
        var updateSettingsResponse = await _client.PutAsJsonAsync("/auth/me/settings", new
        {
            displayName = "Test Admin",
            mileageRate = (decimal?)null,
            passengerMileageRate = (decimal?)null,
            defaultPaymentWindowDays = 14,
            invoiceFilenamePattern = "{InvoiceNumber}",
            invoiceReplyToEmail = (string?)null,
        }, TestContext.Current.CancellationToken);
        updateSettingsResponse.EnsureSuccessStatusCode();

        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.RiversideId,
            title = "Default mileage booking",
            date = "2026-06-22",
            venue = "River Room",
            fee = 200.00m,
            travelMiles = 8.00m,
            passengerCount = 1,
            notes = "Uses app fallback rates",
            wasDriving = true,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        createGigResponse.EnsureSuccessStatusCode();

        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var generateResponse = await _client.PostAsync(
            $"/gigs/{createdGig.GetProperty("id").GetGuid()}/generate-invoice",
            content: null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, generateResponse.StatusCode);

        var invoice = await generateResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var lines = invoice.GetProperty("lines").EnumerateArray().OrderBy(line => line.GetProperty("sortOrder").GetInt32()).ToArray();

        Assert.Equal(3, lines.Length);
        Assert.Equal("PerformanceFee", lines[0].GetProperty("type").GetString());
        Assert.Equal(200.00m, lines[0].GetProperty("lineTotal").GetDecimal());

        Assert.Equal("Mileage", lines[1].GetProperty("type").GetString());
        Assert.Equal(8.00m, lines[1].GetProperty("quantity").GetDecimal());
        Assert.Equal(0.45m, lines[1].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(3.60m, lines[1].GetProperty("lineTotal").GetDecimal());

        Assert.Equal("PassengerMileage", lines[2].GetProperty("type").GetString());
        Assert.Equal(8.00m, lines[2].GetProperty("quantity").GetDecimal());
        Assert.Equal(0.10m, lines[2].GetProperty("unitPrice").GetDecimal());
        Assert.Equal(0.80m, lines[2].GetProperty("lineTotal").GetDecimal());

        Assert.Equal(204.40m, invoice.GetProperty("total").GetDecimal());
    }

    [Fact]
    public async Task GenerateInvoice_FromSelectedGigs_CreatesCombinedInvoiceOrderedByDate()
    {
        var firstGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Second date gig",
            date = "2026-05-20",
            venue = "Bridge Hall",
            fee = 200.00m,
            travelMiles = 0m,
            notes = "Later in month",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        firstGigResponse.EnsureSuccessStatusCode();
        var firstGig = await firstGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var secondGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "First date gig",
            date = "2026-05-10",
            venue = "Park Room",
            fee = 300.00m,
            travelMiles = 0m,
            notes = "Earlier in month",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        secondGigResponse.EnsureSuccessStatusCode();
        var secondGig = await secondGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var response = await _client.PostAsJsonAsync("/gigs/generate-invoice", new
        {
            gigIds = new[]
            {
                firstGig.GetProperty("id").GetGuid(),
                secondGig.GetProperty("id").GetGuid(),
            }
        }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var invoice = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        Assert.Equal(today, invoice.GetProperty("invoiceDate").GetString());
        Assert.Equal(
            DateOnly.FromDateTime(DateTime.UtcNow).AddDays(14).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            invoice.GetProperty("dueDate").GetString());
        Assert.Equal("Current", invoice.GetProperty("documentState").GetString());
        Assert.Equal(
            invoice.GetProperty("documentRevision").GetInt32(),
            invoice.GetProperty("pdfDocumentRevision").GetInt32());

        var lines = invoice.GetProperty("lines").EnumerateArray().OrderBy(line => line.GetProperty("sortOrder").GetInt32()).ToArray();
        Assert.Equal(2, lines.Length);
        Assert.Equal(1, lines[0].GetProperty("sortOrder").GetInt32());
        Assert.Equal(2, lines[1].GetProperty("sortOrder").GetInt32());
        Assert.Contains("First date gig (2026-05-10)", lines[0].GetProperty("description").GetString());
        Assert.Contains("Second date gig (2026-05-20)", lines[1].GetProperty("description").GetString());

        var invoiceId = invoice.GetProperty("id").GetGuid();
        foreach (var gigId in new[] { firstGig.GetProperty("id").GetGuid(), secondGig.GetProperty("id").GetGuid() })
        {
            var gigResponse = await _client.GetAsync($"/gigs/{gigId}", TestContext.Current.CancellationToken);
            gigResponse.EnsureSuccessStatusCode();
            var refreshedGig = await gigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
            Assert.Equal(invoiceId, refreshedGig.GetProperty("invoiceId").GetGuid());
        }

        var pdfResponse = await _client.GetAsync($"/invoices/{invoiceId}/pdf", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);

        var pdfText = Encoding.ASCII.GetString(await pdfResponse.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        Assert.Contains("Description", pdfText);
        Assert.Contains("Qty", pdfText);
        Assert.Contains("Rate", pdfText);
        Assert.Contains("Amount", pdfText);
        Assert.Contains(@"First date gig \(2026-05-10\)", pdfText);
        Assert.Contains("(DRAFT)", pdfText);
        Assert.Contains(@"Second date gig \(2026-05-20\)", pdfText);
    }

    [Fact]
    public async Task Redraft_AfterLinkingGigsToDraftInvoice_RegeneratesDownloadablePdf()
    {
        var firstGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Monthly draft first gig",
            date = "2026-05-12",
            venue = "Park Room",
            fee = 300.00m,
            travelMiles = 0m,
            notes = "First monthly draft line",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        firstGigResponse.EnsureSuccessStatusCode();
        var firstGig = await firstGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var secondGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Monthly draft second gig",
            date = "2026-05-18",
            venue = "Bridge Hall",
            fee = 200.00m,
            travelMiles = 0m,
            notes = "Second monthly draft line",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        secondGigResponse.EnsureSuccessStatusCode();
        var secondGig = await secondGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var createInvoiceResponse = await _client.PostAsJsonAsync("/invoices", new
        {
            invoiceNumber = "GLV-MONTHLY-TEST",
            clientId = TestData.FoxAndFinchId,
            status = "Draft",
            description = "Monthly invoice for 2026-05.",
        }, TestContext.Current.CancellationToken);
        createInvoiceResponse.EnsureSuccessStatusCode();
        var createdInvoice = await createInvoiceResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var invoiceId = createdInvoice.GetProperty("id").GetGuid();

        foreach (var gig in new[] { firstGig, secondGig })
        {
            var linkResponse = await _client.PutAsJsonAsync($"/gigs/{gig.GetProperty("id").GetGuid()}", new
            {
                clientId = TestData.FoxAndFinchId,
                title = gig.GetProperty("title").GetString(),
                date = gig.GetProperty("date").GetString(),
                venue = gig.GetProperty("venue").GetString(),
                fee = gig.GetProperty("fee").GetDecimal(),
                travelMiles = gig.GetProperty("travelMiles").GetDecimal(),
                passengerCount = 0,
                notes = gig.GetProperty("notes").GetString(),
                wasDriving = gig.GetProperty("wasDriving").GetBoolean(),
                status = gig.GetProperty("status").GetString(),
                invoiceId,
                expenses = Array.Empty<object>(),
                invoicedAt = (string?)null,
            }, TestContext.Current.CancellationToken);
            linkResponse.EnsureSuccessStatusCode();
        }

        var redraftResponse = await _client.PostAsync($"/invoices/{invoiceId}/redraft", null, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, redraftResponse.StatusCode);
        var redraftedInvoice = await redraftResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.False(redraftedInvoice.TryGetProperty("pdfBlob", out _));
        Assert.Equal("application/pdf", redraftedInvoice.GetProperty("pdfContentType").GetString());
        Assert.True(redraftedInvoice.GetProperty("pdfSizeBytes").GetInt64() > 0);
        Assert.Equal(2, redraftedInvoice.GetProperty("lines").GetArrayLength());
        var lines = redraftedInvoice.GetProperty("lines").EnumerateArray().ToArray();
        Assert.Contains(lines, line => line.GetProperty("description").GetString()!.Contains("Monthly draft first gig"));
        Assert.Contains(lines, line => line.GetProperty("description").GetString()!.Contains("Monthly draft second gig"));

        var pdfResponse = await _client.GetAsync($"/invoices/{invoiceId}/pdf", TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
        Assert.Contains("(DRAFT)", Encoding.ASCII.GetString(
            await pdfResponse.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task GenerateInvoice_FromSelectedGigs_WhenDifferentClients_ReturnsValidationError()
    {
        var foxGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Fox gig",
            date = "2026-06-01",
            venue = "Venue A",
            fee = 100.00m,
            travelMiles = 0m,
            notes = "Fox notes",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        foxGigResponse.EnsureSuccessStatusCode();
        var foxGig = await foxGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var riversideGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.RiversideId,
            title = "Riverside gig",
            date = "2026-06-02",
            venue = "Venue B",
            fee = 120.00m,
            travelMiles = 0m,
            notes = "Riverside notes",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        riversideGigResponse.EnsureSuccessStatusCode();
        var riversideGig = await riversideGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var response = await _client.PostAsJsonAsync("/gigs/generate-invoice", new
        {
            gigIds = new[]
            {
                foxGig.GetProperty("id").GetGuid(),
                riversideGig.GetProperty("id").GetGuid(),
            }
        }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        Assert.Equal("Selected gigs must all belong to the same client.", problem.GetProperty("errors").GetProperty("gigIds")[0].GetString());
    }

    [Fact]
    public async Task DownloadMonthlyInvoicePdf_WithMonthTokens_UsesInvoicedMonth()
    {
        var updateClientResponse = await _client.PutAsJsonAsync($"/clients/{TestData.FoxAndFinchId}", new
        {
            id = TestData.FoxAndFinchId,
            name = "Fox & Finch Events",
            email = "bookings@foxandfinch.co.uk",
            billingAddress = new
            {
                line1 = "12 Chapel Street",
                city = "Manchester",
                stateOrCounty = "Greater Manchester",
                postalCode = "M3 5JZ",
                country = "United Kingdom",
            },
            mileageRate = 0.52m,
            passengerMileageRate = 0.15m,
            invoiceFilenamePattern = "{ClientName} {MonthName} {Year} {InvoiceNumber}",
        }, TestContext.Current.CancellationToken);
        updateClientResponse.EnsureSuccessStatusCode();

        var createInvoiceResponse = await _client.PostAsJsonAsync("/invoices", new
        {
            invoiceNumber = "GLV-MONTHLY-PERIOD",
            clientId = TestData.FoxAndFinchId,
            status = "Draft",
            description = "Monthly invoice for 2026-02.",
        }, TestContext.Current.CancellationToken);
        createInvoiceResponse.EnsureSuccessStatusCode();

        var createdInvoice = await createInvoiceResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var invoiceId = createdInvoice.GetProperty("id").GetGuid();

        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "February monthly booking",
            date = "2026-02-14",
            venue = "Winter Hall",
            fee = 250.00m,
            travelMiles = 0m,
            notes = "February monthly period",
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        createGigResponse.EnsureSuccessStatusCode();
        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var linkGigResponse = await _client.PutAsJsonAsync($"/gigs/{createdGig.GetProperty("id").GetGuid()}", new
        {
            clientId = TestData.FoxAndFinchId,
            title = createdGig.GetProperty("title").GetString(),
            date = createdGig.GetProperty("date").GetString(),
            venue = createdGig.GetProperty("venue").GetString(),
            fee = createdGig.GetProperty("fee").GetDecimal(),
            travelMiles = createdGig.GetProperty("travelMiles").GetDecimal(),
            passengerCount = 0,
            notes = createdGig.GetProperty("notes").GetString(),
            wasDriving = createdGig.GetProperty("wasDriving").GetBoolean(),
            status = createdGig.GetProperty("status").GetString(),
            invoiceId,
            expenses = Array.Empty<object>(),
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        linkGigResponse.EnsureSuccessStatusCode();

        var redraftResponse = await _client.PostAsync($"/invoices/{invoiceId}/redraft", null, TestContext.Current.CancellationToken);
        redraftResponse.EnsureSuccessStatusCode();

        var pdfResponse = await _client.GetAsync($"/invoices/{invoiceId}/pdf", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, pdfResponse.StatusCode);
        Assert.Equal(
            "Fox & Finch Events February 2026 GLV-MONTHLY-PERIOD.pdf",
            pdfResponse.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
    }

    [Fact]
    public async Task DownloadInvoicePdf_WithClientFilenamePattern_UsesResolvedSanitizedFilename()
    {
        var sellerProfileResponse = await _client.PutAsJsonAsync("/seller-profile", new
        {
            sellerName = "Glovelly Music Ltd",
            addressLine1 = "1 Chapel Street",
            city = "Manchester",
            country = "United Kingdom",
            email = "accounts@glovelly.test",
            accountName = "Glovelly Music Ltd",
            sortCode = "12-34-56",
            accountNumber = "12345678",
        }, TestContext.Current.CancellationToken);
        sellerProfileResponse.EnsureSuccessStatusCode();

        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.FoxAndFinchId,
            title = "Filename pattern booking",
            date = "2026-04-20",
            venue = "Albert Hall",
            fee = 250.00m,
            travelMiles = 0m,
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        createGigResponse.EnsureSuccessStatusCode();

        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var generateInvoiceResponse = await _client.PostAsync(
            $"/gigs/{createdGig.GetProperty("id").GetGuid()}/generate-invoice",
            content: null, TestContext.Current.CancellationToken);
        generateInvoiceResponse.EnsureSuccessStatusCode();

        var generatedInvoice = await generateInvoiceResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);

        var updateClientResponse = await _client.PutAsJsonAsync($"/clients/{TestData.FoxAndFinchId}", new
        {
            id = TestData.FoxAndFinchId,
            name = "Fox & Finch Events",
            email = "bookings@foxandfinch.co.uk",
            billingAddress = new
            {
                line1 = "12 Chapel Street",
                city = "Manchester",
                stateOrCounty = "Greater Manchester",
                postalCode = "M3 5JZ",
                country = "United Kingdom",
            },
            mileageRate = 0.52m,
            passengerMileageRate = 0.15m,
            invoiceFilenamePattern = "{ClientName}: {MonthName} {Year} {InvoiceNumber}",
        }, TestContext.Current.CancellationToken);
        updateClientResponse.EnsureSuccessStatusCode();

        var response = await _client.GetAsync($"/invoices/{generatedInvoice.GetProperty("id").GetGuid()}/pdf", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $"Fox & Finch Events- April 2026 {generatedInvoice.GetProperty("invoiceNumber").GetString()}.pdf",
            response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
    }

    [Fact]
    public async Task DownloadInvoicePdf_WithoutClientPattern_UsesUserDefaultFilenamePattern()
    {
        var sellerProfileResponse = await _client.PutAsJsonAsync("/seller-profile", new
        {
            sellerName = "Glovelly Music Ltd",
            addressLine1 = "1 Chapel Street",
            city = "Manchester",
            country = "United Kingdom",
            email = "accounts@glovelly.test",
            accountName = "Glovelly Music Ltd",
            sortCode = "12-34-56",
            accountNumber = "12345678",
        }, TestContext.Current.CancellationToken);
        sellerProfileResponse.EnsureSuccessStatusCode();

        var updateUserSettingsResponse = await _client.PutAsJsonAsync("/auth/me/settings", new
        {
            displayName = "Test Admin",
            mileageRate = 0.45m,
            passengerMileageRate = 0.10m,
            invoiceFilenamePattern = "{MonthName} {Year} {InvoiceNumber}",
        }, TestContext.Current.CancellationToken);
        updateUserSettingsResponse.EnsureSuccessStatusCode();

        var createGigResponse = await _client.PostAsJsonAsync("/gigs", new
        {
            clientId = TestData.RiversideId,
            title = "User default filename booking",
            date = "2026-04-21",
            venue = "Riverside Hall",
            fee = 250.00m,
            travelMiles = 0m,
            wasDriving = false,
            status = 1,
            invoicedAt = (string?)null,
        }, TestContext.Current.CancellationToken);
        createGigResponse.EnsureSuccessStatusCode();

        var createdGig = await createGigResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var generateInvoiceResponse = await _client.PostAsync(
            $"/gigs/{createdGig.GetProperty("id").GetGuid()}/generate-invoice",
            content: null, TestContext.Current.CancellationToken);
        generateInvoiceResponse.EnsureSuccessStatusCode();

        var generatedInvoice = await generateInvoiceResponse.Content.ReadFromJsonAsync<JsonElement>(JsonOptions, TestContext.Current.CancellationToken);
        var response = await _client.GetAsync($"/invoices/{generatedInvoice.GetProperty("id").GetGuid()}/pdf", TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(
            $"April 2026 {generatedInvoice.GetProperty("invoiceNumber").GetString()}.pdf",
            response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
    }
}
