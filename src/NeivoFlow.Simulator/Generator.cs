using Npgsql;
public class Generator(NpgsqlDataSource pool, IHttpClientFactory http, IConfiguration config, ILogger<Generator> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var conn = await pool.OpenConnectionAsync(ct);
                await using var tx = await conn.BeginTransactionAsync(ct);
                await using var query = new NpgsqlCommand("""
 SELECT "Id","Scenario","Count","Created","EventType","Priority","Rate" FROM "Runs"
 WHERE NOT "Generated" AND NOT "Cancelled"
 ORDER BY "Created" LIMIT 1
 """, conn, tx);
                await using var reader = await query.ExecuteReaderAsync(ct);
                if (await reader.ReadAsync(ct))
                {
                    var id = reader.GetGuid(0); var scenario = reader.GetString(1); var count = reader.GetInt32(2); var created = reader.GetDateTime(3); var kind = reader.GetString(4); var priority = reader.GetString(5); var rate = reader.GetInt32(6);
                    await reader.CloseAsync();
                    await using var claim = new NpgsqlCommand("SELECT pg_try_advisory_xact_lock(hashtext($1))", conn, tx);
                    claim.Parameters.AddWithValue(id.ToString());
                    if (await claim.ExecuteScalarAsync(ct) is true)
                    {
                        var rejected = await Send(id, scenario, count, created, kind, priority, rate, ct);
                        await using var done = new NpgsqlCommand("""UPDATE "Runs" SET "Generated"=true,"Rejected"=$1 WHERE "Id"=$2""", conn, tx);
                        done.Parameters.AddWithValue(rejected); done.Parameters.AddWithValue(id);
                        await done.ExecuteNonQueryAsync(ct);
                        await tx.CommitAsync(ct);
                    }
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogWarning("Generator retry after {Reason}", ex.GetType().Name); await Task.Delay(1500, ct); }
            await Task.Delay(250, ct);
        }
    }
    async Task<int> Send(Guid run, string scenario, int count, DateTime created, string kind, string priority, int rate, CancellationToken ct)
    {
        using var client = http.CreateClient();
        client.DefaultRequestHeaders.Add("X-Generator", config["GENERATOR_KEY"]);
        client.DefaultRequestHeaders.Add("X-Run", run.ToString());
        int rejected = 0;
        for (int i = 0; i < count; i++)
        {
            var id = $"evt-{run:N}-{i + 1}";
            await using var query = pool.CreateCommand("""
 SELECT "Cancelled",coalesce((SELECT 1+"Duplicates" FROM "Events" WHERE "RunId"=$1 AND "EventId"=$2),0)
 FROM "Runs" WHERE "Id"=$1
 """);
            query.Parameters.AddWithValue(run); query.Parameters.AddWithValue(id);
            await using var reader = await query.ExecuteReaderAsync(ct);
            if (!await reader.ReadAsync(ct) || reader.GetBoolean(0)) break;
            var sent = reader.GetInt32(1);
            await reader.CloseAsync();
            object payload = kind switch
            {
                "order.cancelled" => new Cancellation(id, "Customer request"),
                "invoice.requested" => new Invoice(id, 149.99m, "USD"),
                "shipment.requested" => new Shipment(id, "Test address 1"),
                "inventory.updated" => new Stock("SKU-001", i + 1),
                _ => new Order(id, 250, 149.99m, "USD", [new("SKU-001", 2, 74.995m)])
            };
            var evt = new { eventId = id, eventType = kind, schemaVersion = 1, source = "sandbox", priority = priority == "mixed" ? (i % 2 == 0 ? "high" : "normal") : priority, correlationId = run.ToString(), occurredAt = created, payload };
            for (int n = sent; n < (scenario is "Duplicate" or "Conflict" ? 2 : 1); n++)
            {
                var request = scenario == "Conflict" && n == 1 ? evt with { occurredAt = created.AddSeconds(1) } : evt;
                using var response = await client.PostAsJsonAsync("http://api:8080/api/v1/events", request, ct);
                if ((int)response.StatusCode >= 500) response.EnsureSuccessStatusCode();
                if (!response.IsSuccessStatusCode) rejected++;
            }
            await Task.Delay(1000 / rate, ct);
        }
        return rejected;
    }
}
