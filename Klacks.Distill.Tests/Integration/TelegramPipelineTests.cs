// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services.Assistant.Providers;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Telegram account in the real pass on the test database, with the real Telegram reader (behind the kind-routing reader) over the
/// fake Telegram: notes without any model even with no model and a budget of 0, every reference excluded from AI, the backlog boundary
/// written before the reader runs, no second note after a crash, an edit or a deletion in Telegram, and a failing Telegram that does
/// not stop mail.
/// </summary>
[TestFixture]
public class TelegramPipelineTests
{
    private static readonly DateTime Connected = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = Connected.AddHours(1);
    private static readonly Guid TelegramAccount = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeTelegram _world = null!;
    private DataProtectionSecretProtector _protector = null!;
    private FakeDistiller _distiller = null!;
    private FakeSourceReader _mailReader = null!;
    private FakeLlmProviderFactory _llmFactory = null!;
    private ILLMProvider _provider = null!;
    private TelegramSessionLock _sessionLock = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _world = new FakeTelegram();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _distiller = new FakeDistiller();
        _mailReader = new FakeSourceReader();
        _provider = Substitute.For<ILLMProvider>();
        _llmFactory = new FakeLlmProviderFactory { Provider = _provider };
        _sessionLock = new TelegramSessionLock();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = TelegramAccount, Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            UseSsl = true, UserName = "Owner (…42)", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true,
            ProtectedSecret = _protector.Protect(TelegramStoredSecret.From(TelegramReaderHarness.ApiHash, [1], Guid.NewGuid()).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345,
            CreatedUtc = Connected,
        });
        await context.SaveChangesAsync();
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(new FakeTelegramMessage(1, Connected.AddMinutes(5), 2000, "Kommst du morgen? text-marker-8c9d"));
        anna.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(6), 2000, string.Empty, ContentLabel: NotifyPreviewLabels.Photo));
    }

    [Test]
    public async Task With_no_model_and_a_budget_of_zero_telegram_notes_are_written_and_no_model_is_called()
    {
        await using var context = TestDatabase.CreateContext();

        var result = await CreatePipeline(context, budget: 0, realModelComponents: true).RunOnceAsync(CancellationToken.None);

        result.Notified.ShouldBe(2);
        await _provider.DidNotReceiveWithAnyArgs().ProcessAsync(default!, default);
        await using var check = TestDatabase.CreateContext();
        (await check.LlmUsageDays.CountAsync()).ShouldBe(0);
        var refs = await check.MessageRefs.AsNoTracking().ToListAsync();
        refs.Count.ShouldBe(2);
        refs.ShouldAllBe(reference => reference.ExcludedFromAi && reference.Platform == MessagePlatform.Telegram);
        var notes = await check.MessageNotes.AsNoTracking().ToListAsync();
        notes.ShouldAllBe(note => note.WithoutAi && note.GistKind != NoteGistKind.Summary);
        notes.Select(note => note.GistKind).ShouldBe([NoteGistKind.Preview, NoteGistKind.ContentLabel], ignoreOrder: true);
        (await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == TelegramAccount)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task A_telegram_account_gets_its_backlog_boundary_before_the_reader_is_called()
    {
        _world.FailNext(FakeTelegramConnection.Connect, new TelegramCallException(TelegramErrorKind.Unreachable));
        await using var context = TestDatabase.CreateContext();

        await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

        _world.Calls.ShouldBe([FakeTelegramConnection.Connect]);
        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == TelegramAccount);
        stored.ChatBacklogBoundaryUtc.ShouldBe(ChatBacklog.BoundaryFor(Connected));
        stored.LastError.ShouldBe(SourceAccountErrors.TelegramUnreachable);
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_failing_telegram_never_stops_mail()
    {
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SourceAccounts.Add(new SourceAccount
            {
                Id = MailAccount, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = "Mail", Host = "imap.example.com",
                Port = 993, UseSsl = true, UserName = "anna@example.com", ProtectedSecret = _protector.Protect("pw"), Folder = "INBOX",
                IsEnabled = true, ProcessingMode = SourceProcessingMode.Distill, CreatedUtc = Connected,
            });
            await seed.SaveChangesAsync();
        }

        _mailReader.MessagesByAccount[MailAccount] =
            [new SourceMessage(10, $"{FakeSourceReader.UidValidity}:10", "Bert", "bert@example.com", "Hallo", Now, "Text", false, MessagePlatform.Mail)];
        _world.FailNext(FakeTelegramConnection.Pinned, new TelegramCallException(TelegramErrorKind.Unreachable));
        await using var context = TestDatabase.CreateContext();

        var result = await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(1);
        _distiller.DistilledExternalIds.ShouldBe([$"{FakeSourceReader.UidValidity}:10"]);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == TelegramAccount)).LastError
            .ShouldBe(SourceAccountErrors.TelegramUnreachable);
        (await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == MailAccount)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task An_account_removed_while_its_pass_waited_for_the_session_stores_no_cursor_and_fails_nothing()
    {
        await using (var first = TestDatabase.CreateContext())
        {
            await CreatePipeline(first).RunOnceAsync(CancellationToken.None);
        }

        _world.Chats["u2000"].Messages.Add(new FakeTelegramMessage(3, Connected.AddMinutes(7), 2000, "later"));
        var capture = new LogCapture();
        using var loggers = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(capture)));
        var removing = new ActingTelegramSessionLock(async () =>
        {
            await using var other = TestDatabase.CreateContext();
            (await new SourceAccountRepository(other).RemoveAsync(TelegramAccount, CancellationToken.None)).ShouldBeTrue();
        });
        await using var context = TestDatabase.CreateContext();

        await CreatePipeline(context, loggerFactory: loggers, sessionLock: removing).RunOnceAsync(CancellationToken.None);

        _world.Calls.Count(call => call == FakeTelegramConnection.Connect).ShouldBe(1);
        capture.Messages.ShouldNotContain(message => message.Contains("could not be processed", StringComparison.Ordinal));
        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
        (await check.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_account_disabled_while_its_pass_waited_for_the_session_keeps_its_stored_error_and_cursors()
    {
        await using (var first = TestDatabase.CreateContext())
        {
            await CreatePipeline(first).RunOnceAsync(CancellationToken.None);
        }

        await using (var seed = TestDatabase.CreateContext())
        {
            await seed.SourceAccounts.Where(account => account.Id == TelegramAccount)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.LastError, SourceAccountErrors.TelegramUnreachable));
        }

        var cursorsBefore = await CursorStatesAsync();
        _world.Chats["u2000"].Messages.Add(new FakeTelegramMessage(3, Connected.AddMinutes(7), 2000, "later"));
        var disabling = new ActingTelegramSessionLock(async () =>
        {
            await using var other = TestDatabase.CreateContext();
            await other.SourceAccounts.Where(account => account.Id == TelegramAccount)
                .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.IsEnabled, false));
        });
        await using var context = TestDatabase.CreateContext();

        await CreatePipeline(context, clock: new FixedClock(Now.AddMinutes(5)), sessionLock: disabling).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == TelegramAccount);
        stored.LastError.ShouldBe(SourceAccountErrors.TelegramUnreachable);
        stored.LastSyncUtc.ShouldBe(Now);
        (await CursorStatesAsync()).ShouldBe(cursorsBefore);
        (await check.MessageRefs.CountAsync()).ShouldBe(2);
    }

    [Test]
    public async Task A_stored_telegram_message_read_again_after_the_known_window_gets_no_second_note_and_the_backlog_count_stays()
    {
        _world.AddPrivate(2001, "Bert").Messages.Add(new FakeTelegramMessage(1, Connected.AddDays(-1), 2001, "before connecting"));
        var clock = new MovableClock(Now);
        await using (var first = TestDatabase.CreateContext())
        {
            await CreatePipeline(first, clock: clock).RunOnceAsync(CancellationToken.None);
        }

        await using (var reset = TestDatabase.CreateContext())
        {
            await reset.Database.ExecuteSqlRawAsync("DELETE FROM chat_cursor");
        }

        clock.UtcNow = Now.AddDays(SlackDefaults.InitialBackfillDays + SlackDefaults.SearchOverlapDays + 2);
        await using (var later = TestDatabase.CreateContext())
        {
            await CreatePipeline(later, clock: clock).RunOnceAsync(CancellationToken.None);
        }

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(3);
        (await check.MessageNotes.CountAsync()).ShouldBe(3);
        var stored = await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == TelegramAccount);
        stored.ChatBacklogTaken.ShouldBe(1);
        stored.LastError.ShouldBeNull();
    }

    [TestCase(MessagePlatform.Slack)]
    [TestCase(MessagePlatform.Mail)]
    public async Task A_reader_that_lies_about_the_platform_of_a_telegram_message_gets_nothing_stored(MessagePlatform claimed)
    {
        var liar = new FakeChatSourceReader();
        liar.MessagesByAccount[TelegramAccount] =
        [
            new SourceMessage(0, "u2000:1", "Anna", "u2000", "Anna", Connected.AddMinutes(5), "hello", false, claimed, ChatContext.DirectMessage),
        ];
        await using var context = TestDatabase.CreateContext();

        await CreatePipeline(context, realModelComponents: true, telegramReader: liar).RunOnceAsync(CancellationToken.None);

        liar.ReadAccountIds.ShouldBe([TelegramAccount]);
        _provider.ReceivedCalls().ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
        (await check.ChatCursors.CountAsync()).ShouldBe(0);
        (await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == TelegramAccount)).LastError
            .ShouldBe(nameof(SourcePlatformMismatchException));
    }

    private static async Task<List<string>> CursorStatesAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.ChatCursors.AsNoTracking().ToListAsync())
            .Select(cursor => $"{cursor.CursorKind}|{cursor.ConversationId}|{cursor.LastTs}|{cursor.LastActivityUtc:O}|{cursor.LastPolledUtc:O}")
            .Order(StringComparer.Ordinal)
            .ToList();
    }

    private DistillPipeline CreatePipeline(
        DistillDbContext context, int budget = 1000, bool realModelComponents = false, IDistillClock? clock = null,
        TimeProvider? timeProvider = null, ILoggerFactory? loggerFactory = null, IChatSourceReader? telegramReader = null,
        string noteLanguage = DistillerDefaults.DefaultNoteLanguage, ITelegramSessionLock? sessionLock = null)
    {
        var logs = loggerFactory ?? NullLoggerFactory.Instance;
        var accounts = new SourceAccountRepository(context);
        var now = clock ?? new FixedClock(Now);
        var credentials = new MailboxCredentialResolver(
            accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), Substitute.For<IMicrosoftAccessTokenCache>(),
            Options.Create(new MicrosoftSignInOptions()), logs.CreateLogger<MailboxCredentialResolver>());
        var reader = telegramReader ?? new TelegramChatReader(
            new FakeTelegramConnectionFactory(_world), sessionLock ?? _sessionLock, new TelegramFloodGate(), accounts, credentials,
            new TelegramSessionKeeper(accounts, _protector, logs.CreateLogger<TelegramSessionKeeper>()), now,
            logs.CreateLogger<TelegramChatReader>());
        var router = new ChatSourceReaderRouter(Substitute.For<IChatSourceReader>(), reader);
        return new DistillPipeline(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), _mailReader, router, new ChatCursorRepository(context),
            realModelComponents ? new MessageDistiller() : _distiller, realModelComponents ? new BulkRelevanceChecker() : new FakeBulkChecker(),
            credentials, now, _llmFactory, new FixedDistillSettingsProvider(new EffectiveDistillSettings(noteLanguage, budget)),
            logs.CreateLogger<DistillPipeline>(), timeProvider);
    }
}
