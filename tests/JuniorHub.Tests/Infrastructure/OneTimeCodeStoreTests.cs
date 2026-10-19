using JuniorHub.Application.Abstractions;
using JuniorHub.Infrastructure.Auth;
using JuniorHub.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace JuniorHub.Tests.Infrastructure;

public sealed class OneTimeCodeStoreTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 10, 19, 12, 0, 0, DateTimeKind.Utc);
    private readonly JuniorHubDbContext _db = new(
        new DbContextOptionsBuilder<JuniorHubDbContext>().UseInMemoryDatabase($"codes-{Guid.NewGuid()}").Options);

    public void Dispose() => _db.Dispose();

    private OneTimeCodeStore Store(string? backup) => new(_db, Options.Create(new OneTimeCodeOptions { SignupBackupCode = backup }));

    private async Task<(OneTimeCodeStore Store, Guid User, string Sent)> IssueAsync(OneTimeCodePurpose purpose, string? backup = "123456")
    {
        var store = Store(backup);
        var user = Guid.NewGuid();
        var sent = await store.IssueCodeAsync(user, purpose, Now, default);
        await _db.SaveChangesAsync();
        return (store, user, sent!);
    }

    [Fact]
    public async Task The_backup_code_confirms_a_sign_up_next_to_the_emailed_code()
    {
        var (store, user, _) = await IssueAsync(OneTimeCodePurpose.EmailConfirmation);

        Assert.Equal(OneTimeCodeCheck.Valid, await store.CheckCodeAsync(user, OneTimeCodePurpose.EmailConfirmation, "123456", Now, default));
    }

    [Fact]
    public async Task The_emailed_code_still_works_and_stays_random()
    {
        var (store, user, sent) = await IssueAsync(OneTimeCodePurpose.EmailConfirmation);

        Assert.Matches(@"^\d{6}$", sent);
        Assert.Equal(OneTimeCodeCheck.Valid, await store.CheckCodeAsync(user, OneTimeCodePurpose.EmailConfirmation, sent, Now, default));
    }

    [Fact]
    public async Task The_backup_code_never_resets_a_password()
    {
        // Anyone who knows an email could otherwise take over the account.
        var (store, user, sent) = await IssueAsync(OneTimeCodePurpose.PasswordReset);
        if (sent == "123456") return; // one chance in a million

        Assert.Equal(OneTimeCodeCheck.Invalid, await store.CheckCodeAsync(user, OneTimeCodePurpose.PasswordReset, "123456", Now, default));
    }

    [Fact]
    public async Task Without_the_setting_there_is_no_backup_code()
    {
        var (store, user, sent) = await IssueAsync(OneTimeCodePurpose.EmailConfirmation, backup: null);
        if (sent == "123456") return;

        Assert.Equal(OneTimeCodeCheck.Invalid, await store.CheckCodeAsync(user, OneTimeCodePurpose.EmailConfirmation, "123456", Now, default));
    }

    [Fact]
    public async Task The_backup_code_still_needs_an_open_unexpired_code()
    {
        var (store, user, _) = await IssueAsync(OneTimeCodePurpose.EmailConfirmation);

        Assert.Equal(OneTimeCodeCheck.Expired,
            await store.CheckCodeAsync(user, OneTimeCodePurpose.EmailConfirmation, "123456", Now.AddHours(1), default));
        Assert.Equal(OneTimeCodeCheck.Invalid,
            await store.CheckCodeAsync(Guid.NewGuid(), OneTimeCodePurpose.EmailConfirmation, "123456", Now, default));
    }
}
