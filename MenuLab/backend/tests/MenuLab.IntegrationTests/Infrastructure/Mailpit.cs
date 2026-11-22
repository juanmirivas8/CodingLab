using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace MenuLab.IntegrationTests.Infrastructure;

/// <summary>Reads mail delivered to the test Mailpit through its HTTP API.</summary>
public static partial class Mailpit
{
    private static readonly HttpClient Http = new();

    /// <summary>Waits for the newest message sent to <paramref name="to"/> and returns its HTML body.</summary>
    public static async Task<MailMessage> WaitForMessageAsync(this TestEnvironment env, string to, string? subjectContains = null, TimeSpan? timeout = null)
    {
        var deadline = DateTime.UtcNow + (timeout ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < deadline)
        {
            var search = await Http.GetFromJsonAsync<SearchResult>(new Uri(env.MailpitUrl, $"/api/v1/search?query={Uri.EscapeDataString($"to:\"{to}\"")}"));
            var summary = search?.Messages?.FirstOrDefault(m => subjectContains is null || m.Subject.Contains(subjectContains, StringComparison.OrdinalIgnoreCase));
            if (summary is not null)
            {
                var message = await Http.GetFromJsonAsync<MessageDetail>(new Uri(env.MailpitUrl, $"/api/v1/message/{summary.ID}"));
                return new MailMessage(summary.Subject, message!.HTML);
            }
            await Task.Delay(200);
        }
        throw new TimeoutException($"No email to {to} arrived in Mailpit.");
    }

    public static async Task<int> CountMessagesAsync(this TestEnvironment env, string to)
    {
        var search = await Http.GetFromJsonAsync<SearchResult>(new Uri(env.MailpitUrl, $"/api/v1/search?query={Uri.EscapeDataString($"to:\"{to}\"")}"));
        return search?.Messages?.Count ?? 0;
    }

    public sealed record MailMessage(string Subject, string Html)
    {
        /// <summary>The first link in the message, HTML-decoded.</summary>
        public Uri FirstLink => new(System.Net.WebUtility.HtmlDecode(LinkPattern().Match(Html).Groups[1].Value));

        public string Query(string name) =>
            Microsoft.AspNetCore.WebUtilities.QueryHelpers.ParseQuery(FirstLink.Query)[name].ToString();
    }

    [GeneratedRegex("href=\"([^\"]+)\"")]
    private static partial Regex LinkPattern();

    private sealed record SearchResult([property: JsonPropertyName("messages")] List<Summary>? Messages);
    private sealed record Summary(string ID, string Subject);
    private sealed record MessageDetail(string HTML);
}
