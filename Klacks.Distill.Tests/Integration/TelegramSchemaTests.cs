// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The database keeps the Telegram invariants of migration TelegramSource: a Telegram row is always NotifyOnly and carries its api_id
/// and Telegram user id, one Distill account per Telegram user, a Telegram reference is always excluded from AI, and the protected
/// secret column takes a long session.
/// </summary>
[TestFixture]
public class TelegramSchemaTests
{
    private const string CheckViolation = "23514";
    private const string UniqueViolation = "23505";
    private const int LongSecretLength = 20000;

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_valid_telegram_row_is_stored()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(TelegramAccount("111111"));

        await context.SaveChangesAsync();

        (await context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_telegram_row_in_distill_mode_is_accepted()
    {
        await using var context = TestDatabase.CreateContext();
        var account = TelegramAccount("111111");
        account.ProcessingMode = SourceProcessingMode.Distill;
        context.SourceAccounts.Add(account);

        await context.SaveChangesAsync();

        (await context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    [TestCase(null, "111111")]
    [TestCase(0, "111111")]
    [TestCase(12345, null)]
    [TestCase(12345, " ")]
    public async Task A_telegram_row_without_api_id_or_telegram_user_is_rejected(int? apiId, string? userId)
    {
        var account = TelegramAccount(userId);
        account.TelegramApiId = apiId;

        (await SaveFailureAsync(account)).ShouldBe(CheckViolation);
    }

    [Test]
    public async Task Two_distill_accounts_for_the_same_telegram_user_are_rejected()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(TelegramAccount("111111"));
            await context.SaveChangesAsync();
        }

        (await SaveFailureAsync(TelegramAccount("111111"))).ShouldBe(UniqueViolation);
    }

    [Test]
    public async Task A_telegram_reference_that_is_not_excluded_from_ai_is_rejected()
    {
        var account = TelegramAccount("111111");
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(account);
            await context.SaveChangesAsync();
        }

        await using var refs = TestDatabase.CreateContext();
        refs.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "u5:1", Platform = MessagePlatform.Telegram,
            ReceivedUtc = Now, CreatedUtc = Now, ChatContext = ChatContext.DirectMessage, ExcludedFromAi = false,
        });

        var exception = await Should.ThrowAsync<DbUpdateException>(() => refs.SaveChangesAsync());
        exception.InnerException.ShouldBeOfType<PostgresException>().SqlState.ShouldBe(CheckViolation);
    }

    [Test]
    public async Task A_telegram_reference_excluded_from_ai_is_stored()
    {
        var account = TelegramAccount("111111");
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = "u5:1", Platform = MessagePlatform.Telegram,
            ReceivedUtc = Now, CreatedUtc = Now, ChatContext = ChatContext.Reply, ExcludedFromAi = true,
        });

        await context.SaveChangesAsync();

        (await context.MessageRefs.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task The_protected_secret_column_takes_a_session_longer_than_the_old_limit()
    {
        var account = TelegramAccount("111111");
        account.ProtectedSecret = new string('a', LongSecretLength);
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);

        await context.SaveChangesAsync();

        (await context.SourceAccounts.AsNoTracking().SingleAsync()).ProtectedSecret.Length.ShouldBe(LongSecretLength);
    }

    private static async Task<string?> SaveFailureAsync(SourceAccount account)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        var exception = await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
        return (exception.InnerException as PostgresException)?.SqlState;
    }

    private static SourceAccount TelegramAccount(string? telegramUserId) => new()
    {
        Id = Guid.NewGuid(),
        Kind = SourceKind.Telegram,
        AuthKind = SourceAuthKind.TelegramSession,
        DisplayName = "Telegram",
        Host = string.Empty,
        UseSsl = true,
        UserName = "Anna (…42)",
        ProtectedSecret = "protected",
        IsEnabled = true,
        ProcessingMode = SourceProcessingMode.NotifyOnly,
        ExternalUserId = telegramUserId,
        TelegramApiId = 12345,
        CreatedUtc = Now,
    };
}
