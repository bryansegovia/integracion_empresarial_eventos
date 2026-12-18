using WireMock.Server;
using WireMock.RequestBuilders;
using WireMock.ResponseBuilders;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using OpenTelemetry.Metrics;
using OpenTelemetry;
using Xunit;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using System.Security.Cryptography;
public class Reception
{
    [Fact]
    public async Task Intake()
    {
        await using var pg = new PostgreSqlBuilder("postgres:17-alpine").Build();
        var ct = TestContext.Current.CancellationToken;
        await pg.StartAsync(ct);
        var key = Guid.NewGuid().ToString();
        Environment.SetEnvironmentVariable("DB", pg.GetConnectionString());
        Environment.SetEnvironmentVariable("API_HASH", Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(key))));
        Environment.SetEnvironmentVariable("JWT_SECRET", Guid.NewGuid().ToString());
        Environment.SetEnvironmentVariable("ADMIN_PASSWORD", Guid.NewGuid() + "Test!");
        Environment.SetEnvironmentVariable("Sandbox", "true");
        Environment.SetEnvironmentVariable("TestMigration", "true");
        var viewerPassword = Guid.NewGuid() + "Viewer!";
        Environment.SetEnvironmentVariable("VIEWER_PASSWORD", viewerPassword);
        using var service = WireMockServer.Start();
        service.Given(Request.Create().WithPath("/health/live").UsingGet()).RespondWith(Response.Create().WithStatusCode(200));
        foreach (var endpoint in new[] { "/v1/traces", "/v1/metrics" })
            service.Given(Request.Create().WithPath(endpoint).UsingPost()).RespondWith(Response.Create().WithStatusCode(200).WithHeader("Content-Type", "application/x-protobuf"));
        Environment.SetEnvironmentVariable("Simulator", service.Url);
        Environment.SetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT", service.Url);
        Environment.SetEnvironmentVariable("OTEL_EXPORTER_OTLP_PROTOCOL", "http/protobuf");
        await using var host = new WebApplicationFactory<ApiMarker>();
        using var client = host.CreateClient();
        var url = "/api/v1/events";
        var evt = new { eventId = "one", eventType = "inventory.updated", schemaVersion = 1, source = "ecommerce", priority = "high", correlationId = "corr", occurredAt = DateTime.UtcNow, payload = new { productId = "A", quantity = 3 } };
        Assert.Equal(401, (int)(await client.PostAsJsonAsync(url, evt, ct)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Api-Key", key);
        Assert.Equal(400, (int)(await client.PostAsJsonAsync(url, evt with { priority = "bad" }, ct)).StatusCode);
        await using var listener = new Npgsql.NpgsqlConnection(pg.GetConnectionString());
        await listener.OpenAsync(ct);
        await using var listen = listener.CreateCommand();
        listen.CommandText = "LISTEN flow_changes";
        await listen.ExecuteNonQueryAsync(ct);
        var codes = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ => (int)(await client.PostAsJsonAsync(url, evt, ct)).StatusCode));
        Assert.True(await listener.WaitAsync(1500, ct));
        Assert.Single(codes, x => x == 202);
        Assert.Equal(5, codes.Count(x => x == 200));
        Assert.Equal(409, (int)(await client.PostAsJsonAsync(url, evt with { payload = new { productId = "A", quantity = 5 } }, ct)).StatusCode);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "viewer", password = viewerPassword }, ct);
        var body = await login.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        client.DefaultRequestHeaders.Authorization = new("Bearer", body.GetProperty("token").GetString());
        Assert.Equal(200, (int)(await client.GetAsync(url, ct)).StatusCode);
        Assert.Equal(403, (int)(await client.PostAsJsonAsync("/api/v1/simulations", new { count = 1, scenario = "Normal" }, ct)).StatusCode);
        Assert.Equal(403, (int)(await client.PatchAsJsonAsync("/api/v1/integrations/Billing/status", false, ct)).StatusCode);

        var admin = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "admin", password = Environment.GetEnvironmentVariable("ADMIN_PASSWORD") }, ct);
        var auth = await admin.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        client.DefaultRequestHeaders.Authorization = new("Bearer", auth.GetProperty("token").GetString());
        var start = await client.PostAsJsonAsync("/api/v1/simulations", new { count = 5, scenario = "Slow" }, ct);
        Assert.Equal(202, (int)start.StatusCode);
        var run = await start.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        var path = "/api/v1/simulations/" + run.GetProperty("id").GetString();
        Assert.Equal(200, (int)(await client.PostAsJsonAsync(path + "/cancel", new { }, ct)).StatusCode);
        var result = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(path + "/results", ct);
        Assert.True(result.GetProperty("cancelled").GetBoolean());
        Assert.Equal(0, result.GetProperty("accepted").GetInt32());
        var events = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(url, ct);
        Assert.Equal(1, events.GetArrayLength());

        var destination = new { id = "Returns", target = "Inventory", timeoutMs = 2500, types = new[] { "order.cancelled" } };
        var integrations = "/api/v1/integrations";
        Assert.Equal(400, (int)(await client.PostAsJsonAsync(integrations, destination with { target = "unknown" }, ct)).StatusCode);
        Assert.Equal(201, (int)(await client.PostAsJsonAsync(integrations, destination, ct)).StatusCode);
        Assert.Equal(409, (int)(await client.PostAsJsonAsync(integrations, destination, ct)).StatusCode);
        Assert.Equal(200, (int)(await client.PutAsJsonAsync(integrations + "/Returns", destination with { timeoutMs = 4000 }, ct)).StatusCode);
        var cancel = await client.PostAsJsonAsync(url, new { eventId = "cancel", eventType = "order.cancelled", schemaVersion = 1, source = "ecommerce", priority = "normal", correlationId = "corr", occurredAt = DateTime.UtcNow, payload = new { orderId = "o1", reason = "Return" } }, ct);
        var receipt = await cancel.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        var jobs = await client.GetFromJsonAsync<System.Text.Json.JsonElement>(url + "/" + receipt.GetProperty("id").GetString() + "/executions", ct);
        Assert.Equal(3, jobs.GetArrayLength());
        Assert.Contains(jobs.EnumerateArray(), j => j.GetProperty("service").GetString() == "Returns");
        using var guest = host.CreateClient();
        guest.DefaultRequestHeaders.Add("X-Panel", "1");
        var entry = await guest.PostAsJsonAsync("/api/v1/auth/guest", new { }, ct);
        Assert.Equal(200, (int)entry.StatusCode);
        var pass = await entry.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>(ct);
        Assert.Equal("Guest", pass.GetProperty("role").GetString());
        Assert.InRange((pass.GetProperty("expires").GetDateTime() - DateTime.UtcNow).TotalMinutes, 19, 20);
        Assert.Equal(429, (int)(await guest.PostAsJsonAsync("/api/v1/auth/guest", new { }, ct)).StatusCode);
        guest.DefaultRequestHeaders.Authorization = new("Bearer", pass.GetProperty("token").GetString());
        Assert.Empty((await guest.GetFromJsonAsync<System.Text.Json.JsonElement>(url, ct)).EnumerateArray());
        Assert.Equal(404, (int)(await guest.GetAsync(path + "/results", ct)).StatusCode);
        Assert.Equal(403, (int)(await guest.PatchAsJsonAsync(integrations + "/Billing/status", false, ct)).StatusCode);
        Assert.Equal(403, (int)(await guest.PostAsJsonAsync("/api/v1/simulations", new { count = 100, scenario = "Normal" }, ct)).StatusCode);
        Assert.Equal(403, (int)(await guest.PostAsJsonAsync("/api/v1/simulations", new { count = 2, scenario = "Permanent" }, ct)).StatusCode);
        Assert.Equal(202, (int)(await guest.PostAsJsonAsync("/api/v1/simulations", new { count = 1, scenario = "Permanent", eventType = "invoice.requested" }, ct)).StatusCode);
        for (var i = 1; i < 4; i++)
        {
            var response = await guest.PostAsJsonAsync("/api/v1/simulations", new { count = 2, scenario = "Duplicate" }, ct);
            Assert.Equal(i == 3 ? 429 : 202, (int)response.StatusCode);
        }

        Assert.Equal(200, (int)(await client.PostAsJsonAsync(integrations + "/Billing/test", new { }, ct)).StatusCode);
        await using var connection = new Npgsql.NpgsqlConnection(pg.GetConnectionString());
        await connection.OpenAsync(ct);
        await using var expire = connection.CreateCommand();
        expire.CommandText = """UPDATE "Visits" SET "Expires"=now()-interval '1 minute'""";
        Assert.Equal(1, await expire.ExecuteNonQueryAsync(ct));
        Assert.Equal(401, (int)(await guest.GetAsync(url, ct)).StatusCode);
        Assert.Equal(429, (int)(await guest.PostAsJsonAsync("/api/v1/auth/guest", new { }, ct)).StatusCode);
        host.Services.GetService<TracerProvider>()?.ForceFlush();
        host.Services.GetService<MeterProvider>()?.ForceFlush();
        foreach (var endpoint in new[] { "/v1/traces", "/v1/metrics" })
            Assert.Contains(service.LogEntries, x => x.RequestMessage?.Path == endpoint && x.RequestMessage.BodyAsBytes?.Length > 0);
    }
}
