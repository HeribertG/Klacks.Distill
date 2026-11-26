// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class SourceAccountRemovalTests
{
    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private Guid _removedId;
    private Guid _keptId;
    private Guid _keptNoteRefId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _removedId = Guid.NewGuid();
        _keptId = Guid.NewGuid();
        var removedRef = NewRef(_removedId, "7:1", ProcessingState.Distilled);
        var removedFailed = NewRef(_removedId, "7:2", ProcessingState.Failed);
        var keptRef = NewRef(_keptId, "7:1", ProcessingState.Distilled);
        var keptPending = NewRef(_keptId, "7:2", ProcessingState.Pending);
        _keptNoteRefId = keptRef.Id;
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(NewAccount(_removedId, "Removed"), NewAccount(_keptId, "Kept"));
        context.MessageRefs.AddRange(removedRef, removedFailed, keptRef, keptPending);
        context.MessageNotes.AddRange(NewNote(removedRef.Id), NewNote(keptRef.Id));
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Removing_an_account_removes_its_references_and_notes_and_leaves_the_other_account_alone()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            var removed = await new SourceAccountRepository(context).RemoveAsync(_removedId, CancellationToken.None);

            removed.ShouldBeTrue();
        }

        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.Select(account => account.Id).ToListAsync()).ShouldBe([_keptId]);
        (await check.MessageRefs.Select(message => message.SourceAccountId).Distinct().ToListAsync()).ShouldBe([_keptId]);
        (await check.MessageRefs.CountAsync()).ShouldBe(2);
        (await check.MessageNotes.Select(note => note.MessageRefId).ToListAsync()).ShouldBe([_keptNoteRefId]);
    }

    [Test]
    public async Task Removing_an_unknown_account_changes_nothing_and_reports_false()
    {
        await using var context = TestDatabase.CreateContext();

        var removed = await new SourceAccountRepository(context).RemoveAsync(Guid.NewGuid(), CancellationToken.None);

        removed.ShouldBeFalse();
        (await context.SourceAccounts.CountAsync()).ShouldBe(2);
        (await context.MessageRefs.CountAsync()).ShouldBe(4);
        (await context.MessageNotes.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task An_account_is_found_by_id_only_when_it_exists()
    {
        await using var context = TestDatabase.CreateContext();
        var repository = new SourceAccountRepository(context);

        (await repository.FindAsync(_keptId, CancellationToken.None))!.DisplayName.ShouldBe("Kept");
        (await repository.FindAsync(Guid.NewGuid(), CancellationToken.None)).ShouldBeNull();
    }

    private static SourceAccount NewAccount(Guid id, string name) => new()
    {
        Id = id, Kind = SourceKind.Imap, DisplayName = name, Host = "imap.example.org", Port = 993, UseSsl = true,
        UserName = "me", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
    };

    private static MessageRef NewRef(Guid accountId, string externalId, ProcessingState state) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = "s", ReceivedUtc = Now, State = state, CreatedUtc = Now,
    };

    private static MessageNote NewNote(Guid messageRefId) => new()
    {
        Id = Guid.NewGuid(), MessageRefId = messageRefId, Topic = "Topic", Gist = "Gist", Importance = 3, Reason = "Reason",
        Language = "en", CreatedUtc = Now, ExpiresUtc = Now.AddDays(30),
    };
}
