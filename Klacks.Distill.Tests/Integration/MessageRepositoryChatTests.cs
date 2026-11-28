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
public class MessageRepositoryChatTests
{
    private const int Take = 3;

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid SlackA = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackB = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid Mail = Guid.Parse("33333333-3333-3333-3333-333333333333");

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.AddRange(Account(SlackA, SourceKind.Slack, "U0AAAAA1"), Account(SlackB, SourceKind.Slack, "U0BBBBB1"), Account(Mail, SourceKind.Imap, null));
        await context.SaveChangesAsync();
    }

    [Test]
    public async Task Pending_chat_references_are_listed_oldest_first_without_the_ones_handled_in_this_pass()
    {
        await SeedAsync(
            Ref(SlackA, "D0A:1.000004", Now.AddMinutes(-4), ProcessingState.Pending, ChatContext.DirectMessage),
            Ref(SlackA, "D0A:1.000001", Now.AddMinutes(-9), ProcessingState.Pending, ChatContext.DirectMessage),
            Ref(SlackA, "D0A:1.000002", Now.AddMinutes(-8), ProcessingState.Pending, ChatContext.Mention, excludedFromAi: true),
            Ref(SlackA, "D0A:1.000003", Now.AddMinutes(-7), ProcessingState.Pending, ChatContext.ThreadReply),
            Ref(SlackA, "D0A:1.000005", Now.AddMinutes(-6), ProcessingState.Distilled, ChatContext.DirectMessage),
            Ref(SlackB, "D0B:1.000001", Now.AddMinutes(-9), ProcessingState.Pending, ChatContext.DirectMessage),
            Ref(Mail, "7:1", Now.AddMinutes(-9), ProcessingState.Pending, null));

        await using var context = TestDatabase.CreateContext();
        var repository = new MessageRepository(context);
        var pending = await repository.ListPendingChatAsync(SlackA, ["D0A:1.000003"], Now.AddDays(-1), Take, CancellationToken.None);

        pending.Select(message => message.ExternalId).ShouldBe(["D0A:1.000001", "D0A:1.000002", "D0A:1.000004"]);
        pending[1].ExcludedFromAi.ShouldBeTrue();

        pending[0].Attempts = 2;
        await repository.SaveStateAsync(pending[0], null, CancellationToken.None);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync(message => message.ExternalId == "D0A:1.000001")).Attempts.ShouldBe(2);
    }

    [Test]
    public async Task Pending_chat_references_at_or_before_the_floor_are_not_listed_and_take_no_slot()
    {
        var floor = Now.AddDays(-PipelineDefaults.NoteRetentionDays);
        await SeedAsync(
            Ref(SlackA, "D0A:1.000001", floor.AddDays(-2), ProcessingState.Pending, ChatContext.DirectMessage),
            Ref(SlackA, "D0A:1.000002", floor.AddDays(-1), ProcessingState.Pending, ChatContext.Mention, excludedFromAi: true),
            Ref(SlackA, "D0A:1.000003", floor, ProcessingState.Pending, ChatContext.ThreadReply),
            Ref(SlackA, "D0A:1.000004", floor.AddSeconds(1), ProcessingState.Pending, ChatContext.DirectMessage));

        await using var context = TestDatabase.CreateContext();
        var pending = await new MessageRepository(context).ListPendingChatAsync(SlackA, [], floor, Take, CancellationToken.None);

        pending.Select(message => message.ExternalId).ShouldBe(["D0A:1.000004"]);
    }

    [Test]
    public async Task The_external_ids_of_one_account_since_a_time_are_listed()
    {
        await SeedAsync(
            Ref(SlackA, "D0A:1.000001", Now.AddDays(-9), ProcessingState.Distilled, ChatContext.DirectMessage),
            Ref(SlackA, "D0A:1.000002", Now.AddDays(-2), ProcessingState.Failed, ChatContext.Mention),
            Ref(SlackA, "D0A:1.000003", Now, ProcessingState.Pending, ChatContext.ThreadReply),
            Ref(SlackB, "D0B:1.000001", Now, ProcessingState.Pending, ChatContext.DirectMessage));

        await using var context = TestDatabase.CreateContext();
        var ids = await new MessageRepository(context).ListExternalIdsSinceAsync(SlackA, Now.AddDays(-8), CancellationToken.None);

        ids.ShouldBe(["D0A:1.000002", "D0A:1.000003"], ignoreOrder: true);
    }

    [Test]
    public async Task The_lists_return_the_chat_context_and_whether_a_note_was_made_without_ai()
    {
        var noted = Ref(SlackA, "D0A:1.000001", Now, ProcessingState.Distilled, ChatContext.Mention, excludedFromAi: true);
        await SeedAsync(
            noted,
            Ref(SlackA, "D0A:1.000002", Now, ProcessingState.Failed, ChatContext.GroupMessage),
            Ref(SlackA, "D0A:1.000003", Now, ProcessingState.Bulk, ChatContext.ThreadReply));
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.MessageNotes.Add(new MessageNote
            {
                Id = Guid.NewGuid(), MessageRefId = noted.Id, Topic = "T", Gist = "G", Importance = 4, Kind = NoteKind.Notification,
                Reason = "R", Language = "und", CreatedUtc = Now, ExpiresUtc = Now.AddDays(1), WithoutAi = true,
                GistKind = NoteGistKind.Preview,
            });
            await seed.SaveChangesAsync();
        }

        await using var context = TestDatabase.CreateContext();
        var repository = new MessageRepository(context);
        var note = (await repository.ListNotesAsync(new NoteListFilter { PageSize = ListPaging.MaxPageSize }, CancellationToken.None)).Items.Single();
        var failed = (await repository.ListFailedAsync(new FailedListFilter { PageSize = ListPaging.MaxPageSize }, CancellationToken.None)).Items.Single();
        var bulk = (await repository.ListBulkAsync(new BulkListFilter { PageSize = ListPaging.MaxPageSize }, CancellationToken.None)).Items.Single();

        note.ChatContext.ShouldBe(ChatContext.Mention);
        note.WithoutAi.ShouldBeTrue();
        note.GistKind.ShouldBe(NoteGistKind.Preview);
        note.Platform.ShouldBe(MessagePlatform.Slack);
        failed.ChatContext.ShouldBe(ChatContext.GroupMessage);
        bulk.ChatContext.ShouldBe(ChatContext.ThreadReply);
    }

    [Test]
    public async Task A_reference_excluded_from_ai_is_never_selected_for_a_model()
    {
        var flagged = Ref(SlackA, "D0A:1.000001", Now, ProcessingState.Bulk, ChatContext.Mention, excludedFromAi: true);
        var allowed = Ref(SlackA, "D0A:1.000002", Now, ProcessingState.Bulk, ChatContext.Mention);
        await SeedAsync(flagged, allowed);

        await using var context = TestDatabase.CreateContext();
        var eligible = await context.MessageRefs.AiEligible().Select(message => message.Id).ToListAsync();
        var bulkForRecheck = await new MessageRepository(context).ListUncheckedBulkAsync(SlackA, 3, [], 10, CancellationToken.None);

        eligible.ShouldBe([allowed.Id]);
        bulkForRecheck.Select(message => message.Id).ShouldBe([allowed.Id]);
    }

    private static async Task SeedAsync(params MessageRef[] refs)
    {
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.AddRange(refs);
        await context.SaveChangesAsync();
    }

    private static SourceAccount Account(Guid id, SourceKind kind, string? userId) => new()
    {
        Id = id, Kind = kind, AuthKind = kind == SourceKind.Slack ? SourceAuthKind.SlackUserToken : SourceAuthKind.Password,
        DisplayName = id.ToString(), Host = "h", UseSsl = true, UserName = "u", ProtectedSecret = "x", IsEnabled = true,
        CreatedUtc = Now, ExternalTeamId = userId is null ? null : "T0TEAM01", ExternalUserId = userId,
    };

    private static MessageRef Ref(
        Guid accountId, string externalId, DateTime receivedUtc, ProcessingState state, ChatContext? context, bool excludedFromAi = false) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId,
        Platform = context is null ? MessagePlatform.Mail : MessagePlatform.Slack, SenderName = "Anna", SenderAddress = "U0ANNA01",
        Subject = "#general", ReceivedUtc = receivedUtc, State = state, CreatedUtc = Now, ChatContext = context,
        ExcludedFromAi = excludedFromAi,
    };
}
