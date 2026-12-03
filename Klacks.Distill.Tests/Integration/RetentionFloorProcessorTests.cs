// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The last line of the retention floor in the message processor: a message of a chat account received at or before the floor is
/// passed over before anything is stored, also when a reader delivers it, and the cursors the reader returned are stored as they are;
/// a mail account is not affected.
/// </summary>
[TestFixture]
public class RetentionFloorProcessorTests
{
    private const string SlackToken = "xoxp-1111-2222-token-marker-5f6a";
    private const string Conversation = "D0CONV01";
    private const string AnnaId = "U0ANNA01";
    private const string TelegramPeer = "u2000";
    private const long OldUid = 10;

    private static readonly DateTime Connected = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = Connected.AddDays(200);
    private static readonly DateTime Floor = RetentionFloor.Of(Now, PipelineDefaults.NoteRetentionDays);
    private static readonly DateTime Old = Floor.AddDays(-1);
    private static readonly DateTime Young = Floor.AddDays(1);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid TelegramAccount = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeChatSourceReader _chatReader = null!;
    private FakeSourceReader _mailReader = null!;
    private DataProtectionSecretProtector _protector = null!;
    private MovableClock _clock = null!;
    private FakeDistiller _distiller = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _chatReader = new FakeChatSourceReader();
        _mailReader = new FakeSourceReader();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _clock = new MovableClock(Now);
        _distiller = new FakeDistiller();
    }

    [Test]
    public async Task A_chat_message_older_than_the_floor_is_not_taken_and_the_cursor_the_reader_returned_is_stored()
    {
        await AddSlackAccountAsync();
        var nextCursorTs = SlackTimestamp.FromUtc(Young.AddMinutes(1));
        _chatReader.MessagesByAccount[SlackAccount] = [SlackMessage(Old), SlackMessage(Young)];
        _chatReader.NextCursorTs[SlackAccount] = nextCursorTs;

        var result = await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AnyAsync(message => message.ExternalId == SlackId(Old))).ShouldBeFalse();
        var young = await check.MessageRefs.AsNoTracking().SingleAsync();
        young.ExternalId.ShouldBe(SlackId(Young));
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == young.Id)).ShouldBe(1);
        (await check.ChatCursors.AsNoTracking().SingleAsync(cursor => cursor.CursorKind == ChatCursorKind.Conversation)).LastTs
            .ShouldBe(nextCursorTs);
        result.Fetched.ShouldBe(2);
        (result.Distilled + result.Notified).ShouldBe(1);
    }

    [Test]
    public async Task A_message_exactly_at_the_floor_is_not_taken()
    {
        await AddSlackAccountAsync();
        _chatReader.MessagesByAccount[SlackAccount] = [SlackMessage(Floor)];

        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_old_backlog_message_is_not_taken_and_not_counted_in_the_backlog()
    {
        await AddTelegramAccountAsync();
        _chatReader.MessagesByAccount[TelegramAccount] =
        [
            new SourceMessage(
                0, TelegramMessageId.Build(TelegramPeer, 1), "Anna", "2000", "Anna", Old, string.Empty, false, MessagePlatform.Telegram,
                ChatContext.DirectMessage, IsChatBacklog: true),
        ];

        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ChatBacklogTaken.ShouldBe(0);
    }

    [Test]
    public async Task An_old_mail_is_still_taken()
    {
        await AddMailAccountAsync();
        _mailReader.MessagesByAccount[MailAccount] =
        [
            new SourceMessage(
                OldUid, $"{FakeSourceReader.UidValidity}:{OldUid}", "Anna", "anna@example.org", "Subject", Old, "Body", false,
                MessagePlatform.Mail),
        ];

        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_stored_pending_chat_reference_older_than_the_floor_that_is_delivered_again_stays_pending_without_a_note()
    {
        await AddSlackAccountAsync();
        var stored = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = SlackId(Old), Platform = MessagePlatform.Slack,
            SenderName = "Anna", SenderAddress = AnnaId, Subject = "Anna", ReceivedUtc = Old, State = ProcessingState.Pending,
            Attempts = 1, CreatedUtc = Old, ChatContext = ChatContext.DirectMessage,
        };
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.MessageRefs.Add(stored);
            await seed.SaveChangesAsync();
        }

        _chatReader.MessagesByAccount[SlackAccount] = [SlackMessage(Old)];

        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        var after = await check.MessageRefs.AsNoTracking().SingleAsync();
        after.Id.ShouldBe(stored.Id);
        after.State.ShouldBe(ProcessingState.Pending);
        after.Attempts.ShouldBe(stored.Attempts);
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_pending_chat_reference_older_than_the_floor_that_is_not_delivered_again_is_never_re_read()
    {
        await AddSlackAccountAsync();
        var old = await SeedPendingAsync(SlackAccount, SlackId(Old), MessagePlatform.Slack, Old);
        var young = await SeedPendingAsync(SlackAccount, SlackId(Young), MessagePlatform.Slack, Young);
        _chatReader.MessagesByAccount[SlackAccount] = [];
        _chatReader.StoredMessages[old.ExternalId] = SlackMessage(Old);
        _chatReader.StoredMessages[young.ExternalId] = SlackMessage(Young);

        var result = await RunPassAsync();

        _chatReader.StoredFetches.ShouldBe([young.ExternalId]);
        _distiller.DistilledExternalIds.ShouldBe([young.ExternalId]);
        result.Distilled.ShouldBe(1);
        result.Notified.ShouldBe(0);
        await using var check = TestDatabase.CreateContext();
        var oldAfter = await check.MessageRefs.AsNoTracking().SingleAsync(message => message.Id == old.Id);
        oldAfter.State.ShouldBe(ProcessingState.Pending);
        oldAfter.Attempts.ShouldBe(old.Attempts);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == old.Id)).ShouldBe(0);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == young.Id)).ShouldBe(1);
    }

    [Test]
    public async Task A_pending_notify_only_chat_reference_older_than_the_floor_gets_no_template_note()
    {
        await AddTelegramAccountAsync();
        var old = await SeedPendingAsync(TelegramAccount, TelegramMessageId.Build(TelegramPeer, 1), MessagePlatform.Telegram, Old);
        var young = await SeedPendingAsync(TelegramAccount, TelegramMessageId.Build(TelegramPeer, 2), MessagePlatform.Telegram, Young);
        _chatReader.MessagesByAccount[TelegramAccount] = [];

        var result = await RunPassAsync();

        result.Notified.ShouldBe(1);
        _chatReader.StoredFetches.ShouldBeEmpty();
        _distiller.DistilledExternalIds.ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync(message => message.Id == old.Id)).State.ShouldBe(ProcessingState.Pending);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == old.Id)).ShouldBe(0);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == young.Id)).ShouldBe(1);
    }

    private static async Task<MessageRef> SeedPendingAsync(Guid accountId, string externalId, MessagePlatform platform, DateTime receivedUtc)
    {
        var stored = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = accountId, ExternalId = externalId, Platform = platform, SenderName = "Anna",
            SenderAddress = AnnaId, Subject = "Anna", ReceivedUtc = receivedUtc, State = ProcessingState.Pending, Attempts = 1,
            CreatedUtc = receivedUtc, ChatContext = ChatContext.DirectMessage, ExcludedFromAi = platform == MessagePlatform.Telegram,
        };
        await using var seed = TestDatabase.CreateContext();
        seed.MessageRefs.Add(stored);
        await seed.SaveChangesAsync();
        return stored;
    }

    private static string SlackId(DateTime receivedUtc) => ChatMessageId.Build(Conversation, SlackTimestamp.FromUtc(receivedUtc));

    private static SourceMessage SlackMessage(DateTime receivedUtc) => new(
        0, SlackId(receivedUtc), "Anna", AnnaId, "Anna", receivedUtc, "Hallo Distill", false, MessagePlatform.Slack, ChatContext.DirectMessage, []);

    private async Task AddSlackAccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "anna", ProtectedSecret = _protector.Protect(SlackToken),
            IsEnabled = true, CreatedUtc = Connected, ExternalTeamId = "T0TEAM01", ExternalUserId = "U0SELF01",
        });
        await context.SaveChangesAsync();
    }

    private async Task AddTelegramAccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = TelegramAccount, Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            UseSsl = true, UserName = "Owner (…42)", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true,
            ProtectedSecret = _protector.Protect(TelegramStoredSecret.From(TelegramReaderHarness.ApiHash, [1], Guid.NewGuid()).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345, CreatedUtc = Connected,
        });
        await context.SaveChangesAsync();
    }

    private async Task AddMailAccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, Kind = SourceKind.Imap, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = _protector.Protect("mailbox-secret"), Folder = "INBOX", IsEnabled = true, CreatedUtc = Connected,
        });
        await context.SaveChangesAsync();
    }

    private async Task<PipelineRunResult> RunPassAsync()
    {
        await using var context = TestDatabase.CreateContext();
        var accounts = new SourceAccountRepository(context);
        var pipeline = new DistillPipeline(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), _mailReader, _chatReader,
            new ChatCursorRepository(context), _distiller, new FakeBulkChecker(),
            new MailboxCredentialResolver(
                accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }), NullLogger<MailboxCredentialResolver>.Instance),
            _clock, new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance);
        return await pipeline.RunOnceAsync(CancellationToken.None);
    }
}
