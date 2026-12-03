// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Telegram;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Telegram;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Telegram pass with failures (a group that is gone in the first pass, a flood wait on the history of a changed chat in the second)
/// logs no sender name, no chat title, no message text, no api_hash and no session (design 5.3 and 9.1 "Leak scan").
/// </summary>
[TestFixture]
public class TelegramPipelineLeakTests
{
    private const string SenderName = "Sender Name Marker 4e5f";
    private const string ChatTitle = "Chat Title Marker 6a7b";
    private const string MessageText = "message text marker 8c9d";
    private const string ApiHash = "fedcba9876543210fedcba9876543210";
    private static readonly byte[] Session = [111, 112, 113, 114];
    private static readonly DateTime Connected = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("55555555-5555-5555-5555-555555555555");

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_pass_with_failures_logs_no_name_title_text_or_secret()
    {
        var world = new FakeTelegram();
        var sender = world.AddPrivate(2000, SenderName);
        sender.Messages.Add(new FakeTelegramMessage(1, Connected.AddMinutes(5), 2000, MessageText));
        var group = world.AddGroup(TelegramPeerKind.Supergroup, 4000, ChatTitle);
        world.AddUser(2002, SenderName + " 2");
        group.Messages.Add(new FakeTelegramMessage(1, Connected.AddMinutes(6), 2002, MessageText, MentionsSelf: true, FoundByMentionSearch: true));
        group.Gone = true;
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var capture = new LogCapture();
        using var loggerFactory = LoggerFactory.Create(builder => builder.AddProvider(new CapturingLoggerProvider(capture)).SetMinimumLevel(LogLevel.Trace));
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SourceAccounts.Add(new SourceAccount
            {
                Id = AccountId, Kind = SourceKind.Telegram, AuthKind = SourceAuthKind.TelegramSession, DisplayName = "Telegram",
                UseSsl = true, UserName = "Owner (…42)", IsEnabled = true, ProcessingMode = SourceProcessingMode.NotifyOnly,
                NotifyPreviewEnabled = true,
                ProtectedSecret = protector.Protect(TelegramStoredSecret.From(ApiHash, Session, Guid.NewGuid()).Serialize()),
                ExternalUserId = FakeTelegram.SelfUserId.ToString(CultureInfo.InvariantCulture), TelegramApiId = 12345,
                CreatedUtc = Connected,
            });
            await seed.SaveChangesAsync();
        }

        for (var pass = 0; pass < 2; pass++)
        {
            if (pass == 1)
            {
                sender.Messages.Add(new FakeTelegramMessage(2, Connected.AddMinutes(7), 2000, MessageText + " again"));
                world.FailNext(FakeTelegramConnection.History, new TelegramCallException(TelegramErrorKind.FloodWait, 600));
            }

            await using var context = TestDatabase.CreateContext();
            var accounts = new SourceAccountRepository(context);
            var clock = new FixedClock(Connected.AddHours(1));
            var credentials = new MailboxCredentialResolver(
                accounts, protector, Substitute.For<IMicrosoftTokenClient>(), Substitute.For<IMicrosoftAccessTokenCache>(),
                Options.Create(new MicrosoftSignInOptions()), loggerFactory.CreateLogger<MailboxCredentialResolver>());
            var reader = new TelegramChatReader(
                new FakeTelegramConnectionFactory(world), new TelegramSessionLock(), new TelegramFloodGate(), accounts, credentials,
                new TelegramSessionKeeper(accounts, protector, loggerFactory.CreateLogger<TelegramSessionKeeper>()), clock,
                loggerFactory.CreateLogger<TelegramChatReader>());
            var pipeline = new DistillPipeline(
                accounts, new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(),
                new ChatSourceReaderRouter([new KindBoundChatReader(SourceKind.Slack, Substitute.For<IChatSourceReader>()), new KindBoundChatReader(SourceKind.Telegram, reader), new KindBoundChatReader(SourceKind.Mastodon, Substitute.For<IChatSourceReader>())]), new ChatCursorRepository(context), new FakeDistiller(),
                new FakeBulkChecker(), credentials, clock, new FakeLlmProviderFactory(),
                new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 1000, StartGreetingMode.Model)),
                loggerFactory.CreateLogger<DistillPipeline>());
            await pipeline.RunOnceAsync(CancellationToken.None);
        }

        await using (var check = TestDatabase.CreateContext())
        {
            (await check.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == AccountId)).LastError
                .ShouldBe(SourceAccountErrors.TelegramFloodWait);
            (await check.MessageNotes.CountAsync(note => note.Gist.Contains(MessageText))).ShouldBe(1);
        }

        var secrets = new[] { ("Telegram api_hash", ApiHash), ("Telegram session", Convert.ToBase64String(Session)) };
        var logOnly = new[] { ("sender name", SenderName), ("chat title", ChatTitle), ("message text", MessageText) };
        capture.Entries.ShouldNotBeEmpty();
        SecretLeakScan.FindLeak(secrets, logOnly, [], capture.Entries).ShouldBeNull();
    }
}
