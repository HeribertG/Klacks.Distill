// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MessageRepositoryListTests
{
    private const int PageSizeOfTwo = 2;
    private const int SecondPage = 2;
    private const int FarPage = 50;
    private const int FirstPage = 1;
    private const int LowImportance = 2;
    private const int MidImportance = 3;
    private const int HighImportance = 5;
    private const int MinImportanceFilter = 4;
    private const int TotalNotes = 5;
    private const int NoteLifetimeDays = 30;
    private const int Attempts = 3;

    private static readonly DateTime Start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Deadline = new(2026, 12, 1);

    private Guid _privateId;
    private Guid _workId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _privateId = Guid.NewGuid();
        _workId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(NewAccount(_privateId, "Private"), NewAccount(_workId, "Work"));
        await context.SaveChangesAsync();
        await SeedNoteAsync(context, _privateId, "7:1", Start.AddHours(1), "P1 low", LowImportance, NoteKind.Notification, null);
        await SeedNoteAsync(context, _privateId, "7:2", Start.AddHours(2), "P2 high", HighImportance, NoteKind.Request, Deadline);
        await SeedNoteAsync(context, _workId, "7:1", Start.AddHours(3), "W1 mid", MidImportance, NoteKind.Reply, null);
        await SeedNoteAsync(context, _workId, "7:2", Start.AddHours(4), "W2 high", HighImportance, NoteKind.Notification, null);
        await SeedNoteAsync(context, _workId, "7:3", Start.AddHours(5), "W3 mid deadline", MidImportance, NoteKind.Request, Deadline);
    }

    [Test]
    public async Task By_default_the_most_important_come_first_and_newer_before_older_at_equal_importance()
    {
        var page = await ListAsync(new NoteListFilter());

        page.Items.Select(note => note.Subject).ShouldBe(["W2 high", "P2 high", "W3 mid deadline", "W1 mid", "P1 low"]);
        page.TotalCount.ShouldBe(TotalNotes);
        page.Page.ShouldBe(FirstPage);
    }

    [Test]
    public async Task Sorted_by_received_the_newest_come_first()
    {
        var page = await ListAsync(new NoteListFilter { Sort = NoteSort.Received });

        page.Items.Select(note => note.Subject).ShouldBe(["W3 mid deadline", "W2 high", "W1 mid", "P2 high", "P1 low"]);
    }

    [Test]
    public async Task Each_filter_narrows_the_list_and_the_total()
    {
        (await ListAsync(new NoteListFilter { MinImportance = MinImportanceFilter })).Items.Select(note => note.Subject)
            .ShouldBe(["W2 high", "P2 high"]);
        (await ListAsync(new NoteListFilter { Kind = NoteKind.Request })).TotalCount.ShouldBe(2);
        (await ListAsync(new NoteListFilter { AccountId = _privateId })).Items.ShouldAllBe(note => note.SourceAccountId == _privateId);
        (await ListAsync(new NoteListFilter { HasDeadline = true })).Items.ShouldAllBe(note => note.Deadline == Deadline);
        (await ListAsync(new NoteListFilter { HasDeadline = false })).TotalCount.ShouldBe(3);
        (await ListAsync(new NoteListFilter { AccountId = _workId, Kind = NoteKind.Request, HasDeadline = true })).Items
            .Select(note => note.Subject).ShouldBe(["W3 mid deadline"]);
    }

    [Test]
    public async Task A_page_returns_its_slice_and_the_total_of_all_matches()
    {
        var page = await ListAsync(new NoteListFilter { Page = SecondPage, PageSize = PageSizeOfTwo });
        var beyond = await ListAsync(new NoteListFilter { Page = FarPage, PageSize = PageSizeOfTwo });

        page.Items.Select(note => note.Subject).ShouldBe(["W3 mid deadline", "W1 mid"]);
        page.TotalCount.ShouldBe(TotalNotes);
        page.PageSize.ShouldBe(PageSizeOfTwo);
        beyond.Items.ShouldBeEmpty();
        beyond.TotalCount.ShouldBe(TotalNotes);
    }

    private static async Task<PagedList<NoteListItem>> ListAsync(NoteListFilter filter)
    {
        await using var context = TestDatabase.CreateContext();
        return await new MessageRepository(context).ListNotesAsync(filter, CancellationToken.None);
    }

    private static async Task SeedNoteAsync(
        DistillDbContext context, Guid accountId, string externalId, DateTime received, string subject, int importance, NoteKind kind,
        DateOnly? deadline)
    {
        var reference = NewRef(accountId, externalId, ProcessingState.Distilled, received, subject);
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = importance, Kind = kind,
            Deadline = deadline, Reason = "Reason", Language = "en", CreatedUtc = received, ExpiresUtc = received.AddDays(NoteLifetimeDays),
        });
        await context.SaveChangesAsync();
    }

    private static MessageRef NewRef(Guid accountId, string externalId, ProcessingState state, DateTime received, string subject) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = MessagePlatform.Mail,
        SenderName = "Anna", SenderAddress = "anna@example.org", Subject = subject, ReceivedUtc = received, State = state,
        Attempts = Attempts, CreatedUtc = received,
    };

    private static SourceAccount NewAccount(Guid id, string name) => new()
    {
        Id = id, Kind = SourceKind.Imap, DisplayName = name, Host = "imap.example.org", Port = 993, UseSsl = true,
        UserName = "me", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Start,
    };
}
