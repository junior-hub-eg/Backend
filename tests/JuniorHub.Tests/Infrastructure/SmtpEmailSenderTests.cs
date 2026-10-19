using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Email;
using MailKit.Security;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace JuniorHub.Tests.Infrastructure;

public sealed class SmtpEmailSenderTests
{
    [Fact]
    public async Task A_mail_server_that_cannot_be_reached_is_EMAIL_NOT_SENT_not_an_unexpected_error()
    {
        // Nothing listens on port 1, so the connection fails (a SocketException, which the sender used to let through as a 500).
        var sender = new SmtpEmailSender(Options.Create(new SmtpOptions
        {
            Enabled = true, Host = "127.0.0.1", Port = 1, From = "noreply@juniorhub.test", UserName = "apikey", Password = "x",
            EnableSsl = false, TimeoutSeconds = 5,
        }), NullLogger<SmtpEmailSender>.Instance);

        var error = await Assert.ThrowsAsync<EmailDeliveryException>(() =>
            sender.SendAsync(new EmailMessage("student@juniorhub.test", "Your code", "123456"), default));

        Assert.NotNull(error.InnerException);
    }

    [Fact]
    public void A_rejected_login_is_described_for_the_log()
    {
        Assert.StartsWith("login rejected", SmtpEmailSender.Describe(new AuthenticationException("535 Authentication failed")));
    }
}
