using Microsoft.AspNetCore.SignalR;
using Npgsql;

public class Updates(IHubContext<EventsHub> hub, IConfiguration config, ILogger<Updates> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var changes = System.Threading.Channels.Channel.CreateBounded<bool>(1);
        var listen = Listen(changes.Writer, ct);
        try
        {
            await foreach (var _ in changes.Reader.ReadAllAsync(ct))
            {
                await Task.Delay(400, ct);
                await hub.Clients.All.SendAsync("refresh", ct);
            }
        }
        finally { await listen; }
    }
    async Task Listen(System.Threading.Channels.ChannelWriter<bool> changes, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var options = new NpgsqlConnectionStringBuilder(config["DB"]) { KeepAlive = 20, Pooling = false };
                await using var conn = new NpgsqlConnection(options.ConnectionString);
                await conn.OpenAsync(ct);
                await using var query = new NpgsqlCommand("LISTEN flow_changes", conn);
                await query.ExecuteNonQueryAsync(ct);
                while (!ct.IsCancellationRequested)
                {
                    await conn.WaitAsync(ct);
                    changes.TryWrite(true);
                }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogWarning("Change listener reconnecting after {Reason}", ex.GetType().Name);
                await Task.Delay(2000, ct);
            }
        }
    }
}
