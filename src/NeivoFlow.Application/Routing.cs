using System.Text.Json;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
public static class Routing
{
    static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, RespectRequiredConstructorParameters = true, RespectNullableAnnotations = true, NumberHandling = JsonNumberHandling.Strict };
    public static string[] Targets(string type) => type switch
    {
        "order.created" => ["Inventory", "Billing", "Logistics"],
        "order.cancelled" => ["Inventory", "Billing"],
        "inventory.updated" => ["Inventory"],
        "invoice.requested" => ["Billing"],
        "shipment.requested" => ["Logistics"],
        _ => []
    };
    static bool Text(string? s) => !string.IsNullOrWhiteSpace(s) && s.Length <= 128;
    static bool Money(decimal value, string currency) => value > 0 && decimal.Round(value, 2) == value && currency.Length == 3 && currency.All(char.IsAsciiLetterUpper);
    public static string? Validate(Envelope e)
    {
        if (e.Priority is not ("high" or "normal") || e.SchemaVersion != 1 || !Text(e.EventId) || !Text(e.Source) || !Text(e.CorrelationId) || e.OccurredAt == default || e.Payload.ValueKind != JsonValueKind.Object) return null;
        try
        {
            object? data = e.EventType switch
            {
                "order.created" => e.Payload.Deserialize<Order>(Options),
                "order.cancelled" => e.Payload.Deserialize<Cancellation>(Options),
                "inventory.updated" => e.Payload.Deserialize<Stock>(Options),
                "invoice.requested" => e.Payload.Deserialize<Invoice>(Options),
                "shipment.requested" => e.Payload.Deserialize<Shipment>(Options),
                _ => null
            };
            var valid = data switch
            {
                Order o => Text(o.OrderId) && o.CustomerId > 0 && Money(o.Total, o.Currency) && o.Items.Length > 0 && o.Items.All(i => i != null && Text(i.ProductId) && i.Quantity > 0 && i.UnitPrice >= 0) && decimal.Round(o.Items.Sum(i => i.Quantity * i.UnitPrice), 2, MidpointRounding.AwayFromZero) == o.Total,
                Stock s => Text(s.ProductId) && s.Quantity >= 0,
                Cancellation c => Text(c.OrderId) && Text(c.Reason),
                Invoice i => Text(i.OrderId) && Money(i.Amount, i.Currency),
                Shipment s => Text(s.OrderId) && Text(s.Address),
                _ => false
            };
            return valid ? Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { e.EventType, e.SchemaVersion, e.Priority, e.OccurredAt.UtcDateTime, data }))) : null;
        }
        catch (Exception ex) when (ex is JsonException or OverflowException) { return null; }
    }
}
