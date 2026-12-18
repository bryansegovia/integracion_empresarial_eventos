using System.Text.Json;
public record Envelope(string EventId, string EventType, int SchemaVersion, string Source, string Priority, string CorrelationId, DateTimeOffset OccurredAt, JsonElement Payload);
public record Line(string ProductId, int Quantity, decimal UnitPrice);
public record Order(string OrderId, long CustomerId, decimal Total, string Currency, Line[] Items);
public record Stock(string ProductId, int Quantity);
public record Cancellation(string OrderId, string Reason);
public record Invoice(string OrderId, decimal Amount, string Currency);
public record Shipment(string OrderId, string Address);
public record Simulation(string Scenario, int Count, string EventType = "order.created", string Priority = "mixed", int Rate = 12);
