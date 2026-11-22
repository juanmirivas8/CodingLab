namespace MenuLab.SharedKernel.Email;

/// <summary>Sends transactional email (verification, password reset, invitations). Locally delivered to Mailpit.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default);
}

public sealed class EmailOptions
{
    public string SmtpHost { get; set; } = "localhost";
    public int SmtpPort { get; set; } = 1025;
    public string From { get; set; } = "MenuLab <no-reply@menulab.local>";
}

public sealed class AppOptions
{
    /// <summary>Public origin of the web app, used to build links in emails, e.g. http://localhost:4280.</summary>
    public string PublicBaseUrl { get; set; } = "http://localhost:4280";
}
