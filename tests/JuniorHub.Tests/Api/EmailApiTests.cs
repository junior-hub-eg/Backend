using System.Net;
using JuniorHub.Tests.Infrastructure;

namespace JuniorHub.Tests.Api;

/// <summary>Real SMTP on: the API talks to a fake mail server on localhost.</summary>
public sealed class SmtpApiFactory : ApiFactory
{
    public FakeSmtpServer Smtp { get; } = new();

    protected override IEnumerable<KeyValuePair<string, string>> ExtraSettings =>
    [
        new("Email:Smtp:Enabled", "true"),
        new("Email:Smtp:Host", "127.0.0.1"),
        new("Email:Smtp:Port", Smtp.Port.ToString()),
        new("Email:Smtp:EnableSsl", "false"),
        new("Email:Smtp:From", "no-reply@juniorhub.demo"),
    ];

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing) Smtp.Dispose();
    }
}

/// <summary>SMTP on, but the mail server is down.</summary>
public sealed class SmtpDownApiFactory : ApiFactory
{
    protected override IEnumerable<KeyValuePair<string, string>> ExtraSettings =>
    [
        new("Email:Smtp:Enabled", "true"),
        new("Email:Smtp:Host", "127.0.0.1"),
        new("Email:Smtp:Port", "1"),
        new("Email:Smtp:EnableSsl", "false"),
        new("Email:Smtp:From", "no-reply@juniorhub.demo"),
        new("Email:Smtp:TimeoutSeconds", "5"),
    ];
}

public sealed class EmailApiTests(SmtpApiFactory factory) : IClassFixture<SmtpApiFactory>
{
    private readonly HttpClient _client = factory.CreateApiClient();

    [Fact]
    public async Task Sign_up_sends_a_real_email_with_a_random_code_that_confirms_the_account()
    {
        const string email = "real.mail@example.com";
        var register = await _client.PostJsonAsync("/api/v1/auth/register",
            new { fullName = "Real Mail", phone = "01012345678", email, password = "Strong-pass-1!" });
        Assert.Equal(HttpStatusCode.Accepted, register.StatusCode);

        var mail = factory.Smtp.LastTo(email);
        Assert.NotNull(mail);
        Assert.Contains("no-reply@juniorhub.demo", mail.From);
        Assert.Contains("Subject: Your Junior Hub verification code", mail.Data);
        Assert.NotNull(mail.Code);

        // With real emails the fixed demo code is off: the emailed code is the one that works.
        Assert.NotEqual(ApiFactory.DemoCode, mail.Code);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = ApiFactory.DemoCode })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostJsonAsync("/api/v1/auth/register/confirm", new { email, code = mail.Code })).StatusCode);
    }

    [Fact]
    public async Task Forgot_password_emails_the_reset_code()
    {
        const string email = "farida.sherif@juniorhub.demo";
        await _client.PostJsonAsync("/api/v1/auth/password/forgot", new { email });

        var mail = factory.Smtp.LastTo(email);
        Assert.NotNull(mail);
        Assert.Contains("Subject: Reset your Junior Hub password", mail.Data);
        Assert.Equal(HttpStatusCode.OK,
            (await _client.PostJsonAsync("/api/v1/auth/password/verify-code", new { email, code = mail.Code })).StatusCode);
    }
}

public sealed class EmailDownApiTests(SmtpDownApiFactory factory) : IClassFixture<SmtpDownApiFactory>
{
    [Fact]
    public async Task When_the_mail_server_is_down_the_student_is_told_to_try_again()
    {
        var response = await factory.CreateApiClient().PostJsonAsync("/api/v1/auth/register",
            new { fullName = "No Mail", phone = "01012345678", email = "no.mail@example.com", password = "Strong-pass-1!" });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("EMAIL_NOT_SENT", (await response.JsonAsync()).GetProperty("code").GetString());
    }
}
