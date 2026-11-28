// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MessageRefInternetMessageIdTests
{
    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_message_id_is_stored_and_an_account_starts_without_open_links()
    {
        var account = Account();
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(account);
            context.MessageRefs.Add(Ref(account.Id, "7:1", "<stored-id@example.org>"));
            context.MessageRefs.Add(Ref(account.Id, "7:2", null));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == "7:1")).InternetMessageId.ShouldBe("<stored-id@example.org>");
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == "7:2")).InternetMessageId.ShouldBeNull();
        (await check.SourceAccounts.SingleAsync()).MailOpenLinkState.ShouldBe(MailOpenLinkState.NotSetUp);
    }

    [Test]
    public async Task The_column_holds_exactly_the_field_limit_and_refuses_one_more()
    {
        var account = Account();
        var fits = $"<{new string('a', FieldLimits.InternetMessageIdLength - 2)}>";
        await using (var context = TestDatabase.CreateContext())
        {
            context.SourceAccounts.Add(account);
            context.MessageRefs.Add(Ref(account.Id, "7:1", fits));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).InternetMessageId.ShouldBe(fits);
        check.MessageRefs.Add(Ref(account.Id, "7:2", fits + "a"));
        await Should.ThrowAsync<DbUpdateException>(() => check.SaveChangesAsync());
    }

    private static SourceAccount Account() => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Mail",
        Host = "imap.example.org", Port = 993, UseSsl = true, UserName = "me@example.org", ProtectedSecret = "x", Folder = "INBOX",
        IsEnabled = true, CreatedUtc = Now,
    };

    private static MessageRef Ref(Guid accountId, string externalId, string? internetMessageId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mail, ReceivedUtc = Now,
        State = ProcessingState.Pending, CreatedUtc = Now, InternetMessageId = internetMessageId,
    };
}
