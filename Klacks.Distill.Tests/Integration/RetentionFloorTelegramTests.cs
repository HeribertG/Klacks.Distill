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
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The retention floor on every Telegram reader path, over the real Telegram reader and the fake Telegram: a private chat with a
/// cursor skips and moves over older messages, a private chat without a cursor is probed before the floor and read forward from it,
/// a group without a cursor searches its mentions from the floor, a chat whose newest message is older than the floor gets its cursor
/// without a read, and an open backlog is left alone. The reader itself leaves the old messages out (<c>Fetched</c> counts only the
/// young one) and no reference of them is stored.
/// </summary>
[TestFixture]
public class RetentionFloorTelegramTests
{
    private const long AnnaId = 2000;
    private const long BobId = 2001;
    private const long GroupId = 3000;
    private const int BacklogDaysBeforeBoundary = 3;

    private static readonly DateTime Connected = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = Connected.AddDays(200);
    private static readonly DateTime Floor = RetentionFloor.Of(Now, PipelineDefaults.NoteRetentionDays);
    private static readonly DateTime Old = Floor.AddDays(-1);
    private static readonly DateTime Young = Floor.AddDays(1);
    private static readonly Guid TelegramAccount = Guid.Parse("44444444-4444-4444-4444-444444444444");

    private FakeTelegram _world = null!;
    private DataProtectionSecretProtector _protector = null!;
    private TelegramSessionLock _sessionLock = null!;
    private MovableClock _clock = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _world = new FakeTelegram();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _sessionLock = new TelegramSessionLock();
        _clock = new MovableClock(Now);
    }

    [Test]
    public async Task A_private_chat_with_a_cursor_skips_old_messages_and_moves_over_them()
    {
        await AddAccountAsync(Connected);
        var anna = _world.AddPrivate(AnnaId, "Anna");
        anna.Messages.Add(new FakeTelegramMessage(1, Old, AnnaId, "old"));
        anna.Messages.Add(new FakeTelegramMessage(2, Young, AnnaId, "young"));
        await AddCursorAsync(anna.Peer.Key, "0");

        var result = await RunPassAsync();

        await OnlyTheYoungMessageWasTakenAsync(result, Id(anna, 1), Id(anna, 2));
        (await CursorOfAsync(anna.Peer.Key)).LastTs.ShouldBe("2");
        await ASecondPassStoresNothingNewAsync();
    }

    [Test]
    public async Task A_private_chat_without_a_cursor_is_probed_before_the_floor_and_read_forward_from_it()
    {
        await AddAccountAsync(Connected);
        var anna = _world.AddPrivate(AnnaId, "Anna");
        var oldCount = TelegramDefaults.MaxHistoryPagesPerChatPerPass * TelegramDefaults.HistoryPageSize + 1;
        for (var id = 1; id <= oldCount; id++)
        {
            anna.Messages.Add(new FakeTelegramMessage(id, Old.AddMinutes(id - oldCount), AnnaId, "old"));
        }

        var youngId = oldCount + 1;
        anna.Messages.Add(new FakeTelegramMessage(youngId, Young, AnnaId, "young"));

        var result = await RunPassAsync();

        await OnlyTheYoungMessageWasTakenAsync(result, Id(anna, oldCount), Id(anna, youngId));
        _world.CallCount(FakeTelegramConnection.Backlog).ShouldBe(1);
    }

    [Test]
    public async Task A_group_without_a_cursor_searches_mentions_from_the_floor()
    {
        await AddAccountAsync(Connected);
        _world.AddUser(AnnaId, "Anna");
        var group = _world.AddGroup(TelegramPeerKind.BasicGroup, GroupId, "Team");
        group.Messages.Add(new FakeTelegramMessage(1, Old, AnnaId, "old", MentionsSelf: true, FoundByMentionSearch: true));
        group.Messages.Add(new FakeTelegramMessage(2, Young, AnnaId, "young", MentionsSelf: true, FoundByMentionSearch: true));

        var result = await RunPassAsync();

        await OnlyTheYoungMessageWasTakenAsync(result, Id(group, 1), Id(group, 2));
        TelegramPass.LastIdOf(await CursorOfAsync(group.Peer.Key)).ShouldBeGreaterThanOrEqualTo(1);
        await ASecondPassStoresNothingNewAsync();
    }

    [Test]
    public async Task A_chat_whose_newest_message_is_older_than_the_floor_gets_its_cursor_without_a_read()
    {
        await AddAccountAsync(Connected);
        var bob = _world.AddPrivate(BobId, "Bob");
        bob.Messages.Add(new FakeTelegramMessage(1, Old, BobId, "old"));

        await RunPassAsync();

        await using (var check = TestDatabase.CreateContext())
        {
            (await check.MessageRefs.CountAsync()).ShouldBe(0);
        }

        CallsFor(FakeTelegramConnection.History, bob.Peer.Key).ShouldBe(0);
        CallsFor(FakeTelegramConnection.Backlog, bob.Peer.Key).ShouldBe(0);
        (await CursorOfAsync(bob.Peer.Key)).LastTs.ShouldBe("1");
    }

    [Test]
    public async Task The_floor_leaves_an_open_backlog_alone()
    {
        _clock.UtcNow = Connected;
        await AddAccountAsync(Connected);
        var anna = _world.AddPrivate(AnnaId, "Anna");
        anna.Messages.Add(new FakeTelegramMessage(
            1, ChatBacklog.BoundaryFor(Connected).AddDays(-BacklogDaysBeforeBoundary), AnnaId, "backlog"));

        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync()).ExternalId.ShouldBe(Id(anna, 1));
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ChatBacklogTaken.ShouldBe(1);
    }

    private static string Id(FakeTelegramChat chat, int messageId) => TelegramMessageId.Build(chat.Peer.Key, messageId);

    private int CallsFor(string call, string peerKey) => _world.Calls.Count(entry => entry == $"{call}:{peerKey}");

    private static async Task OnlyTheYoungMessageWasTakenAsync(PipelineRunResult result, string oldId, string youngId)
    {
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AnyAsync(message => message.ExternalId == oldId)).ShouldBeFalse();
        var young = await check.MessageRefs.AsNoTracking().SingleAsync();
        young.ExternalId.ShouldBe(youngId);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == young.Id)).ShouldBe(1);
        result.Fetched.ShouldBe(1);
    }

    private async Task ASecondPassStoresNothingNewAsync()
    {
        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(1);
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).LastError.ShouldBeNull();
    }

    private static async Task<ChatCursor> CursorOfAsync(string peerKey)
    {
        await using var check = TestDatabase.CreateContext();
        return await check.ChatCursors.AsNoTracking()
            .SingleAsync(cursor => cursor.CursorKind == ChatCursorKind.Conversation && cursor.ConversationId == peerKey);
    }

    private static async Task AddCursorAsync(string peerKey, string lastTs)
    {
        await using var context = TestDatabase.CreateContext();
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = TelegramAccount, CursorKind = ChatCursorKind.Conversation, ConversationId = peerKey,
            ThreadTs = string.Empty, ConversationLabel = "Anna", LastTs = lastTs,
        });
        await context.SaveChangesAsync();
    }

    private async Task AddAccountAsync(DateTime createdUtc)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = TelegramAccount, Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            UseSsl = true, UserName = "Owner (…42)", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true,
            ProtectedSecret = _protector.Protect(TelegramStoredSecret.From(TelegramReaderHarness.ApiHash, [1], Guid.NewGuid()).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345, CreatedUtc = createdUtc,
        });
        await context.SaveChangesAsync();
    }

    private async Task<PipelineRunResult> RunPassAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context)
    {
        var accounts = new SourceAccountRepository(context);
        var credentials = new MailboxCredentialResolver(
            accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), Substitute.For<IMicrosoftAccessTokenCache>(),
            Options.Create(new MicrosoftSignInOptions()), NullLogger<MailboxCredentialResolver>.Instance);
        var reader = new TelegramChatReader(
            new FakeTelegramConnectionFactory(_world), _sessionLock, new TelegramFloodGate(), accounts, credentials,
            new TelegramSessionKeeper(accounts, _protector, NullLogger<TelegramSessionKeeper>.Instance), _clock,
            NullLogger<TelegramChatReader>.Instance);
        var router = new ChatSourceReaderRouter([new KindBoundChatReader(SourceKind.Slack, Substitute.For<IChatSourceReader>()), new KindBoundChatReader(SourceKind.Telegram, reader), new KindBoundChatReader(SourceKind.Mastodon, Substitute.For<IChatSourceReader>())]);
        return new DistillPipeline(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(), router,
            new ChatCursorRepository(context), new FakeDistiller(), new FakeBulkChecker(), credentials, _clock, new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 1000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance);
    }
}
