// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database itself keeps the messenger invariants: only the known pairs of kind and sign-in kind, a Slack row always has both
/// ids, and <c>excluded_from_ai</c> never goes from true to false (the repository also keeps it true on its save path).
/// </summary>
[TestFixture]
public class MessengerSourceConstraintsTests
{
    private const string CheckViolation = "23514";
    private const string RaisedException = "P0001";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    private DistillDbContext _context = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
    }

    [TearDown]
    public async Task TearDown() => await _context.DisposeAsync();

    [TestCase(1, 0)]
    [TestCase(1, 1)]
    [TestCase(0, 2)]
    [TestCase(0, 99)]
    [TestCase(1, 99)]
    [TestCase(7, 0)]
    public async Task A_row_whose_kind_and_sign_in_kind_are_not_a_known_pair_is_rejected(int kind, int authKind)
    {
        var exception = await Should.ThrowAsync<PostgresException>(() => InsertAccountAsync(kind, authKind, "'T0TEAM01'", "'U0SELF01'"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [TestCase("NULL", "'U0SELF01'")]
    [TestCase("'T0TEAM01'", "NULL")]
    [TestCase("''", "'U0SELF01'")]
    [TestCase("'T0TEAM01'", "'  '")]
    public async Task A_slack_row_without_both_ids_is_rejected(string teamId, string userId)
    {
        var exception = await Should.ThrowAsync<PostgresException>(
            () => InsertAccountAsync((int)SourceKind.Slack, (int)SourceAuthKind.SlackUserToken, teamId, userId));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [TestCase(0, 0, "NULL", "NULL")]
    [TestCase(0, 1, "NULL", "NULL")]
    [TestCase(1, 2, "'T0TEAM01'", "'U0SELF01'")]
    public async Task The_known_pairs_are_stored(int kind, int authKind, string teamId, string userId)
    {
        await InsertAccountAsync(kind, authKind, teamId, userId);

        (await _context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [TestCase(1)]
    [TestCase(7)]
    public async Task A_mail_row_with_a_mode_other_than_distill_is_rejected(int mode)
    {
        var exception = await Should.ThrowAsync<PostgresException>(() => _context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, " +
            "is_enabled, needs_sign_in, created_utc, processing_mode, notify_preview_enabled) " +
            $"VALUES (gen_random_uuid(), {(int)SourceKind.Imap}, {(int)SourceAuthKind.Password}, 'A', 'host.test', 993, true, 'u', 'x', 'INBOX', true, false, now(), {mode}, true)"));

        exception.SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Clearing_the_ai_exclusion_through_the_context_fails_and_setting_it_is_allowed()
    {
        var messageRef = await SeedRefAsync(excludedFromAi: false);
        messageRef.ExcludedFromAi = true;
        await _context.SaveChangesAsync();

        await using var other = TestDatabase.CreateContext();
        var exception = await Should.ThrowAsync<PostgresException>(() => other.MessageRefs
            .Where(stored => stored.Id == messageRef.Id)
            .ExecuteUpdateAsync(setters => setters.SetProperty(stored => stored.ExcludedFromAi, false)));

        exception.SqlState.ShouldBe(RaisedException);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).ExcludedFromAi.ShouldBeTrue();
    }

    [Test]
    public async Task The_repository_save_path_keeps_the_ai_exclusion()
    {
        var messageRef = await SeedRefAsync(excludedFromAi: true);
        var repository = new MessageRepository(_context);

        messageRef.ExcludedFromAi = false;
        messageRef.Attempts = 1;
        await repository.SaveStateAsync(messageRef, null, CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.SingleAsync();
        stored.ExcludedFromAi.ShouldBeTrue();
        stored.Attempts.ShouldBe(1);
    }

    [Test]
    public void The_model_has_no_change_that_a_migration_does_not_carry()
    {
        _context.Database.HasPendingModelChanges().ShouldBeFalse();
    }

    private Task InsertAccountAsync(int kind, int authKind, string teamId, string userId) =>
        _context.Database.ExecuteSqlRawAsync(
            "INSERT INTO source_account (id, kind, auth_kind, display_name, host, port, use_ssl, user_name, protected_secret, folder, " +
            "is_enabled, needs_sign_in, created_utc, processing_mode, notify_preview_enabled, external_team_id, external_user_id) " +
            $"VALUES (gen_random_uuid(), {kind}, {authKind}, 'A', 'host.test', 0, true, 'u', 'x', '', true, false, now(), 0, true, {teamId}, {userId})");

    private async Task<MessageRef> SeedRefAsync(bool excludedFromAi)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = "x", IsEnabled = true, CreatedUtc = Now,
            ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01",
        };
        var messageRef = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "D0CONV01:1700000000.000100", Platform = MessagePlatform.Slack,
            SenderName = "Anna", Subject = "Anna", ReceivedUtc = Now, State = ProcessingState.Pending, CreatedUtc = Now,
            ChatContext = ChatContext.DirectMessage, ExcludedFromAi = excludedFromAi,
        };
        _context.SourceAccounts.Add(account);
        _context.MessageRefs.Add(messageRef);
        await _context.SaveChangesAsync();
        return messageRef;
    }
}
