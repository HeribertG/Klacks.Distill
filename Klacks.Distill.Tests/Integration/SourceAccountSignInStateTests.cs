// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class SourceAccountSignInStateTests
{
    private const string MigrationBeforeSignIn = "20261126131814_AddBulkPreChecked";
    private const string OldSecret = "protected-old";
    private const string NewSecret = "protected-new";
    private const string RenewedSecret = "protected-renewed";
    private const string PreviousError = "AuthenticationException";
    private const int WideSecretLength = 12_000;
    private const long UidValidity = 7;
    private const long LastSeenUid = 42;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task An_account_stored_before_the_migration_becomes_a_password_account_that_needs_no_sign_in()
    {
        var id = Guid.NewGuid();
        await using (var context = TestDatabase.CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            try
            {
                await migrator.MigrateAsync(MigrationBeforeSignIn);
                await context.Database.ExecuteSqlAsync(
                    $"INSERT INTO source_account (id, kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, is_enabled, created_utc) VALUES ({id}, 0, 'Old', 'imap.example.org', 993, true, 'me', 'x', 'INBOX', true, {Now})");
            }
            finally
            {
                await migrator.MigrateAsync();
            }
        }

        var stored = await ReadAsync(id);
        stored.AuthKind.ShouldBe(SourceAuthKind.Password);
        stored.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task A_protected_secret_far_longer_than_an_api_key_can_be_stored_and_read_back()
    {
        var id = Guid.NewGuid();
        var wide = new string('p', WideSecretLength);

        await SeedAsync(NewAccount(id, SourceAuthKind.MicrosoftOAuth, wide));

        (await ReadAsync(id)).ProtectedSecret.ShouldBe(wide);
    }

    [Test]
    public async Task A_renewed_sign_in_replaces_the_secret_clears_the_flag_and_the_error_and_keeps_the_mailbox_position()
    {
        var id = Guid.NewGuid();
        await SeedAsync(NewAccount(id, SourceAuthKind.MicrosoftOAuth, OldSecret, needsSignIn: true, lastError: PreviousError));

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveRenewedSignInAsync(id, NewSecret, true, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync(id);
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
        stored.UidValidity.ShouldBe(UidValidity);
        stored.LastSeenUid.ShouldBe(LastSeenUid);
    }

    [TestCase(MailOpenLinkState.Enabled, false, MailOpenLinkState.NeedsRenewal)]
    [TestCase(MailOpenLinkState.Enabled, true, MailOpenLinkState.Enabled)]
    [TestCase(MailOpenLinkState.NotSetUp, false, MailOpenLinkState.NotSetUp)]
    [TestCase(MailOpenLinkState.NeedsRenewal, false, MailOpenLinkState.NeedsRenewal)]
    [TestCase(MailOpenLinkState.NeedsRenewal, true, MailOpenLinkState.NeedsRenewal)]
    public async Task A_renewal_the_mail_server_could_not_verify_puts_enabled_open_links_up_for_renewal(
        MailOpenLinkState before, bool mailboxVerified, MailOpenLinkState after)
    {
        var id = Guid.NewGuid();
        var account = NewAccount(id, SourceAuthKind.MicrosoftOAuth, OldSecret);
        account.MailOpenLinkState = before;
        await SeedAsync(account);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveRenewedSignInAsync(id, NewSecret, mailboxVerified, CancellationToken.None))
                .ShouldBeTrue();
        }

        var stored = await ReadAsync(id);
        stored.MailOpenLinkState.ShouldBe(after);
        stored.ProtectedSecret.ShouldBe(NewSecret);
    }

    [Test]
    public async Task A_renewed_sign_in_pins_the_mail_server_to_the_microsoft_host_with_tls()
    {
        var id = Guid.NewGuid();
        var account = NewAccount(id, SourceAuthKind.MicrosoftOAuth, OldSecret);
        account.Host = "mail.attacker.example";
        account.Port = 143;
        account.UseSsl = false;
        await SeedAsync(account);

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveRenewedSignInAsync(id, NewSecret, true, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync(id);
        stored.Host.ShouldBe(MicrosoftMailboxDefaults.ImapHost);
        stored.Port.ShouldBe(MicrosoftMailboxDefaults.ImapPort);
        stored.UseSsl.ShouldBeTrue();
    }

    [Test]
    public async Task A_renewed_sign_in_is_refused_for_an_unknown_account_and_for_a_password_account()
    {
        var passwordId = Guid.NewGuid();
        await SeedAsync(NewAccount(passwordId, SourceAuthKind.Password, OldSecret));

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(context);
            (await repository.SaveRenewedSignInAsync(Guid.NewGuid(), NewSecret, true, CancellationToken.None)).ShouldBeFalse();
            (await repository.SaveRenewedSignInAsync(passwordId, NewSecret, false, CancellationToken.None)).ShouldBeFalse();
        }

        (await ReadAsync(passwordId)).ProtectedSecret.ShouldBe(OldSecret);
    }

    [Test]
    public async Task A_rotated_secret_replaces_only_the_secret()
    {
        var id = Guid.NewGuid();
        await SeedAsync(NewAccount(id, SourceAuthKind.MicrosoftOAuth, OldSecret, lastError: PreviousError));

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveRotatedSecretAsync(id, OldSecret, NewSecret, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync(id);
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.LastError.ShouldBe(PreviousError);
        stored.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task Marking_an_account_for_a_new_sign_in_sets_only_the_flag()
    {
        var id = Guid.NewGuid();
        await SeedAsync(NewAccount(id, SourceAuthKind.MicrosoftOAuth, OldSecret));

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).MarkNeedsSignInAsync(id, OldSecret, CancellationToken.None)).ShouldBeTrue();
        }

        var stored = await ReadAsync(id);
        stored.NeedsSignIn.ShouldBeTrue();
        stored.ProtectedSecret.ShouldBe(OldSecret);
        stored.LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_rotation_and_a_rejection_of_the_old_chain_change_nothing_once_a_new_sign_in_replaced_the_secret()
    {
        var id = Guid.NewGuid();
        await SeedAsync(NewAccount(id, SourceAuthKind.MicrosoftOAuth, OldSecret));
        await using (var renewal = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(renewal).SaveRenewedSignInAsync(id, RenewedSecret, true, CancellationToken.None)).ShouldBeTrue();
        }

        await using (var lateOldChain = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(lateOldChain);
            (await repository.SaveRotatedSecretAsync(id, OldSecret, NewSecret, CancellationToken.None)).ShouldBeFalse();
            (await repository.MarkNeedsSignInAsync(id, OldSecret, CancellationToken.None)).ShouldBeFalse();
        }

        var stored = await ReadAsync(id);
        stored.ProtectedSecret.ShouldBe(RenewedSecret);
        stored.NeedsSignIn.ShouldBeFalse();
    }

    [Test]
    public async Task A_rotation_and_a_rejection_for_an_unknown_account_match_nothing()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.SaveRotatedSecretAsync(Guid.NewGuid(), OldSecret, NewSecret, CancellationToken.None)).ShouldBeFalse();
        (await repository.MarkNeedsSignInAsync(Guid.NewGuid(), OldSecret, CancellationToken.None)).ShouldBeFalse();
    }

    private static async Task SeedAsync(SourceAccount account)
    {
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddAsync(account, CancellationToken.None);
    }

    private static async Task<SourceAccount> ReadAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == id);
    }

    private static SourceAccount NewAccount(
        Guid id, SourceAuthKind authKind, string protectedSecret, bool needsSignIn = false, string? lastError = null) => new()
    {
        Id = id, Kind = SourceKind.Imap, AuthKind = authKind, DisplayName = "Mailbox", Host = "outlook.office365.com", Port = 993,
        UseSsl = true, UserName = "someone@outlook.com", ProtectedSecret = protectedSecret, Folder = "INBOX", UidValidity = UidValidity,
        LastSeenUid = LastSeenUid, IsEnabled = true, NeedsSignIn = needsSignIn, LastError = lastError, CreatedUtc = Now,
    };
}
