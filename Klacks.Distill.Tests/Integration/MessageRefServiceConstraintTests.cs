// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The service verdict on a reference is consistent in the database itself: a key exactly when the authenticity is not None, a
/// notification reason only on a verified reference. A reference stored without a verdict reads as None.
/// </summary>
[TestFixture]
public class MessageRefServiceConstraintTests
{
    private const string Reason = "mention";

    private static readonly DateTime Now = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Account = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = Account, DisplayName = "A", Host = "imap.test", Port = 993, UseSsl = true, UserName = "u", ProtectedSecret = "x",
            Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.None, null)]
    [TestCase(null, ServiceAuthenticity.Verified, null)]
    [TestCase(null, ServiceAuthenticity.Failed, null)]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Failed, Reason)]
    [TestCase(null, ServiceAuthenticity.None, Reason)]
    public async Task An_inconsistent_verdict_is_refused(string? key, ServiceAuthenticity authenticity, string? reason)
    {
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(Reference(key, authenticity, reason));

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [TestCase(null, ServiceAuthenticity.None, null)]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Verified, null)]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Verified, Reason)]
    [TestCase(KnownServices.GitHubKey, ServiceAuthenticity.Failed, null)]
    public async Task A_consistent_verdict_is_stored_and_read_back(string? key, ServiceAuthenticity authenticity, string? reason)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.MessageRefs.Add(Reference(key, authenticity, reason));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        var stored = await check.MessageRefs.AsNoTracking().SingleAsync();
        stored.ServiceKey.ShouldBe(key);
        stored.ServiceAuthenticity.ShouldBe(authenticity);
        stored.ServiceReason.ShouldBe(reason);
    }

    private static MessageRef Reference(string? key, ServiceAuthenticity authenticity, string? reason) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = Account, ExternalId = "7:1", Platform = MessagePlatform.Mail, ReceivedUtc = Now,
        State = ProcessingState.Distilled, CreatedUtc = Now, ServiceKey = key, ServiceAuthenticity = authenticity, ServiceReason = reason,
    };
}
