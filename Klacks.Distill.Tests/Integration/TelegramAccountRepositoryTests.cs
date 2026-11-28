// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class TelegramAccountRepositoryTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_second_account_for_the_same_telegram_user_is_not_added()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.AddTelegramAsync(Account("111"), CancellationToken.None)).ShouldBeTrue();
        (await repository.AddTelegramAsync(Account("111"), CancellationToken.None)).ShouldBeFalse();
        (await repository.AddTelegramAsync(Account("222"), CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task A_renewed_session_is_stored_only_for_the_same_telegram_user_clears_the_flag_and_keeps_the_cursors()
    {
        var account = Account("111");
        account.NeedsSignIn = true;
        account.LastError = "SignInRequired";
        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).AddTelegramAsync(account, CancellationToken.None);
            context.ChatCursors.Add(new ChatCursor
            {
                Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.DialogList, ConversationId = string.Empty,
                ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = "1764230400",
            });
            var reference = new MessageRef
            {
                Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "u42:7", Platform = MessagePlatform.Telegram,
                SenderName = "Anna", Subject = string.Empty, ReceivedUtc = Now, State = ProcessingState.Distilled, CreatedUtc = Now,
                ChatContext = ChatContext.DirectMessage, ExcludedFromAi = true,
            };
            context.MessageRefs.Add(reference);
            context.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Telegram", Gist = "Gist", Importance = 4, Reason = "Reason",
                Language = "en", Kind = NoteKind.Notification, CreatedUtc = Now, ExpiresUtc = Now.AddDays(90),
            });
            await context.SaveChangesAsync();
        }

        await using var write = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(write);
        (await repository.SaveRenewedTelegramSessionAsync(account.Id, "999", "protected", "other", CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveRenewedTelegramSessionAsync(Guid.NewGuid(), "111", "protected", "other", CancellationToken.None)).ShouldBeFalse();
        (await repository.SaveRenewedTelegramSessionAsync(account.Id, "111", "replaced-meanwhile", "other", CancellationToken.None))
            .ShouldBeFalse();
        await using (var unchanged = TestDatabase.CreateContext())
        {
            (await unchanged.SourceAccounts.AsNoTracking().SingleAsync()).ProtectedSecret.ShouldBe("protected");
        }

        (await repository.SaveRenewedTelegramSessionAsync(account.Id, "111", "protected", "renewed", CancellationToken.None)).ShouldBeTrue();

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        stored.ProtectedSecret.ShouldBe("renewed");
        stored.NeedsSignIn.ShouldBeFalse();
        stored.LastError.ShouldBeNull();
        stored.TelegramApiId.ShouldBe(12345);
        (await check.ChatCursors.CountAsync(cursor => cursor.SourceAccountId == account.Id)).ShouldBe(1);
        (await check.MessageRefs.CountAsync(reference => reference.SourceAccountId == account.Id)).ShouldBe(1);
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_never_touches_a_slack_account_with_the_same_user_id()
    {
        var slack = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", UseSsl = true,
            UserName = "anna", ProtectedSecret = "slack-secret", IsEnabled = true, ExternalTeamId = "T1", ExternalUserId = "111", CreatedUtc = Now,
        };
        await using (var context = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(context).AddSlackAsync(slack, CancellationToken.None);
        }

        await using var write = TestDatabase.CreateContext();
        (await new SourceAccountRepository(write).SaveRenewedTelegramSessionAsync(slack.Id, "111", "slack-secret", "renewed", CancellationToken.None))
            .ShouldBeFalse();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ProtectedSecret.ShouldBe("slack-secret");
    }

    [Test]
    public async Task A_protected_secret_over_the_limit_is_refused_and_nothing_is_written()
    {
        var tooLong = new string('p', FieldLimits.MaxProtectedSecretLength + 1);
        var account = Account("111");
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new SourceAccountRepository(context);
            var oversized = Account("333");
            oversized.ProtectedSecret = tooLong;
            await Should.ThrowAsync<ArgumentException>(() => repository.AddTelegramAsync(oversized, CancellationToken.None));
            await repository.AddTelegramAsync(account, CancellationToken.None);
        }

        await using (var write = TestDatabase.CreateContext())
        {
            await Should.ThrowAsync<ArgumentException>(
                () => new SourceAccountRepository(write).SaveRenewedTelegramSessionAsync(account.Id, "111", "protected", tooLong, CancellationToken.None));
        }

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync();
        stored.Id.ShouldBe(account.Id);
        stored.ProtectedSecret.ShouldBe("protected");
    }

    [Test]
    public async Task A_protected_secret_exactly_at_the_limit_is_stored()
    {
        var account = Account("111");
        account.ProtectedSecret = new string('p', FieldLimits.MaxProtectedSecretLength);
        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).AddTelegramAsync(account, CancellationToken.None)).ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ProtectedSecret.Length.ShouldBe(FieldLimits.MaxProtectedSecretLength);
    }

    [Test]
    public async Task The_database_refuses_a_repository_write_that_puts_a_telegram_account_into_distill_mode()
    {
        var account = Account("111");
        await using (var context = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(context).AddTelegramAsync(account, CancellationToken.None)).ShouldBeTrue();
        }

        await using (var write = TestDatabase.CreateContext())
        {
            var exception = await Should.ThrowAsync<PostgresException>(() => new SourceAccountRepository(write)
                .SaveProcessingModeAsync(account.Id, SourceProcessingMode.Distill, true, true, CancellationToken.None));
            exception.ConstraintName.ShouldBe("ck_source_account_telegram_mode");
        }

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    private static SourceAccount Account(string telegramUserId) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
        UseSsl = true, UserName = "Anna (…42)", ProtectedSecret = "protected", IsEnabled = true,
        ProcessingMode = SourceProcessingMode.NotifyOnly, ExternalUserId = telegramUserId, TelegramApiId = 12345, CreatedUtc = Now,
    };
}
