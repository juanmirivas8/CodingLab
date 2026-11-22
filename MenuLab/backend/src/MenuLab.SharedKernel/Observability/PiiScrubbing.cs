using System.Diagnostics;
using System.Text.RegularExpressions;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace MenuLab.SharedKernel.Observability;

/// <summary>The deny list (D12): attribute keys that may carry personal data, and values that look like email addresses.</summary>
public static partial class PiiDenyList
{
    private static readonly string[] DeniedPrefixes = ["enduser.", "http.request.header.", "http.response.header."];
    private static readonly string[] DeniedKeys = ["client.address", "client.port", "user_agent.original", "http.user_agent", "network.peer.address", "network.peer.port", "user.email", "user.name"];
    public const string Redacted = "[redacted]";

    public static bool IsDeniedKey(string key) =>
        DeniedKeys.Contains(key, StringComparer.OrdinalIgnoreCase) || DeniedPrefixes.Any(p => key.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    public static bool ContainsEmail(string? value) => value is not null && EmailPattern().IsMatch(value);

    public static string Scrub(string value) => EmailPattern().Replace(QueryPattern().Replace(value, "?" + Redacted), Redacted);

    [GeneratedRegex(@"[A-Za-z0-9._%+\-]+@[A-Za-z0-9.\-]+\.[A-Za-z]{2,}")]
    private static partial Regex EmailPattern();

    [GeneratedRegex(@"\?[^#\s]+")]
    private static partial Regex QueryPattern();
}

/// <summary>Removes denied attributes from spans and redacts email-like values and URL query strings before export.</summary>
public sealed class PiiSpanProcessor : BaseProcessor<Activity>
{
    public override void OnEnd(Activity activity)
    {
        foreach (var tag in activity.TagObjects.ToList())
        {
            if (PiiDenyList.IsDeniedKey(tag.Key))
                activity.SetTag(tag.Key, null);
            else if (tag.Value is string text && (PiiDenyList.ContainsEmail(text) || tag.Key is "url.full" or "url.query" or "http.url"))
                activity.SetTag(tag.Key, PiiDenyList.Scrub(text));
        }
        if (PiiDenyList.ContainsEmail(activity.DisplayName))
            activity.DisplayName = PiiDenyList.Scrub(activity.DisplayName);
    }
}

/// <summary>Same deny list for log records: attributes, the formatted message and the message template.</summary>
public sealed class PiiLogProcessor : BaseProcessor<LogRecord>
{
    public override void OnEnd(LogRecord record)
    {
        if (record.Attributes is { Count: > 0 } attributes)
        {
            record.Attributes = attributes
                .Where(a => !PiiDenyList.IsDeniedKey(a.Key))
                .Select(a => a.Value is string s && PiiDenyList.ContainsEmail(s) ? new KeyValuePair<string, object?>(a.Key, PiiDenyList.Redacted) : a)
                .ToList();
        }
        if (PiiDenyList.ContainsEmail(record.FormattedMessage))
            record.FormattedMessage = PiiDenyList.Scrub(record.FormattedMessage!);
        if (PiiDenyList.ContainsEmail(record.Body))
            record.Body = PiiDenyList.Scrub(record.Body!);
    }
}
