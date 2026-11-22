using System.Diagnostics;
using MenuLab.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace MenuLab.IntegrationTests.Observability;

/// <summary>Telemetry tests share process-wide ActivitySources and Meters, so they run alone, not in parallel with other classes.</summary>
[CollectionDefinition(nameof(TelemetryCollection), DisableParallelization = true)]
public sealed class TelemetryCollection;

/// <summary>The API with in-memory exporters behind the real pipeline (including the PII processors).</summary>
public sealed class TelemetryFactory(TestEnvironment environment) : MenuLabApiFactory(environment)
{
    public List<Activity> Spans { get; } = [];
    public List<LogRecord> Logs { get; } = [];
    public List<Metric> Metrics { get; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.ConfigureOpenTelemetryTracerProvider(t => t.AddInMemoryExporter(Spans));
            services.ConfigureOpenTelemetryMeterProvider(m => m.AddInMemoryExporter(Metrics));
            services.Configure<OpenTelemetryLoggerOptions>(o => o.AddInMemoryExporter(Logs));
        });
    }

    /// <summary>Sum of a counter's points matching all given tags (after flushing the meter provider).</summary>
    public long Counter(string name, params (string Key, string Value)[] tags)
    {
        lock (Metrics) Metrics.Clear();
        Services.GetRequiredService<MeterProvider>().ForceFlush();
        long sum = 0;
        lock (Metrics)
        {
            foreach (var metric in Metrics.Where(m => m.Name == name))
                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    var pointTags = new Dictionary<string, string?>();
                    foreach (var tag in point.Tags) pointTags[tag.Key] = tag.Value?.ToString();
                    if (tags.All(t => pointTags.TryGetValue(t.Key, out var v) && v == t.Value))
                        sum += point.GetSumLong();
                }
        }
        return sum;
    }

    public IReadOnlyList<Activity> SpansSnapshot() { lock (Spans) return Spans.ToList(); }

    /// <summary>
    /// Waits until spans matching every predicate were exported. A server span ends just after the client has received
    /// the response, so reading immediately can race with the exporter.
    /// </summary>
    public async Task<IReadOnlyList<Activity>> WaitForSpansAsync(params Func<Activity, bool>[] expected)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var spans = SpansSnapshot();
            if (expected.All(e => spans.Any(e)) || DateTime.UtcNow > deadline)
                return spans;
            await Task.Delay(50);
        }
    }
    public IReadOnlyList<LogRecord> LogsSnapshot() { lock (Logs) return Logs.ToList(); }
}
