using System.Net;
using System.Text.Json;
using Advisor.Api;
using Xunit;

namespace Advisor.Api.Tests;

public sealed class HealthEndpointTests
{
    [Fact]
    public async Task Health_endpoint_responds_on_loopback_without_target_details()
    {
        await using var app = ApiApplication.Build(["--urls", "http://127.0.0.1:0"]);
        await app.StartAsync();
        try
        {
            Assert.Single(app.Urls);
            var address = app.Urls.First();
            Assert.StartsWith("http://127.0.0.1:", address, StringComparison.Ordinal);

            using var client = new HttpClient { BaseAddress = new Uri(address) };
            using var response = await client.GetAsync("/health");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var body = await response.Content.ReadAsStringAsync();
            using var document = JsonDocument.Parse(body);
            Assert.Equal("ok", document.RootElement.GetProperty("status").GetString());
            Assert.Equal("Advisor.Api", document.RootElement.GetProperty("service").GetString());
            Assert.DoesNotContain("connection", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("secret", body, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("password", body, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            await app.StopAsync();
        }
    }
}
