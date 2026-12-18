using Npgsql;
var b = WebApplication.CreateBuilder(args);
await using var pool = NpgsqlDataSource.Create(b.Configuration["DB"]!);
b.Services.AddSingleton(pool);
b.Services.AddHttpClient();
b.Services.AddHostedService<Generator>();
var app = b.Build();
app.MapGet("/health/live", () => Results.Ok());
app.MapPost("/{service}/{id:guid}", async (string service, Guid id, HttpContext ctx, CancellationToken ct) =>
{
    if (service is not ("Inventory" or "Billing" or "Logistics")) return Results.NotFound();
    var h = ctx.Request.Headers;
    var scenario = service == "Billing" ? h["X-Scenario"].ToString() : "Normal";
    if (scenario == "RateLimit" && h["X-Attempt"] == "1") return Results.StatusCode(429);
    if (scenario == "Poison") return Results.StatusCode(500);
    if (scenario == "Permanent") return Results.UnprocessableEntity();
    if (scenario == "Transient" && h["X-Attempt"] == "1") return Results.StatusCode(503);
    if (scenario == "Slow") await Task.Delay(1500, ct);
    await using var cmd = pool.CreateCommand("""INSERT INTO "Effects" ("Id","Service","RunId") VALUES ($1,$2,$3) ON CONFLICT DO NOTHING""");
    cmd.Parameters.AddWithValue(id);
    cmd.Parameters.AddWithValue(service);
    cmd.Parameters.AddWithValue(NpgsqlTypes.NpgsqlDbType.Uuid, Guid.TryParse(h["X-Run"], out var run) ? run : DBNull.Value);
    var inserted = await cmd.ExecuteNonQueryAsync(ct);
    if (scenario == "LostResponse" && inserted == 1) ctx.Abort();
    return Results.Ok(new { inserted });
});
app.Run();
