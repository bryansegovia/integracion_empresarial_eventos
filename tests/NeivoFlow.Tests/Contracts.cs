using Xunit;
using System.Text.Json;
public class Contracts
{
    [Theory]
    [InlineData("order.created", "{\"orderId\":\"O1\",\"customerId\":1,\"total\":1.01,\"currency\":\"USD\",\"items\":[{\"productId\":\"sku\",\"quantity\":1,\"unitPrice\":1.005}]}", 3)]
    [InlineData("order.cancelled", "{\"orderId\":\"O1\",\"reason\":\"Refund\"}", 2)]
    [InlineData("inventory.updated", "{\"productId\":\"sku\",\"quantity\":0}", 1)]
    [InlineData("invoice.requested", "{\"orderId\":\"O1\",\"amount\":25.99,\"currency\":\"USD\"}", 1)]
    [InlineData("shipment.requested", "{\"orderId\":\"O1\",\"address\":\"Test\"}", 1)]
    public void VersionedRoutes(string type, string json, int destinations)
    {
        var evt = new Envelope("id", type, 1, "store", "normal", "corr", DateTimeOffset.UtcNow, JsonSerializer.Deserialize<JsonElement>(json));
        Assert.NotNull(Routing.Validate(evt));
        Assert.Equal(destinations, Routing.Targets(type).Length);
        Assert.Null(Routing.Validate(evt with { SchemaVersion = 2 }));
        Assert.Null(Routing.Validate(evt with { Payload = JsonSerializer.Deserialize<JsonElement>("{}") }));
        Assert.Null(Routing.Validate(evt with { EventType = "unknown" }));
    }
    [Fact]
    public void PartialFailureKeepsCompletedDestinations()
    {
        var a = new Delivery { Service = "Billing" };
        var b = new Delivery { Service = "Inventory" };
        var e = new Received { Source = "store", EventId = "id", EventType = "order.created", Priority = "high", Hash = "hash", Body = "{}", CorrelationId = "corr", Jobs = [a, b] };
        a.Start(); a.Finish(200, 5); b.Start(); b.Finish(503, 2);
        Assert.Equal("Retrying", e.State);
        b.Start(); b.Finish(400, 4);
        Assert.Equal("DeadLetter", e.State);
        b.Replay(); b.Start(); b.Finish(201, 6);
        Assert.Equal("Completed", e.State);
        Assert.Single(a.Attempts);
        Assert.Equal(3, b.Attempts.Count);
    }
}
