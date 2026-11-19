using Microsoft.AspNetCore.Identity.UI.Services;

namespace DemoMVC.Services;

public sealed class LoggingEmailSender(ILogger<LoggingEmailSender> logger) : IEmailSender
{
    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        logger.LogInformation(
            "Suppressed Identity email to {Email} with subject {Subject}; no email was sent.",
            email,
            subject);

        return Task.CompletedTask;
    }
}
