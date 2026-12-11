// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Rows that tie on every sort key (same received time, same importance) still page without overlap and without gaps, because the
/// message id is the last sort key of every list.
/// </summary>
[TestFixture]
public class MessageRepositoryTiePagingTests
{
    private const int TiedCount = 7;
    private const int PageSizeOfThree = 3;
    private const int ImportanceOfTiedNotes = 4;
    private const int NoteLifetimeDays = 30;
    private const int Attempts = 3;

    private static readonly DateTime Received = new(2026, 11, 20, 8, 0, 0, DateTimeKind.Utc);

    private Guid _accountId;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _accountId = Guid.NewGuid();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = _accountId, Kind = SourceKind.Imap, DisplayName = "Tie", Host = "imap.example.org", Port = 993, UseSsl = true,
            UserName = "me", ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = Received,
        });
        await context.SaveChangesAsync();
    }

    [TestCase(NoteSort.Importance)]
    [TestCase(NoteSort.Received)]
    public async Task Notes_that_tie_on_time_and_importance_page_without_overlap_or_gaps(NoteSort sort)
    {
        await SeedAsync(ProcessingState.Distilled);

        var all = await ListNotesAsync(new NoteListFilter { Sort = sort, PageSize = TiedCount });
        var paged = await PageThroughAsync(page => ListNotesAsync(new NoteListFilter { Sort = sort, Page = page, PageSize = PageSizeOfThree }), item => item.MessageRefId);

        paged.ShouldBe(all.Items.Select(item => item.MessageRefId));
        paged.Distinct().Count().ShouldBe(TiedCount);
        all.TotalCount.ShouldBe(TiedCount);
    }

    [TestCase(NoteSort.Importance)]
    [TestCase(NoteSort.Received)]
    public async Task A_focused_note_that_ties_on_time_and_importance_is_answered_with_the_page_that_holds_it(NoteSort sort)
    {
        await SeedAsync(ProcessingState.Distilled);
        var all = await ListNotesAsync(new NoteListFilter { Sort = sort, PageSize = TiedCount });

        foreach (var id in all.Items.Select(item => item.MessageRefId))
        {
            var page = await ListNotesAsync(new NoteListFilter { Sort = sort, PageSize = PageSizeOfThree, Focus = id });

            page.Items.Select(item => item.MessageRefId).ShouldContain(id);
        }
    }

    [Test]
    public async Task Bulk_messages_that_tie_on_time_page_without_overlap_or_gaps()
    {
        await SeedAsync(ProcessingState.Bulk);

        var all = await ListBulkAsync(new BulkListFilter { PageSize = TiedCount });
        var paged = await PageThroughAsync(page => ListBulkAsync(new BulkListFilter { Page = page, PageSize = PageSizeOfThree }), item => item.MessageRefId);

        paged.ShouldBe(all.Items.Select(item => item.MessageRefId));
        paged.Distinct().Count().ShouldBe(TiedCount);
    }

    [Test]
    public async Task Failed_messages_that_tie_on_time_page_without_overlap_or_gaps()
    {
        await SeedAsync(ProcessingState.Failed);

        var all = await ListFailedAsync(new FailedListFilter { PageSize = TiedCount });
        var paged = await PageThroughAsync(page => ListFailedAsync(new FailedListFilter { Page = page, PageSize = PageSizeOfThree }), item => item.MessageRefId);

        paged.ShouldBe(all.Items.Select(item => item.MessageRefId));
        paged.Distinct().Count().ShouldBe(TiedCount);
    }

    private static async Task<List<Guid>> PageThroughAsync<T>(Func<int, Task<PagedList<T>>> list, Func<T, Guid> idOf)
    {
        var ids = new List<Guid>();
        for (var page = 1; ; page++)
        {
            var result = await list(page);
            if (result.Items.Count == 0)
            {
                return ids;
            }

            ids.AddRange(result.Items.Select(idOf));
        }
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

    private static async Task<PagedList<FailedMessageItem>> ListFailedAsync(FailedListFilter request)
    {
        await using var context = TestDatabase.CreateContext();
        return await new MessageRepository(context).ListFailedAsync(request, CancellationToken.None);
    }

    private async Task SeedAsync(ProcessingState state)
    {
        await using var context = TestDatabase.CreateContext();
        for (var index = 0; index < TiedCount; index++)
        {
            var reference = new MessageRef
            {
                Id = Guid.NewGuid(), SourceAccountId = _accountId, ExternalId = $"7:{index}", Platform = MessagePlatform.Mail,
                SenderName = "Anna", SenderAddress = "anna@example.org", Subject = $"Tied {index}", ReceivedUtc = Received, State = state,
                Attempts = Attempts, CreatedUtc = Received,
            };
            context.MessageRefs.Add(reference);
            if (state == ProcessingState.Distilled)
            {
                context.MessageNotes.Add(new MessageNote
                {
                    Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = "Topic", Gist = "Gist", Importance = ImportanceOfTiedNotes,
                    Kind = NoteKind.Notification, Reason = "Reason", Language = "en", CreatedUtc = Received,
                    ExpiresUtc = Received.AddDays(NoteLifetimeDays),
                });
            }
        }

        await context.SaveChangesAsync();
    }
}
