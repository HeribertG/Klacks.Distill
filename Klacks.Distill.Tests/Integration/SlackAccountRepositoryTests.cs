// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class SlackAccountRepositoryTests
{
    private const string TeamId = "T0TEAM01";
    private const string UserId = "U0SELF01";
    private const string OldSecret = "old-protected";
    private const string NewSecret = "new-protected";
    private const string PreviousError = "SignInRequired";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_slack_account_is_stored_once_per_workspace_and_user()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddSlackAsync(Slack(UserId), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddSlackAsync(Slack(UserId), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddSlackAsync(Slack("U0OTHER1"), CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task Of_two_racing_adds_exactly_one_wins()
    {
        await using var first = TestDatabase.CreateContext();
        await using var second = TestDatabase.CreateContext();

        var results = await Task.WhenAll(
            new SourceAccountRepository(first).AddSlackAsync(Slack(UserId), CancellationToken.None),
            new SourceAccountRepository(second).AddSlackAsync(Slack(UserId), CancellationToken.None));

        results.Count(added => added).ShouldBe(1);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_row_committed_after_the_duplicate_check_is_caught_by_the_unique_index_alone()
    {
        var competitor = Slack(UserId);
        var interceptor = new CompetingRowInterceptor(competitor);
        var options = new DbContextOptionsBuilder<DistillDbContext>()
            .UseNpgsql(TestDatabase.ConnectionString)
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(interceptor)
            .Options;
        await using var context = new DistillDbContext(options);

        var added = await new SourceAccountRepository(context).AddSlackAsync(Slack(UserId), CancellationToken.None);

        interceptor.Fired.ShouldBeTrue();
        added.ShouldBeFalse();
        context.ChangeTracker.Entries().ShouldNotContain(entry => entry.State == EntityState.Added);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.Select(account => account.Id).ToListAsync()).ShouldBe([competitor.Id]);
    }

    [Test]
    public async Task A_renewed_token_is_stored_and_clears_flag_and_error_when_workspace_and_user_match()
    {
        var account = await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveRenewedSlackTokenAsync(account.Id, TeamId, UserId, NewSecret, CancellationToken.None))
                .ShouldBeTrue();
        }

        var stored = await ReadAsync(account.Id);
        stored.ProtectedSecret.ShouldBe(NewSecret);
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
    }

    [TestCase("T0OTHER1", UserId)]
    [TestCase(TeamId, "U0OTHER1")]
    public async Task A_renewal_for_another_workspace_or_user_changes_nothing(string teamId, string userId)
    {
        var account = await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).SaveRenewedSlackTokenAsync(account.Id, teamId, userId, NewSecret, CancellationToken.None))
                .ShouldBeFalse();
        }

        var stored = await ReadAsync(account.Id);
        stored.ProtectedSecret.ShouldBe(OldSecret);
        stored.NeedsSignIn.ShouldBeTrue();
        stored.LastError.ShouldBe(PreviousError);
    }

    [Test]
    public async Task The_processing_mode_is_stored_and_an_unknown_id_is_reported()
    {
        var account = await SeedAsync();

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(context);
            (await repository.SaveProcessingModeAsync(account.Id, SourceProcessingMode.NotifyOnly, false, CancellationToken.None)).ShouldBeTrue();
            (await repository.SaveProcessingModeAsync(Guid.NewGuid(), SourceProcessingMode.NotifyOnly, false, CancellationToken.None)).ShouldBeFalse();
        }

        var stored = await ReadAsync(account.Id);
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task A_mail_account_keeps_distill_whatever_mode_is_asked()
    {
        var mail = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Mail", Host = "imap.test",
            Port = 993, UseSsl = true, UserName = "user", ProtectedSecret = OldSecret, Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        };
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(mail);
            await context.SaveChangesAsync();
        }

        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(context);
            (await repository.SaveProcessingModeAsync(mail.Id, SourceProcessingMode.NotifyOnly, false, CancellationToken.None)).ShouldBeFalse();
            (await repository.SaveProcessingModeAsync(mail.Id, (SourceProcessingMode)7, false, CancellationToken.None)).ShouldBeFalse();
        }

        (await ReadAsync(mail.Id)).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
    }

    [TestCase("", UserId)]
    [TestCase(TeamId, "")]
    [TestCase(" ", UserId)]
    [TestCase(null, UserId)]
    [TestCase(TeamId, null)]
    public async Task A_slack_account_without_both_ids_is_refused_before_it_reaches_the_database(string? teamId, string? userId)
    {
        var account = Slack(UserId);
        account.ExternalTeamId = teamId;
        account.ExternalUserId = userId;
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(() => new SourceAccountRepository(context).AddSlackAsync(account, CancellationToken.None));

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_slack_account_with_another_sign_in_kind_is_refused()
    {
        var account = Slack(UserId);
        account.AuthKind = SourceAuthKind.Password;
        await using var context = TestDatabase.CreateContext();

        await Should.ThrowAsync<ArgumentException>(() => new SourceAccountRepository(context).AddSlackAsync(account, CancellationToken.None));
    }

    private static async Task<SourceAccount> SeedAsync()
    {
        var account = Slack(UserId);
        account.ProtectedSecret = OldSecret;
        account.NeedsSignIn = true;
        account.LastError = PreviousError;
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account;
    }

    private static async Task<SourceAccount> ReadAsync(Guid id)
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == id);
    }

    private static SourceAccount Slack(string userId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Workspace",
        Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = OldSecret, IsEnabled = true,
        CreatedUtc = Now, ExternalTeamId = TeamId, ExternalUserId = userId,
    };
}
