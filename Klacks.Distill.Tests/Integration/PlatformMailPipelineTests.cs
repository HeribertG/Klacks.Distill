// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A mailbox in the real mail pass on the test database, with the real mail mapper in front of a fake mail source: a notification mail of
/// a platform without a read API (LinkedIn, Reddit, Discord, TikTok, Snapchat, Quora, Pinterest, Tumblr, Teams, Facebook, Instagram) is
/// noted with that platform and never blocks the mailbox, while a mailbox reader that claims a chat platform is still refused before
/// anything is stored.
/// </summary>
[TestFixture]
public class PlatformMailPipelineTests
{
    private const int Budget = 1000;
    private const string MailboxPassword = "mailbox-secret-6b1e";
    private const long FirstUid = 10;
    private const long PlatformUid = 11;
    private const long LastUid = 12;
    private const string PlainSender = "anna@example.org";
    private const string SenderName = "Sender";
    private const string BodyText = "Body";

    private static readonly DateTime Now = new(2026, 11, 28, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeSourceReader _reader = null!;
    private FakeDistiller _distiller = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _reader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = MailAccount, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = Protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
        });
        await context.SaveChangesAsync();
    }

    private static DataProtectionSecretProtector Protector { get; } = new(new EphemeralDataProtectionProvider());

    [TestCase("messages-noreply@linkedin.com", MessagePlatform.LinkedIn)]
    [TestCase("noreply@redditmail.com", MessagePlatform.Reddit)]
    [TestCase("noreply@reddit.com", MessagePlatform.Reddit)]
    [TestCase("notifications@discord.com", MessagePlatform.Discord)]
    [TestCase("noreply@discordapp.com", MessagePlatform.Discord)]
    [TestCase("no-reply@account.tiktok.com", MessagePlatform.TikTok)]
    [TestCase("no_reply@snapchat.com", MessagePlatform.Snapchat)]
    [TestCase("digest-noreply@quora.com", MessagePlatform.Quora)]
    [TestCase("recommendations@inspire.pinterest.com", MessagePlatform.Pinterest)]
    [TestCase("no-reply@tumblr.com", MessagePlatform.Tumblr)]
    [TestCase("no-reply@teams.mail.microsoft", MessagePlatform.Teams)]
    [TestCase("security@facebookmail.com", MessagePlatform.Facebook)]
    [TestCase("notification@facebook.com", MessagePlatform.Facebook)]
    [TestCase("no-reply@mail.instagram.com", MessagePlatform.Instagram)]
    public async Task A_notification_mail_of_a_platform_between_two_plain_mails_is_noted_and_the_mailbox_moves_past_all_three(
        string platformSender, MessagePlatform expected)
    {
        _reader.MessagesByAccount[MailAccount] =
        [
            MailFrom(FirstUid, PlainSender), MailFrom(PlatformUid, platformSender), MailFrom(LastUid, PlainSender),
        ];
        await using var context = TestDatabase.CreateContext();

        var result = await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var account = await check.SourceAccounts.AsNoTracking().SingleAsync(stored => stored.Id == MailAccount);
        account.LastError.ShouldBeNullOrEmpty();
        account.LastSeenUid.ShouldBe(LastUid);
        result.Distilled.ShouldBe(3);
        var refs = await check.MessageRefs.AsNoTracking().OrderBy(reference => reference.ReceivedUtc).ThenBy(reference => reference.ExternalId).ToListAsync();
        refs.Count.ShouldBe(3);
        (await check.MessageNotes.CountAsync()).ShouldBe(3);
        refs.Single(reference => reference.ExternalId == ExternalOf(PlatformUid)).Platform.ShouldBe(expected);
        refs.Where(reference => reference.ExternalId != ExternalOf(PlatformUid)).ShouldAllBe(reference => reference.Platform == MessagePlatform.Mail);
        _distiller.DistilledUids.ShouldBe([FirstUid, PlatformUid, LastUid]);
    }

    [TestCase(MessagePlatform.Slack)]
    [TestCase(MessagePlatform.Telegram)]
    public async Task A_mailbox_reader_that_claims_a_chat_platform_gets_nothing_stored(MessagePlatform claimed)
    {
        _reader.MessagesByAccount[MailAccount] =
        [
            new SourceMessage(FirstUid, ExternalOf(FirstUid), SenderName, PlainSender, "Subject", Now, BodyText, false, claimed),
        ];
        await using var context = TestDatabase.CreateContext();

        await CreatePipeline(context).RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(0);
        (await check.MessageNotes.CountAsync()).ShouldBe(0);
        _distiller.DistilledUids.ShouldBeEmpty();
        var account = await check.SourceAccounts.AsNoTracking().SingleAsync(stored => stored.Id == MailAccount);
        account.LastError.ShouldBe(nameof(SourcePlatformMismatchException));
        account.LastSeenUid.ShouldBeNull();
    }

    [Test]
    public async Task A_mail_a_mailbox_reader_claims_for_a_chat_platform_is_skipped_at_the_third_pass_and_the_mail_behind_it_is_noted()
    {
        _reader.MessagesByAccount[MailAccount] =
        [
            new SourceMessage(FirstUid, ExternalOf(FirstUid), SenderName, PlainSender, "Subject", Now, BodyText, false, MessagePlatform.Slack),
            MailFrom(PlatformUid, PlainSender),
        ];

        for (var pass = 1; pass < PipelineDefaults.MaxFailedPassesPerMail; pass++)
        {
            await using var context = TestDatabase.CreateContext();
            await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
            await using var check = TestDatabase.CreateContext();
            (await check.MessageRefs.CountAsync()).ShouldBe(0);
            (await check.SourceAccounts.AsNoTracking().SingleAsync(stored => stored.Id == MailAccount)).LastError
                .ShouldBe(nameof(SourcePlatformMismatchException));
        }

        await using (var context = TestDatabase.CreateContext())
        {
            await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
        }

        await using var after = TestDatabase.CreateContext();
        var skipped = await after.MessageRefs.AsNoTracking().SingleOrDefaultAsync(reference => reference.ExternalId == ExternalOf(FirstUid));
        skipped.ShouldNotBeNull();
        skipped.State.ShouldBe(ProcessingState.Failed);
        skipped.Platform.ShouldBe(MessagePlatform.Mail);
        skipped.Subject.ShouldBe("Subject");
        skipped.FailureReason.ShouldBe(MessageFailureReason.SkippedAfterFailedPasses);
        _distiller.DistilledUids.ShouldBe([PlatformUid]);
        var account = await after.SourceAccounts.AsNoTracking().SingleAsync(stored => stored.Id == MailAccount);
        account.LastSeenUid.ShouldBe(PlatformUid);
        account.LastError.ShouldBe(SourceAccountErrors.MailSkippedAfterFailedPasses);
    }

    [TestCase(SourceProcessingMode.Distill)]
    [TestCase(SourceProcessingMode.NotifyOnly)]
    public async Task A_platform_notification_mail_is_accepted_by_the_message_rules_in_either_reading_mode(SourceProcessingMode readMode)
    {
        var account = new SourceAccount { Id = MailAccount, Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, CreatedUtc = Now };
        var messages = Substitute.For<IMessageRepository>();
        messages.FindRefAsync(MailAccount, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<MessageRef?>(null));
        MessageRef? added = null;
        messages.When(repository => repository.AddRefAsync(Arg.Any<MessageRef>(), Arg.Any<CancellationToken>()))
            .Do(call => added = call.Arg<MessageRef>());
        var processor = new MessageProcessor(
            Substitute.For<ISourceAccountRepository>(), messages, Substitute.For<ILlmUsageRepository>(), _distiller,
            new FakeBulkChecker(), new FixedClock(Now),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            new UsageRecordingBreaker(), NullLogger.Instance);

        var step = await processor.ProcessMessageAsync(
            account, MailFrom(PlatformUid, "messages-noreply@linkedin.com"), null, new PipelineCounters(), readMode, CancellationToken.None);

        added.ShouldNotBeNull();
        added.Platform.ShouldBe(MessagePlatform.LinkedIn);
        step.ShouldBe(readMode == SourceProcessingMode.NotifyOnly ? MessageStep.Passed : MessageStep.Blocked);
    }

    private static string ExternalOf(long uid) => $"{FakeSourceReader.UidValidity}:{uid}";

    private static SourceMessage MailFrom(long uid, string address)
    {
        var mime = new MimeMessage
        {
            Subject = $"Subject {uid}", Body = new TextPart("plain") { Text = BodyText }, Date = new DateTimeOffset(Now),
        };
        mime.From.Add(new MailboxAddress(SenderName, address));
        return ImapMessageMapper.Map(mime, FakeSourceReader.UidValidity, (uint)uid);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context) => new(
        new SourceAccountRepository(context),
        new MessageRepository(context),
        new LlmUsageRepository(context),
        _reader,
        new FakeChatSourceReader(),
        new ChatCursorRepository(context),
        _distiller,
        new FakeBulkChecker(),
        new MailboxCredentialResolver(
            new SourceAccountRepository(context),
            Protector,
            Substitute.For<IMicrosoftTokenClient>(),
            new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
            Options.Create(new MicrosoftSignInOptions()),
            NullLogger<MailboxCredentialResolver>.Instance),
        new FixedClock(Now),
        new FakeLlmProviderFactory(),
        new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
        NullLogger<DistillPipeline>.Instance);
}
