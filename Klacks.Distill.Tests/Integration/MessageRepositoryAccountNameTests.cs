// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MessageRepositoryAccountNameTests
{
    private const string PrivateName = "Private";
    private const string WorkName = "Work";
    private const int Attempts = 3;

    private static readonly DateTime Start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private Guid _privateId;
    private Guid _workId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _privateId = Guid.NewGuid();
        _workId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(NewAccount(_privateId, PrivateName), NewAccount(_workId, WorkName));
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Each_note_carries_the_id_and_name_of_its_own_account_and_the_order_is_unchanged()
    {
        var privateRef = NewRef(_privateId, "7:1", ProcessingState.Distilled, Start.AddHours(1), "Private first");
        var workRef = NewRef(_workId, "7:1", ProcessingState.Distilled, Start.AddHours(2), "Work second");
        var privateLater = NewRef(_privateId, "7:2", ProcessingState.Distilled, Start.AddHours(3), "Private third");
        await using (var context = TestDatabase.CreateContext())
        {
            context.MessageRefs.AddRange(privateRef, workRef, privateLater);
            context.MessageNotes.AddRange(NewNote(privateRef.Id), NewNote(workRef.Id), NewNote(privateLater.Id));
            await context.SaveChangesAsync();
        }

        await using var readContext = TestDatabase.CreateContext();
        var notes = (await new MessageRepository(readContext).ListNotesAsync(
            new NoteListFilter { Sort = NoteSort.Received, PageSize = ListPaging.MaxPageSize }, CancellationToken.None)).Items;

        notes.Select(note => note.Subject).ShouldBe(["Private third", "Work second", "Private first"]);
        notes.Select(note => note.SourceAccountName).ShouldBe([PrivateName, WorkName, PrivateName]);
        notes.Select(note => note.SourceAccountId).ShouldBe([_privateId, _workId, _privateId]);
    }

    [Test]
    public async Task Each_failed_message_carries_the_id_and_name_of_its_own_account_and_the_order_is_unchanged()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            context.MessageRefs.AddRange(
                NewRef(_privateId, "7:1", ProcessingState.Failed, Start.AddHours(1), "Private old"),
                NewRef(_workId, "7:1", ProcessingState.Failed, Start.AddHours(2), "Work new"),
                NewRef(_workId, "7:2", ProcessingState.Pending, Start.AddHours(3), "Work pending"));
            await context.SaveChangesAsync();
        }

        await using var readContext = TestDatabase.CreateContext();
        var failed = (await new MessageRepository(readContext).ListFailedAsync(
            new FailedListFilter { PageSize = ListPaging.MaxPageSize }, CancellationToken.None)).Items;

        failed.Select(item => item.Subject).ShouldBe(["Work new", "Private old"]);
        failed.Select(item => item.SourceAccountName).ShouldBe([WorkName, PrivateName]);
        failed.Select(item => item.SourceAccountId).ShouldBe([_workId, _privateId]);
    }

    private static SourceAccount NewAccount(Guid id, string name) => new()
    {
        Id = id, Kind = SourceKind.Imap, DisplayName = name, Host = "imap.example.org", Port = 993, UseSsl = true,
        UserName = "me", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Start,
    };

    private static MessageRef NewRef(Guid accountId, string externalId, ProcessingState state, DateTime received, string subject) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = subject, ReceivedUtc = received, State = state,
        Attempts = Attempts, CreatedUtc = received,
    };

    private static MessageNote NewNote(Guid messageRefId) => new()
    {
        Id = Guid.NewGuid(), MessageRefId = messageRefId, Topic = "Topic", Gist = "Gist", Importance = 3, Reason = "Reason",
        Language = "en", CreatedUtc = Start, ExpiresUtc = Start.AddDays(30),
    };
}
