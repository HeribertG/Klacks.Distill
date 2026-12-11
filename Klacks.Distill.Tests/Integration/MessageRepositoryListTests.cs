// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MessageRepositoryListTests
{
    private const int PageSizeOfTwo = 2;
    private const int SecondPage = 2;
    private const int ThirdPage = 3;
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

    [Test]
    public async Task A_focused_note_is_answered_with_the_page_that_holds_it_under_the_same_filter_and_order()
    {
        var oldest = (await ListAsync(new NoteListFilter { Sort = NoteSort.Received })).Items.Last().MessageRefId;
        var oldestOfWork = (await ListAsync(new NoteListFilter { Sort = NoteSort.Received, AccountId = _workId })).Items.Last().MessageRefId;

        var page = await ListAsync(new NoteListFilter { Sort = NoteSort.Received, PageSize = PageSizeOfTwo, Focus = oldest });
        var ofWork = await ListAsync(
            new NoteListFilter { Sort = NoteSort.Received, AccountId = _workId, PageSize = PageSizeOfTwo, Focus = oldestOfWork });

        page.Page.ShouldBe(ThirdPage);
        page.Items.Select(note => note.MessageRefId).ShouldBe([oldest]);
        ofWork.Page.ShouldBe(SecondPage);
        ofWork.Items.Select(note => note.MessageRefId).ShouldBe([oldestOfWork]);
    }

    [Test]
    public async Task A_focused_note_outside_the_list_answers_the_page_asked_for()
    {
        var privateNote = (await ListAsync(new NoteListFilter { AccountId = _privateId })).Items.First().MessageRefId;
        var otherAccount = await ListAsync(
            new NoteListFilter { AccountId = _workId, Page = SecondPage, PageSize = PageSizeOfTwo, Focus = privateNote });
        var doneNote = (await ListAsync(new NoteListFilter { Sort = NoteSort.Received })).Items.First().MessageRefId;
        await using (var context = TestDatabase.CreateContext())
        {
            await context.MessageNotes.Where(note => note.MessageRefId == doneNote)
                .ExecuteUpdateAsync(setters => setters.SetProperty(note => note.DoneUtc, Start));
        }

        var done = await ListAsync(new NoteListFilter { PageSize = PageSizeOfTwo, Focus = doneNote });
        var unknown = await ListAsync(new NoteListFilter { PageSize = PageSizeOfTwo, Focus = Guid.NewGuid() });

        otherAccount.Page.ShouldBe(SecondPage);
        otherAccount.Items.ShouldNotBeEmpty();
        done.Page.ShouldBe(FirstPage);
        done.Items.Select(note => note.MessageRefId).ShouldNotContain(doneNote);
        unknown.Page.ShouldBe(FirstPage);
    }

    [Test]
    public async Task The_bulk_list_pages_and_the_waiting_filter_keeps_only_promoted_unchecked_messages()
    {
        await SeedBulkAsync(_workId, "8:1", Start.AddHours(1), "Checked", preChecked: true, promoted: false);
        await SeedBulkAsync(_workId, "8:2", Start.AddHours(2), "Waiting", preChecked: false, promoted: true);
        await SeedBulkAsync(_workId, "8:3", Start.AddHours(3), "Unchecked", preChecked: false, promoted: false);
        await SeedBulkAsync(_workId, "8:4", Start, "Promoted and checked", preChecked: true, promoted: true);

        await using var context = TestDatabase.CreateContext();
        var repository = new MessageRepository(context);
        var all = await repository.ListBulkAsync(new BulkListFilter(), CancellationToken.None);
        var waiting = await repository.ListBulkAsync(new BulkListFilter { WaitingOnly = true }, CancellationToken.None);
        var second = await repository.ListBulkAsync(new BulkListFilter { Page = SecondPage, PageSize = PageSizeOfTwo }, CancellationToken.None);

        all.Items.Select(item => item.Subject).ShouldBe(["Unchecked", "Waiting", "Checked", "Promoted and checked"]);
        all.TotalCount.ShouldBe(4);
        waiting.Items.Select(item => item.Subject).ShouldBe(["Waiting"]);
        waiting.TotalCount.ShouldBe(1);
        second.Items.Select(item => item.Subject).ShouldBe(["Checked", "Promoted and checked"]);
        second.TotalCount.ShouldBe(4);
    }

    [Test]
    public async Task The_failed_list_pages_newest_first_with_the_total()
    {
        await SeedFailedAsync(_privateId, "9:1", Start.AddHours(1), "Old");
        await SeedFailedAsync(_privateId, "9:2", Start.AddHours(2), "Middle");
        await SeedFailedAsync(_privateId, "9:3", Start.AddHours(3), "New");

        await using var context = TestDatabase.CreateContext();
        var page = await new MessageRepository(context).ListFailedAsync(new FailedListFilter { PageSize = PageSizeOfTwo }, CancellationToken.None);

        page.Items.Select(item => item.Subject).ShouldBe(["New", "Middle"]);
        page.TotalCount.ShouldBe(3);
    }

    [Test]
    public async Task By_default_only_open_notes_are_listed_and_a_done_one_only_in_its_tab()
    {
        await using (var context = TestDatabase.CreateContext())
        {
            await context.MessageNotes.Where(note => note.Importance == LowImportance)
                .ExecuteUpdateAsync(setters => setters.SetProperty(note => note.DoneUtc, Start));
        }

        var open = await ListAsync(new NoteListFilter());

        open.Items.Select(note => note.Subject).ShouldNotContain("P1 low");
        open.TotalCount.ShouldBe(TotalNotes - 1);
        (await ListAsync(new NoteListFilter { State = NoteStateFilter.Done })).Items.Select(note => note.Subject).ShouldBe(["P1 low"]);
        (await ListAsync(new NoteListFilter { State = NoteStateFilter.All })).TotalCount.ShouldBe(TotalNotes);
    }

    [Test]
    public async Task Received_before_keeps_only_notes_received_strictly_before_the_instant_whatever_its_offset()
    {
        var cut = new DateTimeOffset(Start.AddHours(3)).ToOffset(TimeSpan.FromHours(1));

        var page = await ListAsync(new NoteListFilter { ReceivedBefore = cut, Sort = NoteSort.Received });

        page.Items.Select(note => note.Subject).ShouldBe(["P2 high", "P1 low"]);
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

    private async Task SeedBulkAsync(Guid accountId, string externalId, DateTime received, string subject, bool preChecked, bool promoted)
    {
        var reference = NewRef(accountId, externalId, ProcessingState.Bulk, received, subject);
        reference.BulkPreChecked = preChecked;
        reference.BulkPromoted = promoted;
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
    }

    private async Task SeedFailedAsync(Guid accountId, string externalId, DateTime received, string subject)
    {
        var reference = NewRef(accountId, externalId, ProcessingState.Failed, received, subject);
        reference.Attempts = PipelineDefaults.MaxMessageAttempts;
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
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
