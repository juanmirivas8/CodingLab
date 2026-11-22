using System.Collections;
using MenuLab.SharedKernel.Auditing;
using MenuLab.SharedKernel.Tenancy;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace MenuLab.SharedKernel.Observability;

/// <summary>
/// OpenTelemetry for the API (D12), modelled on Aspire ServiceDefaults without the AppHost: traces, metrics and logs over OTLP
/// when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is configured; nothing is exported otherwise. Exporters use batching with short
/// timeouts, so an unreachable collector only drops telemetry.
/// </summary>
public static class ObservabilityExtensions
{
    public const string DefaultServiceName = "menulab-api";

    public static IHostApplicationBuilder AddMenuLabObservability(this IHostApplicationBuilder builder)
    {
        var endpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var export = !string.IsNullOrWhiteSpace(endpoint);
        var serviceName = builder.Configuration["OTEL_SERVICE_NAME"] ?? DefaultServiceName;

        builder.Services.AddSingleton<MenuLabMetrics>();

        builder.Logging.AddOpenTelemetry(o =>
        {
            o.IncludeScopes = true;
            o.IncludeFormattedMessage = true;
            o.ParseStateValues = true;
            o.AddProcessor(new PiiLogProcessor());
            if (export)
                o.AddOtlpExporter(e => { e.Endpoint = new Uri(endpoint!); e.TimeoutMilliseconds = 2000; });
        });

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName))
            .WithTracing(t =>
            {
                t.SetSampler(new ParentBasedSampler(new AlwaysOnSampler()))
                    .AddAspNetCoreInstrumentation(o => o.Filter = context => !IsNoise(context.Request.Path))
                    .AddHttpClientInstrumentation()
                    .AddSqlClientInstrumentation()
                    .AddProcessor(new PiiSpanProcessor());
                if (export)
                    t.AddOtlpExporter(e => { e.Endpoint = new Uri(endpoint!); e.TimeoutMilliseconds = 2000; });
            })
            .WithMetrics(m =>
            {
                m.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddRuntimeInstrumentation()
                    .AddMeter(MenuLabMetrics.MeterName);
                if (export)
                    m.AddOtlpExporter(e => { e.Endpoint = new Uri(endpoint!); e.TimeoutMilliseconds = 2000; });
            });

        return builder;
    }

    /// <summary>Health checks and static files are kept out of traces.</summary>
    private static bool IsNoise(PathString path) =>
        path.StartsWithSegments("/health") || path.StartsWithSegments("/favicon.ico");

    /// <summary>
    /// Adds tenant and audience to the request span (once the endpoint has run and the tenant is known) and to every log
    /// written during the request. Requests without a tenant get no tenant attributes rather than wrong ones.
    /// </summary>
    public static IApplicationBuilder UseMenuLabTelemetryEnrichment(this IApplicationBuilder app) => app.Use(async (context, next) =>
    {
        var tenant = context.RequestServices.GetRequiredService<ITenantContext>();
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("MenuLab.Request");
        using (logger.BeginScope(new TenantLogScope(tenant)))
        {
            try
            {
                await next();
            }
            finally
            {
                var activity = context.Features.Get<IHttpActivityFeature>()?.Activity;
                if (activity is not null)
                {
                    if (tenant.OrganizationId is { } org) activity.SetTag(TelemetryTags.OrganizationId, org.ToString());
                    if (tenant.BrandId is { } brand) activity.SetTag(TelemetryTags.BrandId, brand.ToString());
                    if (tenant.LocationId is { } location) activity.SetTag(TelemetryTags.LocationId, location.ToString());
                    var audience = context.RequestServices.GetService<ICurrentActor>()?.Audience ?? Audience.Anonymous;
                    activity.SetTag(TelemetryTags.Audience, audience.ToString().ToLowerInvariant());
                }
            }
        }
    });

    /// <summary>A log scope that reads the tenant when each log record is written (the tenant is set part-way through a request).</summary>
    private sealed class TenantLogScope(ITenantContext tenant) : IReadOnlyList<KeyValuePair<string, object?>>
    {
        private List<KeyValuePair<string, object?>> Items()
        {
            var items = new List<KeyValuePair<string, object?>>(3);
            if (tenant.OrganizationId is { } org) items.Add(new(TelemetryTags.OrganizationId, org.ToString()));
            if (tenant.BrandId is { } brand) items.Add(new(TelemetryTags.BrandId, brand.ToString()));
            if (tenant.LocationId is { } location) items.Add(new(TelemetryTags.LocationId, location.ToString()));
            return items;
        }

        public KeyValuePair<string, object?> this[int index] => Items()[index];
        public int Count => Items().Count;
        public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => Items().GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        public override string ToString() => string.Join(", ", Items().Select(i => $"{i.Key}={i.Value}"));
    }
}
