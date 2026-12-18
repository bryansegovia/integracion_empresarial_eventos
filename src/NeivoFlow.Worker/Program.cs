using Microsoft.Extensions.Http.Resilience;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using System.Diagnostics;
using System.Text;
using OpenTelemetry.Trace;
var b = Host.CreateApplicationBuilder(args);
b.Services.AddFlowTelemetry(b.Configuration, "NeivoFlow.Worker");
b.Services.AddDbContextFactory<Store>(o => o.UseNpgsql(b.Configuration["DB"]));
// Isolate injected failures from healthy destinations and manual replays.
foreach (var name in new[] { "Inventory", "Logistics", "Billing", "Billing-Transient", "Billing-Poison", "Billing-RateLimit", "Billing-LostResponse", "Billing-Slow", "Billing-Permanent" })
    b.Services.AddHttpClient(name, client => { client.BaseAddress = new(b.Configuration["Simulator"]!); client.Timeout = TimeSpan.FromSeconds(6); })
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
    .AddStandardResilienceHandler(o => o.Retry.DisableForUnsafeHttpMethods());

b.Services.AddHostedService<Consumer>();
await b.Build().RunAsync();
class Consumer(IConfiguration config, ILogger<Consumer> log, IDbContextFactory<Store> factory, IHttpClientFactory clients) : Broker(config, log)
{
    protected override async Task Run(IConnection connection, CancellationToken ct)
    {
        var total = Math.Clamp(Settings.GetValue("Concurrency", 4), 2, 32);
        var high = Math.Clamp(Settings.GetValue("HighSlots", 3), 1, total - 1);
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var tasks = Enumerable.Range(0, total).Select(i => Consume(connection, i < high ? "high" : "normal", stop.Token)).ToArray();
        await Task.WhenAny(tasks);
        await stop.CancelAsync();
        await Task.WhenAll(tasks);
    }
    async Task Consume(IConnection connection, string queue, CancellationToken ct)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
        while (channel.IsOpen)
        {
            var msg = await channel.BasicGetAsync(queue, false, ct) ?? await channel.BasicGetAsync(queue == "high" ? "normal" : "high", false, ct);
            if (msg == null) { await Task.Delay(150, ct); continue; }
            if (msg.Body.Length != 16) { await channel.BasicRejectAsync(msg.DeliveryTag, false, ct); continue; }
            await Process(new Guid(msg.Body.Span), ct);
            await channel.BasicAckAsync(msg.DeliveryTag, false, ct);
        }
    }
    async Task Process(Guid id, CancellationToken ct)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var msg = await db.Messages.FromSqlInterpolated($"""SELECT * FROM "Messages" WHERE "Id"={id} FOR UPDATE""").SingleOrDefaultAsync(ct);
        if (msg == null || msg.Done != null) return;
        var job = await db.Jobs.SingleAsync(j => j.Id == msg.Job, ct);
        var evt = await db.Events.SingleAsync(e => e.Id == job.ReceivedId, ct);
        using var span = Telemetry.Activities.StartActivity("delivery", ActivityKind.Consumer);
        span?.SetTag("flow.correlation", evt.CorrelationId);
        using var scope = log.BeginScope("Correlation {CorrelationId}", evt.CorrelationId);
        var scenario = await db.Runs.Where(r => r.Id == evt.RunId).Select(r => r.Scenario).FirstOrDefaultAsync(ct);
        var destination = await db.Services.SingleAsync(s => s.Id == job.Service, ct);
        // The message row stays locked while a short independent commit exposes progress.
        await using (var progress = await factory.CreateDbContextAsync(ct))
        {
            var active = await progress.Jobs.SingleAsync(j => j.Id == job.Id, ct);
            active.Start();
            await progress.SaveChangesAsync(ct);
        }
        job.Start();
        db.Entry(job).Property(x => x.State).IsModified = true;
        var watch = Stopwatch.StartNew();
        int code = 503;
        if (destination.Enabled)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/{destination.Target}/{job.Id}")
            {
                Content = new StringContent(evt.Body, Encoding.UTF8, "application/json")
            };
            var mode = job.Generation == 0 ? scenario ?? "Normal" : "Normal";
            var clientName = destination.Target == "Billing" && mode is ("Transient" or "Poison" or "RateLimit" or "LostResponse" or "Slow" or "Permanent") ? $"Billing-{mode}" : destination.Target;
            req.Headers.Add("X-Scenario", mode);
            req.Headers.Add("X-Attempt", (job.Tries + 1).ToString());
            req.Headers.Add("X-Run", evt.RunId?.ToString() ?? "");
            req.Headers.TryAddWithoutValidation("X-Correlation", evt.Id.ToString());
            using var client = clients.CreateClient(clientName);
            client.Timeout = TimeSpan.FromMilliseconds(destination.TimeoutMs);
            try { using var response = await client.SendAsync(req, ct); code = (int)response.StatusCode; }
            catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or TaskCanceledException or Polly.ExecutionRejectedException) { code = 504; }
        }
        job.Finish(code, watch.ElapsedMilliseconds);
        db.Attempts.Add(job.Attempts.Last());
        msg.Done = DateTime.UtcNow;
        if (job.State == "Retrying") db.Messages.Add(new() { Job = job.Id, Priority = msg.Priority, Due = DateTime.UtcNow.AddSeconds(Math.Pow(2, job.Tries) + Random.Shared.NextDouble()) });
        if (job.State == "DeadLetter") db.Messages.Add(new() { Job = job.Id, Priority = "dead" });
        log.LogInformation("Delivery {Id} to {Service} {Outcome}", job.Id, job.Service, job.State);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        Telemetry.Delivery.Record(watch.Elapsed.TotalMilliseconds, new KeyValuePair<string, object?>("result", job.State));
    }
}
