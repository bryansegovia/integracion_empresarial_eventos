using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
var b = Host.CreateApplicationBuilder(args);
b.Services.AddFlowTelemetry(b.Configuration, "NeivoFlow.OutboxPublisher");
b.Services.AddDbContextFactory<Store>(o => o.UseNpgsql(b.Configuration["DB"]));
b.Services.AddHostedService<Publisher>();
await b.Build().RunAsync();
class Publisher(IConfiguration config, ILogger<Publisher> log, IDbContextFactory<Store> factory) : Broker(config, log)
{
    protected override async Task Run(IConnection connection, CancellationToken ct)
    {
        await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true), ct);
        while (channel.IsOpen)
        {
            await using var db = await factory.CreateDbContextAsync(ct);
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var rows = await db.Messages.FromSqlRaw("""SELECT * FROM "Messages" WHERE "Sent" IS NULL AND "Due"<=now() ORDER BY "Due" LIMIT 32 FOR UPDATE SKIP LOCKED""").ToListAsync(ct);
            foreach (var m in rows)
            {
                await channel.BasicPublishAsync("flow", m.Priority, true, new BasicProperties { Persistent = true, MessageId = m.Id.ToString() }, m.Id.ToByteArray(), ct);
                m.Sent = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            Telemetry.Published.Add(rows.Count);
            if (rows.Count == 0) await Task.Delay(200, ct);
        }
    }
}
