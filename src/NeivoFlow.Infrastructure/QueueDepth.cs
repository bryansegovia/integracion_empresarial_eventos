using RabbitMQ.Client;
using Microsoft.Extensions.Configuration;
public static class QueueDepth
{
    public static async Task<Dictionary<string, uint?>> Read(IConfiguration config, CancellationToken ct)
    {
        var result = new Dictionary<string, uint?>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var factory = new ConnectionFactory { HostName = "rabbitmq", UserName = "flow", Password = config["MQ_PASSWORD"]!, AutomaticRecoveryEnabled = false };
            await using var connection = await factory.CreateConnectionAsync(timeout.Token);
            await using var channel = await connection.CreateChannelAsync(cancellationToken: timeout.Token);
            foreach (var queue in new[] { "high", "normal", "dead" }) result[queue] = await channel.MessageCountAsync(queue, timeout.Token);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is RabbitMQ.Client.Exceptions.BrokerUnreachableException or RabbitMQ.Client.Exceptions.OperationInterruptedException or OperationCanceledException or IOException) { return result; }
        return result;
    }
}
