// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MessageRefUniquenessTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task The_same_external_id_cannot_be_stored_twice_for_one_account()
    {
        var accountId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = accountId, DisplayName = "Test", Host = "imap.test", Port = 993, UseSsl = true,
            UserName = "user", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        context.MessageRefs.Add(NewRef(accountId));
        await context.SaveChangesAsync();

        context.MessageRefs.Add(NewRef(accountId));

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private static MessageRef NewRef(Guid accountId) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = "1:42",
        SenderAddress = "a@b.test", Subject = "s", ReceivedUtc = Now, CreatedUtc = Now,
    };
}