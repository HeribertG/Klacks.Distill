// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A bare reference (state Expired, mail only) holds no text: the database refuses a row in that state with a sender name, a sender
/// address, a subject, a thread timestamp, a Message-ID or a chat context, or a service verdict. Every other state may hold them.
/// </summary>
[TestFixture]
public class MessageRefExpiredConstraintTests
{
    private const string MessageIdMarker = "<marker-7c1d@example.org>";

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

    [TestCase("Anna", "", "", null)]
    [TestCase("", "anna@example.org", "", null)]
    [TestCase("", "", "Subject marker", null)]
    [TestCase("", "", "", "1795766400.000001")]
    public async Task An_expired_reference_with_any_text_is_refused(string name, string address, string subject, string? threadTs)
    {
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(Reference(ProcessingState.Expired, name, address, subject, threadTs));

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Test]
    public async Task An_expired_reference_with_a_message_id_is_refused()
    {
        await using var context = TestDatabase.CreateContext();
        var reference = Reference(ProcessingState.Expired, string.Empty, string.Empty, string.Empty, null);
        reference.InternetMessageId = MessageIdMarker;
        context.MessageRefs.Add(reference);

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Test]
    public async Task An_expired_reference_with_a_chat_context_is_refused()
    {
        await using var context = TestDatabase.CreateContext();
        var reference = Reference(ProcessingState.Expired, string.Empty, string.Empty, string.Empty, null);
        reference.ChatContext = ChatContext.DirectMessage;
        context.MessageRefs.Add(reference);

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [TestCase(ServiceAuthenticity.Verified)]
    [TestCase(ServiceAuthenticity.Failed)]
    public async Task An_expired_reference_with_a_service_verdict_is_refused(ServiceAuthenticity authenticity)
    {
        await using var context = TestDatabase.CreateContext();
        var reference = Reference(ProcessingState.Expired, string.Empty, string.Empty, string.Empty, null);
        reference.ServiceKey = KnownServices.GitHubKey;
        reference.ServiceAuthenticity = authenticity;
        context.MessageRefs.Add(reference);

        await Should.ThrowAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Test]
    public async Task An_expired_reference_without_text_is_stored()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.MessageRefs.Add(Reference(ProcessingState.Expired, string.Empty, string.Empty, string.Empty, null));
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).State.ShouldBe(ProcessingState.Expired);
    }

    [TestCase(ProcessingState.Pending)]
    [TestCase(ProcessingState.Distilled)]
    [TestCase(ProcessingState.Bulk)]
    [TestCase(ProcessingState.Failed)]
    public async Task A_reference_in_any_other_state_may_hold_text(ProcessingState state)
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var reference = Reference(state, "Anna", "anna@example.org", "Subject marker", "1795766400.000001");
            reference.InternetMessageId = MessageIdMarker;
            context.MessageRefs.Add(reference);
            await context.SaveChangesAsync();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).Subject.ShouldBe("Subject marker");
    }

    private static MessageRef Reference(ProcessingState state, string name, string address, string subject, string? threadTs) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = Account, ExternalId = "7:1", Platform = MessagePlatform.Mail, SenderName = name,
        SenderAddress = address, Subject = subject, ReceivedUtc = Now, State = state, CreatedUtc = Now, ChatThreadTs = threadTs,
    };
}
