using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
public static class Telemetry
{
    const string Name = "NeivoFlow";
    public static readonly ActivitySource Activities = new(Name);
    static readonly Meter Meter = new(Name);
    public static readonly Counter<long> Received = Meter.CreateCounter<long>("flow.events.received");
    public static readonly Counter<long> Duplicates = Meter.CreateCounter<long>("flow.events.duplicate");
    public static readonly Counter<long> Published = Meter.CreateCounter<long>("flow.messages.published");
    public static readonly Histogram<double> Delivery = Meter.CreateHistogram<double>("flow.delivery.duration", "ms");
    public static void AddFlowTelemetry(this IServiceCollection services, IConfiguration config, string service)
    {
        var builder = services.AddOpenTelemetry().ConfigureResource(r => r.AddService(service))
        .WithTracing(t => t.AddSource(Name).AddHttpClientInstrumentation())
        .WithMetrics(m => m.AddMeter(Name, "Microsoft.AspNetCore.Hosting", "System.Net.Http"));
        if (!string.IsNullOrWhiteSpace(config["OTEL_EXPORTER_OTLP_ENDPOINT"])) builder.UseOtlpExporter();
    }
}
