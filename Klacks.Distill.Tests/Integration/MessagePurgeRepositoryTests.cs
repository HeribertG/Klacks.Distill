// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The selects and the one transaction per batch of the purge repository, on the test database: mail references removed or bared
/// (without their Message-ID and service verdict), chat references removed or left with only their note deleted, and chat references without a note listed
/// once their message is older than the retention floor, exactly the ones the chat re-read leaves out.
/// </summary>
[TestFixture]
public class MessagePurgeRepositoryTests
{
    private const long Validity = 7;

    private static readonly DateTime Written = PurgeSeed.Written;
    private static readonly TimeSpan Retention = TimeSpan.FromDays(PipelineDefaults.NoteRetentionDays);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid LinkedDeviceAccount = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly string LinkedDeviceOldId = $"{LinkedDeviceTestData.AnnaKey}:3EB0A1";
    private static readonly string LinkedDeviceYoungId = $"{LinkedDeviceTestData.AnnaKey}:3EB0A2";

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await PurgeSeed.AddMailAccountAsync(MailAccount, Validity, 1000);
        await PurgeSeed.AddSlackAccountAsync(SlackAccount);
    }

    [Test]
    public async Task A_note_is_listed_at_its_expiry_and_not_a_second_before()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, "7:10", Written);
        await using var context = TestDatabase.CreateContext();
        var repository = new MessagePurgeRepository(context);

        (await repository.ListWithExpiredNoteAsync(Written + Retention - TimeSpan.FromSeconds(1), 10, CancellationToken.None)).ShouldBeEmpty();
        var due = await repository.ListWithExpiredNoteAsync(Written + Retention, 10, CancellationToken.None);

        var candidate = due.Single();
        candidate.ExternalId.ShouldBe("7:10");
        candidate.HasNote.ShouldBeTrue();
        candidate.AccountKind.ShouldBe(SourceKind.Imap);
        candidate.ReceivedUtc.ShouldBe(Written);
        candidate.AccountUidValidity.ShouldBe(Validity);
        candidate.AccountLastSeenUid.ShouldBe(1000);
    }

    [Test]
    public async Task Expired_notes_come_oldest_expiry_first_and_the_take_is_respected()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, "7:3", Written.AddDays(3));
        await PurgeSeed.AddNoteAsync(MailAccount, "7:1", Written.AddDays(1));
        await PurgeSeed.AddNoteAsync(MailAccount, "7:2", Written.AddDays(2));
        await using var context = TestDatabase.CreateContext();

        var due = await new MessagePurgeRepository(context).ListWithExpiredNoteAsync(Written.AddDays(200), 2, CancellationToken.None);

        due.Select(candidate => candidate.ExternalId).ShouldBe(["7:1", "7:2"]);
    }

    [Test]
    public async Task A_reference_without_a_note_is_listed_by_its_own_age_and_one_with_a_young_note_is_not()
    {
        var now = Written.AddDays(100);
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:11", ProcessingState.Pending, now.AddDays(-90));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:12", ProcessingState.Failed, now.AddDays(-90).AddSeconds(1));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:13", ProcessingState.Bulk, now.AddDays(-120));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:14", ProcessingState.Expired, now.AddDays(-120), null);
        await PurgeSeed.AddNoteAsync(MailAccount, "7:15", writtenUtc: now.AddDays(-5), referenceCreatedUtc: now.AddDays(-95));
        await using var context = TestDatabase.CreateContext();

        var floor = now.AddDays(-PipelineDefaults.NoteRetentionDays);
        var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(floor, 10, CancellationToken.None);

        due.Select(candidate => candidate.ExternalId).ShouldBe(["7:13", "7:11"]);
        due.ShouldAllBe(candidate => !candidate.HasNote);
    }

    [Test]
    public async Task A_chat_reference_without_a_note_is_listed_only_once_its_message_is_older_than_the_floor()
    {
        var now = Written.AddDays(100);
        var floor = now.AddDays(-PipelineDefaults.NoteRetentionDays);
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, PurgeSeed.ChatId, ProcessingState.Pending, now.AddDays(-95), ChatContext.DirectMessage, MessagePlatform.Slack,
            receivedUtc: floor);
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, ChatMessageId.Build(PurgeSeed.ChatConversation, "1795766400.000002"), ProcessingState.Pending, now.AddDays(-95),
            ChatContext.DirectMessage, MessagePlatform.Slack, receivedUtc: floor.AddSeconds(1));
        await using var context = TestDatabase.CreateContext();

        var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(floor, 10, CancellationToken.None);

        due.Select(candidate => candidate.ExternalId).ShouldBe([PurgeSeed.ChatId]);
        due.Single().AccountKind.ShouldBe(SourceKind.Slack);
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task A_linked_device_reference_without_a_note_is_listed_only_once_its_message_is_older_than_the_floor(SourceKind kind)
    {
        var now = Written.AddDays(100);
        var floor = now.AddDays(-PipelineDefaults.NoteRetentionDays);
        var platform = PurgeSeed.LinkedDevicePlatformOf(kind);
        await PurgeSeed.AddLinkedDeviceAccountAsync(LinkedDeviceAccount, kind);
        await PurgeSeed.AddWaitingRefAsync(
            LinkedDeviceAccount, LinkedDeviceOldId, ProcessingState.Distilled, now.AddDays(-95), ChatContext.DirectMessage, platform,
            receivedUtc: floor);
        await PurgeSeed.AddWaitingRefAsync(
            LinkedDeviceAccount, LinkedDeviceYoungId, ProcessingState.Distilled, now.AddDays(-95), ChatContext.DirectMessage, platform,
            receivedUtc: floor.AddSeconds(1));
        await using var context = TestDatabase.CreateContext();

        var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(floor, 10, CancellationToken.None);

        due.Select(candidate => candidate.ExternalId).ShouldBe([LinkedDeviceOldId]);
        due.Single().AccountKind.ShouldBe(kind);
    }

    [Test]
    public async Task An_old_pending_chat_reference_the_re_read_leaves_out_is_listed_for_the_purge_however_young_the_reference_is()
    {
        var now = Written.AddDays(100);
        var floor = RetentionFloor.Of(now, PipelineDefaults.NoteRetentionDays);
        var atFloor = ChatMessageId.Build(PurgeSeed.ChatConversation, "1795766400.000003");
        var afterFloor = ChatMessageId.Build(PurgeSeed.ChatConversation, "1795766400.000004");
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, atFloor, ProcessingState.Pending, now.AddDays(-1), ChatContext.DirectMessage, MessagePlatform.Slack, receivedUtc: floor);
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, afterFloor, ProcessingState.Pending, now.AddDays(-1), ChatContext.DirectMessage, MessagePlatform.Slack,
            receivedUtc: floor.AddSeconds(1));
        await using var context = TestDatabase.CreateContext();

        var purged = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(floor, 10, CancellationToken.None);
        var reread = await new MessageRepository(context).ListPendingChatAsync(SlackAccount, [], floor, 10, CancellationToken.None);

        purged.Select(candidate => candidate.ExternalId).ShouldBe([atFloor]);
        reread.Select(message => message.ExternalId).ShouldBe([afterFloor]);
    }

    [Test]
    public async Task A_failed_chat_reference_the_failed_list_shows_waits_for_its_own_ninety_days_however_old_its_message_is()
    {
        var now = Written.AddDays(100);
        var floor = RetentionFloor.Of(now, PipelineDefaults.NoteRetentionDays);
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, PurgeSeed.ChatId, ProcessingState.Failed, now.AddDays(-1), ChatContext.DirectMessage, MessagePlatform.Slack,
            receivedUtc: floor);
        await using var context = TestDatabase.CreateContext();

        var due = await new MessagePurgeRepository(context).ListWaitingOlderThanAsync(floor, 10, CancellationToken.None);

        due.ShouldBeEmpty();
    }

    [Test]
    public async Task Bare_mail_references_are_listed_and_nothing_else()
    {
        var now = Written.AddDays(100);
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:20", ProcessingState.Expired, now.AddDays(-120));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:21", ProcessingState.Failed, now.AddDays(-120));
        await PurgeSeed.AddWaitingRefAsync(
            SlackAccount, PurgeSeed.ChatId, ProcessingState.Pending, now.AddDays(-120), ChatContext.DirectMessage, MessagePlatform.Slack);
        await using var context = TestDatabase.CreateContext();

        var bare = await new MessagePurgeRepository(context).ListBareMailAsync(0, 10, CancellationToken.None);

        bare.Select(candidate => candidate.ExternalId).ShouldBe(["7:20"]);
    }

    [Test]
    public async Task Bare_references_of_a_disabled_account_are_not_listed_so_they_cannot_fill_the_batch()
    {
        var now = Written.AddDays(100);
        var disabled = Guid.Parse("55555555-5555-5555-5555-555555555555");
        await PurgeSeed.AddMailAccountAsync(disabled, Validity, 1, isEnabled: false);
        await PurgeSeed.AddWaitingRefAsync(disabled, "7:30", ProcessingState.Expired, now.AddDays(-200));
        await PurgeSeed.AddWaitingRefAsync(MailAccount, "7:31", ProcessingState.Expired, now.AddDays(-120));
        await using var context = TestDatabase.CreateContext();

        var bare = await new MessagePurgeRepository(context).ListBareMailAsync(0, 1, CancellationToken.None);

        bare.Select(candidate => candidate.ExternalId).ShouldBe(["7:31"]);
    }

    [Test]
    public async Task Removing_a_reference_deletes_its_note_and_leaves_every_other_row_and_every_cursor_alone()
    {
        var removed = await PurgeSeed.AddNoteAsync(MailAccount, "7:10", Written);
        await PurgeSeed.AddNoteAsync(MailAccount, "7:11", Written);
        await PurgeSeed.AddCursorAsync(SlackAccount, "1795766000.000009");
        var cursorsBefore = await PurgeSeed.CursorsAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([removed], [], [], CancellationToken.None);
        }

        (await PurgeSeed.RefsAsync()).Select(message => message.ExternalId).ShouldBe(["7:11"]);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(1);
        (await PurgeSeed.CursorsAsync()).ShouldBe(cursorsBefore);
    }

    [Test]
    public async Task Removing_a_chat_reference_deletes_its_note_with_it()
    {
        var removed = await PurgeSeed.AddNoteAsync(SlackAccount, PurgeSeed.ChatId, Written, ChatContext.GroupMessage, MessagePlatform.Slack);
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([removed], [], [], CancellationToken.None);
        }

        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task Removing_a_linked_device_reference_deletes_its_note_with_it(SourceKind kind)
    {
        await PurgeSeed.AddLinkedDeviceAccountAsync(LinkedDeviceAccount, kind);
        var removed = await PurgeSeed.AddNoteAsync(
            LinkedDeviceAccount, LinkedDeviceOldId, Written, ChatContext.DirectMessage, PurgeSeed.LinkedDevicePlatformOf(kind));
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([removed], [], [], CancellationToken.None);
        }

        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Baring_a_mail_reference_deletes_its_note_and_keeps_only_ids_and_times_without_the_message_id()
    {
        var bared = await PurgeSeed.AddNoteAsync(MailAccount, "7:2000", Written);
        (await PurgeSeed.RefsAsync()).Single().InternetMessageId.ShouldBe(PurgeSeed.MessageIdMarker);
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([], [bared], [], CancellationToken.None);
        }

        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        var reference = (await PurgeSeed.RefsAsync()).Single();
        reference.Id.ShouldBe(bared);
        reference.State.ShouldBe(ProcessingState.Expired);
        PurgeSeed.HoldsNoText(reference).ShouldBeTrue();
        reference.InternetMessageId.ShouldBeNull();
        reference.ExternalId.ShouldBe("7:2000");
        reference.SourceAccountId.ShouldBe(MailAccount);
        reference.Platform.ShouldBe(MessagePlatform.Mail);
        reference.ReceivedUtc.ShouldBe(Written);
        reference.CreatedUtc.ShouldBe(Written);
    }

    [Test]
    public async Task Baring_a_mail_reference_also_clears_its_service_verdict()
    {
        var bared = await PurgeSeed.AddNoteAsync(MailAccount, "7:2001", Written);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.MessageRefs.Where(message => message.Id == bared).ExecuteUpdateAsync(setters => setters
                .SetProperty(message => message.ServiceKey, KnownServices.GitHubKey)
                .SetProperty(message => message.ServiceAuthenticity, ServiceAuthenticity.Verified)
                .SetProperty(message => message.ServiceReason, "mention"));
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([], [bared], [], CancellationToken.None);
        }

        var reference = (await PurgeSeed.RefsAsync()).Single();
        reference.State.ShouldBe(ProcessingState.Expired);
        reference.ServiceKey.ShouldBeNull();
        reference.ServiceAuthenticity.ShouldBe(ServiceAuthenticity.None);
        reference.ServiceReason.ShouldBeNull();
    }

    [Test]
    public async Task A_reference_that_may_not_reach_a_model_stays_excluded_when_it_is_bared()
    {
        var bared = await PurgeSeed.AddNoteAsync(MailAccount, "7:2000", Written);
        await using (var context = TestDatabase.CreateContext())
        {
            await context.MessageRefs.Where(message => message.Id == bared)
                .ExecuteUpdateAsync(setters => setters.SetProperty(message => message.ExcludedFromAi, true));
            await new MessagePurgeRepository(context).ApplyAsync([], [bared], [], CancellationToken.None);
        }

        (await PurgeSeed.RefsAsync()).Single().ExcludedFromAi.ShouldBeTrue();
    }

    [Test]
    public async Task Deleting_only_the_note_leaves_the_reference_as_it_was()
    {
        var kept = await PurgeSeed.AddNoteAsync(SlackAccount, PurgeSeed.ChatId, Written, ChatContext.DirectMessage, MessagePlatform.Slack);
        var before = await PurgeSeed.RefsAsync();
        await using (var context = TestDatabase.CreateContext())
        {
            await new MessagePurgeRepository(context).ApplyAsync([], [], [kept], CancellationToken.None);
        }

        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        var after = (await PurgeSeed.RefsAsync()).Single();
        after.State.ShouldBe(before.Single().State);
        after.SenderName.ShouldBe(PurgeSeed.SenderMarker);
    }

    [Test]
    public async Task One_batch_can_remove_bare_and_delete_notes_together_and_an_empty_batch_does_nothing()
    {
        var removed = await PurgeSeed.AddNoteAsync(MailAccount, "7:10", Written);
        var bared = await PurgeSeed.AddNoteAsync(MailAccount, "7:2000", Written);
        var noteOnly = await PurgeSeed.AddNoteAsync(SlackAccount, PurgeSeed.ChatId, Written, ChatContext.DirectMessage, MessagePlatform.Slack);
        await using (var context = TestDatabase.CreateContext())
        {
            var repository = new MessagePurgeRepository(context);
            await repository.ApplyAsync([], [], [], CancellationToken.None);
            await repository.ApplyAsync([removed], [bared], [noteOnly], CancellationToken.None);
        }

        var references = await PurgeSeed.RefsAsync();
        references.Select(message => (message.ExternalId, message.State)).ShouldBe(
            [("7:2000", ProcessingState.Expired), (PurgeSeed.ChatId, ProcessingState.Distilled)], ignoreOrder: true);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }
}
