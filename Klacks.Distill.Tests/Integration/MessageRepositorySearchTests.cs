// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

[TestFixture]
public class MessageRepositorySearchTests
{
    private const int NoteLifetimeDays = 30;
    private const int PageSizeOfOne = 1;
    private const int SecondPage = 2;
    private const int HighImportance = 5;
    private const int LowImportance = 2;

    private static readonly DateTime Start = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private Guid _privateId;
    private Guid _workId;
    private int _sequence;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _privateId = Guid.NewGuid();
        _workId = Guid.NewGuid();
        _sequence = 0;
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(NewAccount(_privateId, "Private box"), NewAccount(_workId, "Office mailbox"));
        await context.SaveChangesAsync();
    }

    [TestCase("Quarterly", "N-topic")]
    [TestCase("invoice", "N-gist")]
    [TestCase("signature", "N-action")]
    [TestCase("Bernhard", "N-sender")]
    [TestCase("bern@post", "N-address")]
    [TestCase("Lunch", "N-subject")]
    [TestCase("office", "N-mailbox")]
    public async Task A_note_matches_a_word_in_each_searched_field(string search, string expectedTag)
    {
        await SeedFieldNotesAsync();

        var page = await ListNotesAsync(new NoteListFilter { Search = search });

        page.Items.Select(note => note.Reason).ShouldBe([expectedTag]);
        page.TotalCount.ShouldBe(1);
    }

    [Test]
    public async Task The_note_search_ignores_case()
    {
        await SeedFieldNotesAsync();

        (await ListNotesAsync(new NoteListFilter { Search = "QUARTERLY" })).Items.Select(note => note.Reason).ShouldBe(["N-topic"]);
        (await ListNotesAsync(new NoteListFilter { Search = "lunch" })).Items.Select(note => note.Reason).ShouldBe(["N-subject"]);
    }

    [Test]
    public async Task Every_word_must_match_but_each_may_match_another_field()
    {
        await SeedNoteAsync(_workId, "Anna", "anna@example.org", "Offer", "Topic-a", "Gist", null, HighImportance);
        await SeedNoteAsync(_workId, "Anna", "anna@example.org", "Hello", "Topic-b", "Gist", null, HighImportance);

        var both = await ListNotesAsync(new NoteListFilter { Search = "anna  offer" });
        var none = await ListNotesAsync(new NoteListFilter { Search = "anna nothing-like-this" });

        both.Items.Select(note => note.Topic).ShouldBe(["Topic-a"]);
        both.TotalCount.ShouldBe(1);
        none.Items.ShouldBeEmpty();
        none.TotalCount.ShouldBe(0);
    }

    [Test]
    public async Task A_word_that_matches_nothing_gives_an_empty_page()
    {
        await SeedFieldNotesAsync();

        var page = await ListNotesAsync(new NoteListFilter { Search = "zzz-no-match" });

        page.Items.ShouldBeEmpty();
        page.TotalCount.ShouldBe(0);
    }

    [Test]
    public async Task A_blank_search_is_no_filter()
    {
        await SeedFieldNotesAsync();

        (await ListNotesAsync(new NoteListFilter { Search = "   " })).TotalCount.ShouldBe(7);
    }

    [Test]
    public async Task Percent_underscore_and_backslash_match_only_themselves()
    {
        await SeedNoteAsync(_workId, "Shop", "shop@example.org", "Save 50% now", "T-percent", "Gist", null, HighImportance);
        await SeedNoteAsync(_workId, "Shop", "shop@example.org", "Save 500 now", "T-digits", "Gist", null, HighImportance);
        await SeedNoteAsync(_workId, "Shop", "shop@example.org", "file_name", "T-underscore", "Gist", null, HighImportance);
        await SeedNoteAsync(_workId, "Shop", "shop@example.org", "fileXname", "T-letter", "Gist", null, HighImportance);
        await SeedNoteAsync(_workId, "Shop", "shop@example.org", "path c:\\temp", "T-backslash", "Gist", null, HighImportance);
        await SeedNoteAsync(_workId, "Shop", "shop@example.org", "path c:temp", "T-plain", "Gist", null, HighImportance);

        (await ListNotesAsync(new NoteListFilter { Search = "50%" })).Items.Select(note => note.Topic).ShouldBe(["T-percent"]);
        (await ListNotesAsync(new NoteListFilter { Search = "file_name" })).Items.Select(note => note.Topic).ShouldBe(["T-underscore"]);
        (await ListNotesAsync(new NoteListFilter { Search = "c:\\temp" })).Items.Select(note => note.Topic).ShouldBe(["T-backslash"]);
        (await ListNotesAsync(new NoteListFilter { Search = "%" })).Items.Select(note => note.Topic).ShouldBe(["T-percent"]);
    }

    [Test]
    public async Task Umlauts_match_themselves_but_are_not_transliterated()
    {
        await SeedNoteAsync(_workId, "Hans Müller", "hans@example.org", "Termin", "T-umlaut", "Gist", null, HighImportance);

        (await ListNotesAsync(new NoteListFilter { Search = "müller" })).Items.Select(note => note.Topic).ShouldBe(["T-umlaut"]);
        (await ListNotesAsync(new NoteListFilter { Search = "mueller" })).Items.ShouldBeEmpty();
    }

    [Test]
    public async Task The_search_combines_with_the_other_filters_the_sort_order_and_paging()
    {
        await SeedNoteAsync(_workId, "Anna", "anna@example.org", "Offer 1", "T-1", "Gist", null, HighImportance, Start.AddHours(1));
        await SeedNoteAsync(_workId, "Anna", "anna@example.org", "Offer 2", "T-2", "Gist", null, LowImportance, Start.AddHours(2));
        await SeedNoteAsync(_privateId, "Anna", "anna@example.org", "Offer 3", "T-3", "Gist", null, HighImportance, Start.AddHours(3));
        await SeedNoteAsync(_workId, "Bob", "bob@example.org", "Other", "T-4", "Gist", null, HighImportance, Start.AddHours(4));

        var work = await ListNotesAsync(new NoteListFilter { Search = "offer", AccountId = _workId });
        var byImportance = await ListNotesAsync(new NoteListFilter { Search = "offer" });
        var second = await ListNotesAsync(new NoteListFilter { Search = "offer", Sort = NoteSort.Received, Page = SecondPage, PageSize = PageSizeOfOne });

        work.Items.Select(note => note.Topic).ShouldBe(["T-1", "T-2"]);
        work.TotalCount.ShouldBe(2);
        byImportance.Items.Select(note => note.Topic).ShouldBe(["T-3", "T-1", "T-2"]);
        second.Items.Select(note => note.Topic).ShouldBe(["T-2"]);
        second.TotalCount.ShouldBe(3);
    }

    [TestCase("Bernhard", "Mail-sender")]
    [TestCase("BERN@POST", "Mail-address")]
    [TestCase("digest", "Weekly digest")]
    [TestCase("office", "Mail-mailbox")]
    public async Task A_bulk_message_matches_a_word_in_each_searched_field(string search, string expectedSubject)
    {
        await SeedFieldMessagesAsync(ProcessingState.Bulk);

        var page = await ListBulkAsync(new BulkListFilter { Search = search });

        page.Items.Select(item => item.Subject).ShouldBe([expectedSubject]);
        page.TotalCount.ShouldBe(1);
    }

    [TestCase("Bernhard", "Mail-sender")]
    [TestCase("bern@post", "Mail-address")]
    [TestCase("DIGEST", "Weekly digest")]
    [TestCase("office", "Mail-mailbox")]
    public async Task A_failed_message_matches_a_word_in_each_searched_field(string search, string expectedSubject)
    {
        await SeedFieldMessagesAsync(ProcessingState.Failed);

        var page = await ListFailedAsync(new FailedListFilter { Search = search });

        page.Items.Select(item => item.Subject).ShouldBe([expectedSubject]);
        page.TotalCount.ShouldBe(1);
    }

    [Test]
    public async Task The_bulk_search_combines_with_the_waiting_filter_and_paging()
    {
        await SeedMessageAsync(_workId, ProcessingState.Bulk, "Shop", "shop@example.org", "Sale 1", promoted: true);
        await SeedMessageAsync(_workId, ProcessingState.Bulk, "Shop", "shop@example.org", "Sale 2", promoted: false);
        await SeedMessageAsync(_workId, ProcessingState.Bulk, "Shop", "shop@example.org", "Sale 3", promoted: true);
        await SeedMessageAsync(_workId, ProcessingState.Bulk, "Club", "club@example.org", "News", promoted: true);

        var waiting = await ListBulkAsync(new BulkListFilter { Search = "sale", WaitingOnly = true });
        var second = await ListBulkAsync(new BulkListFilter { Search = "shop sale", Page = SecondPage, PageSize = PageSizeOfOne });

        waiting.Items.Select(item => item.Subject).ShouldBe(["Sale 3", "Sale 1"]);
        waiting.TotalCount.ShouldBe(2);
        second.Items.Select(item => item.Subject).ShouldBe(["Sale 2"]);
        second.TotalCount.ShouldBe(3);
    }

    [Test]
    public async Task The_failed_search_combines_with_paging_and_escapes_wildcards()
    {
        await SeedMessageAsync(_workId, ProcessingState.Failed, "Shop", "shop@example.org", "Save 50% today");
        await SeedMessageAsync(_workId, ProcessingState.Failed, "Shop", "shop@example.org", "Save 500 today");
        await SeedMessageAsync(_workId, ProcessingState.Failed, "Shop", "shop@example.org", "Save 50% tomorrow");

        var first = await ListFailedAsync(new FailedListFilter { Search = "50%", PageSize = PageSizeOfOne });

        first.Items.Select(item => item.Subject).ShouldBe(["Save 50% tomorrow"]);
        first.TotalCount.ShouldBe(2);
    }

    private async Task SeedFieldNotesAsync()
    {
        await SeedNoteAsync(_privateId, "Anna", "anna@example.org", "Hello", "Quarterly report", "Gist", null, HighImportance, tag: "N-topic");
        await SeedNoteAsync(_privateId, "Anna", "anna@example.org", "Hello", "Topic", "The invoice is due", null, HighImportance, tag: "N-gist");
        await SeedNoteAsync(_privateId, "Anna", "anna@example.org", "Hello", "Topic", "Gist", "Add your signature", HighImportance, tag: "N-action");
        await SeedNoteAsync(_privateId, "Bernhard", "anna@example.org", "Hello", "Topic", "Gist", null, HighImportance, tag: "N-sender");
        await SeedNoteAsync(_privateId, "Anna", "bern@post.example", "Hello", "Topic", "Gist", null, HighImportance, tag: "N-address");
        await SeedNoteAsync(_privateId, "Anna", "anna@example.org", "Lunch on Friday", "Topic", "Gist", null, HighImportance, tag: "N-subject");
        await SeedNoteAsync(_workId, "Anna", "anna@example.org", "Hello", "Topic", "Gist", null, HighImportance, tag: "N-mailbox");
    }

    private async Task SeedFieldMessagesAsync(ProcessingState state)
    {
        await SeedMessageAsync(_privateId, state, "Bernhard", "anna@example.org", "Mail-sender");
        await SeedMessageAsync(_privateId, state, "Anna", "bern@post.example", "Mail-address");
        await SeedMessageAsync(_privateId, state, "Anna", "anna@example.org", "Weekly digest");
        await SeedMessageAsync(_workId, state, "Anna", "anna@example.org", "Mail-mailbox");
    }

    private async Task SeedNoteAsync(
        Guid accountId, string senderName, string senderAddress, string subject, string topic, string gist, string? action, int importance,
        DateTime? received = null, string? tag = null)
    {
        _sequence++;
        var receivedUtc = received ?? Start.AddMinutes(_sequence);
        var reference = NewRef(accountId, ProcessingState.Distilled, senderName, senderAddress, subject, receivedUtc);
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = topic, Gist = gist,
            ExpectedAction = action, Importance = importance, Kind = NoteKind.Notification, Reason = tag ?? "Reason", Language = "en",
            CreatedUtc = receivedUtc, ExpiresUtc = receivedUtc.AddDays(NoteLifetimeDays),
        });
        await context.SaveChangesAsync();
    }

    private async Task SeedMessageAsync(
        Guid accountId, ProcessingState state, string senderName, string senderAddress, string subject, bool promoted = false)
    {
        var reference = NewRef(accountId, state, senderName, senderAddress, subject, Start.AddMinutes(++_sequence));
        reference.BulkPromoted = promoted;
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        await context.SaveChangesAsync();
    }

    private static async Task<PagedList<NoteListItem>> ListNotesAsync(NoteListFilter filter)
    {
        await using var context = TestDatabase.CreateContext();
        return await new MessageRepository(context).ListNotesAsync(filter, CancellationToken.None);
    }

    private static async Task<PagedList<BulkMessageItem>> ListBulkAsync(BulkListFilter filter)
    {
        await using var context = TestDatabase.CreateContext();
        return await new MessageRepository(context).ListBulkAsync(filter, CancellationToken.None);
    }

    private static async Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter filter)
    {
        await using var context = TestDatabase.CreateContext();
        return await new MessageRepository(context).ListFailedAsync(filter, CancellationToken.None);
    }

    private MessageRef NewRef(
        Guid accountId, ProcessingState state, string senderName, string senderAddress, string subject, DateTime received) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = $"7:{_sequence}", Platform = MessagePlatform.Mail,
        SenderName = senderName, SenderAddress = senderAddress, Subject = subject, ReceivedUtc = received, State = state,
        Attempts = PipelineDefaults.MaxMessageAttempts, CreatedUtc = received,
    };

    private static SourceAccount NewAccount(Guid id, string name) => new()
    {
        Id = id, Kind = SourceKind.Imap, DisplayName = name, Host = "imap.example.org", Port = 993, UseSsl = true,
        UserName = "me", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Start,
    };
}
