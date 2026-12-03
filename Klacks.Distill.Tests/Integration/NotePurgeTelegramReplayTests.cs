// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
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
/// Telegram: after the purge removed the references, a chat that lost its cursor is not read from the account's connection time any
/// more: its newest message is older than the retention floor, so it gets its cursor at that message without a read (the real
/// Telegram reader over the fake Telegram). No reference and no note come back.
/// </summary>
[TestFixture]
public class NotePurgeTelegramReplayTests
{
    private static readonly DateTime Connected = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime FirstPass = Connected.AddHours(1);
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
        _clock = new MovableClock(FirstPass);
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = TelegramAccount, Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
            UseSsl = true, UserName = "Owner (…42)", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = true,
            ProtectedSecret = _protector.Protect(TelegramStoredSecret.From(TelegramReaderHarness.ApiHash, [1], Guid.NewGuid()).Serialize()),
            ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345, CreatedUtc = Connected,
        });
        await context.SaveChangesAsync();
        var anna = _world.AddPrivate(2000, "Anna");
        anna.Messages.Add(new FakeTelegramMessage(1, Connected.AddMinutes(5), 2000, "Kommst du morgen? text-marker-8c9d"));
        anna.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(6), 2000, string.Empty, ContentLabel: NotifyPreviewLabels.Photo));
    }

    [Test]
    public async Task Messages_older_than_the_floor_are_not_read_again_after_the_purge()
    {
        await RunPassAsync();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(2);

        _clock.UtcNow = FirstPass.AddDays(PipelineDefaults.NoteRetentionDays + 1);
        (await PurgeAsync()).ShouldBe(new NotePurgeResult(2, 2, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        await using (var lost = TestDatabase.CreateContext())
        {
            await lost.Database.ExecuteSqlRawAsync("DELETE FROM chat_cursor");
        }

        var probesBefore = _world.CallCount(FakeTelegramConnection.Backlog);
        var readsBefore = _world.CallCount(FakeTelegramConnection.History);
        await RunPassAsync();

        _world.CallCount(FakeTelegramConnection.Backlog).ShouldBe(probesBefore);
        _world.CallCount(FakeTelegramConnection.History).ShouldBe(readsBefore);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.AsNoTracking().SingleAsync(cursor => cursor.CursorKind == ChatCursorKind.Conversation)).LastTs.ShouldBe("2");
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).LastError.ShouldBeNull();
    }

    private async Task RunPassAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
    }

    private async Task<NotePurgeResult> PurgeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new NotePurgeService(
            new MessagePurgeRepository(context), _clock, Options.Create(new DistillOptions { NotePurgeEnabled = true }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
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
