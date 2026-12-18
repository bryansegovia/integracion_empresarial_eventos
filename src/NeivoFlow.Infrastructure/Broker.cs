using RabbitMQ.Client;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
public abstract class Broker(IConfiguration config, ILogger logger) : BackgroundService
{
    protected IConfiguration Settings => config;
    protected abstract Task Run(IConnection connection, CancellationToken ct);
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        var factory = new ConnectionFactory { HostName = "rabbitmq", UserName = "flow", Password = config["MQ_PASSWORD"]!, AutomaticRecoveryEnabled = false };
        while (!ct.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(ct);
                await using var channel = await connection.CreateChannelAsync(cancellationToken: ct);
                await channel.ExchangeDeclareAsync("flow", "direct", true, cancellationToken: ct);
                foreach (var name in new[] { "dead", "normal", "high" })
                {
                    var options = new Dictionary<string, object?> { { "x-queue-type", "quorum" } };
                    if (name != "dead") { options["x-dead-letter-exchange"] = "flow"; options["x-dead-letter-routing-key"] = "dead"; }
                    await channel.QueueDeclareAsync(name, true, false, false, options, cancellationToken: ct);
                    await channel.QueueBindAsync(name, "flow", name, cancellationToken: ct);
                }
                await Run(connection, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested) { logger.LogWarning("Transport restarting after {Reason}", ex.GetType().Name); }
            await Task.Delay(2000, ct);
        }
    }
}
