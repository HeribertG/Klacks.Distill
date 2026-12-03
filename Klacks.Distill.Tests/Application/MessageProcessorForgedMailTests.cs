// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using Klacks.Distill.Tests.Domain;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.Logging.Abstractions;
using MimeKit;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A mail reference whose stored verdict is Failed gets the fixed warning note also when it is read without AI (the reading mode is
/// NotifyOnly, or the reference is flagged excluded from AI): the warning branch comes before the NotifyOnly branch, so a forged mail
/// is never written as an ordinary notify-only note; a skipped forged mail is stored as plain mail, never with a platform label. Mail accounts are always Distill today; this pins the order for a reference that
/// reaches the processor in that state anyway.
/// </summary>
[TestFixture]
public class MessageProcessorForgedMailTests
{
    private const uint UidValidity = 7;
    private const uint Uid = 42;
    private const int Budget = 1000;

    private static readonly DateTime Now = new(2026, 11, 29, 8, 0, 0, DateTimeKind.Utc);

    [TestCase(SourceProcessingMode.NotifyOnly, false)]
    [TestCase(SourceProcessingMode.Distill, true)]
    public async Task A_forged_mail_read_without_ai_gets_the_warning_note(SourceProcessingMode readMode, bool excludedFromAi)
    {
        var account = new SourceAccount { Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, CreatedUtc = Now };
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = account.Id, ExternalId = $"{UidValidity}:{Uid}", Platform = MessagePlatform.Mail,
            ReceivedUtc = Now, State = ProcessingState.Pending, CreatedUtc = Now, ExcludedFromAi = excludedFromAi,
            ServiceKey = KnownServices.GitHubKey, ServiceAuthenticity = ServiceAuthenticity.Failed,
        };
        var messages = Substitute.For<IMessageRepository>();
        messages.FindRefAsync(account.Id, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult<MessageRef?>(reference));
        MessageNote? saved = null;
        messages.When(repository => repository.SaveStateAsync(Arg.Any<MessageRef>(), Arg.Any<MessageNote?>(), Arg.Any<CancellationToken>()))
            .Do(call => saved = call.Arg<MessageNote?>());
        var counters = new PipelineCounters();
        var processor = new MessageProcessor(
            Substitute.For<ISourceAccountRepository>(), messages, Substitute.For<ILlmUsageRepository>(), new FakeDistiller(),
            new FakeBulkChecker(), new FixedClock(Now),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            new UsageRecordingBreaker(), NullLogger.Instance);

        var step = await processor.ProcessMessageAsync(account, Mail(), null, counters, readMode, CancellationToken.None);

        step.ShouldBe(MessageStep.Passed);
        counters.ServiceWarnings.ShouldBe(1);
        counters.Notified.ShouldBe(0);
        saved.ShouldNotBeNull();
        saved.Topic.ShouldBe(ServiceWarningNoteFactory.Create(KnownServices.GitHubKey, DistillerDefaults.DefaultNoteLanguage).Topic);
        saved.GistKind.ShouldBe(NoteGistKind.Template);
    }

    [TestCase(nameof(AuthenticityFixtures.GmailForgedFor), MessagePlatform.Mail)]
    [TestCase(nameof(AuthenticityFixtures.GmailPassFor), MessagePlatform.LinkedIn)]
    public void A_skipped_forged_mail_is_stored_as_plain_mail(string block, MessagePlatform expected)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, Host = AuthenticityFixtures.GmailHost,
            UserName = "user", CreatedUtc = Now,
        };
        var rows = new[] { new TrustedVerdictProvider(AuthenticityFixtures.GmailHost, AuthenticityFixtures.GmailId, AuthenticityFixtures.GmailId, null, "test") };
        var processor = new MessageProcessor(
            Substitute.For<ISourceAccountRepository>(), Substitute.For<IMessageRepository>(), Substitute.For<ILlmUsageRepository>(),
            new FakeDistiller(), new FakeBulkChecker(), new FixedClock(Now),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            new UsageRecordingBreaker(), NullLogger.Instance, rows);
        var lines = block == nameof(AuthenticityFixtures.GmailForgedFor)
            ? AuthenticityFixtures.GmailForgedFor(KnownServices.LinkedInDomain)
            : AuthenticityFixtures.GmailPassFor(KnownServices.LinkedInDomain);
        var message = ImapMessageMapper.Map(
            RawMail.Load(AuthenticityFixtures.Mail("LinkedIn <messages-noreply@linkedin.com>", lines)), UidValidity, Uid);

        var skipped = processor.NewSkippedRef(account, message, $"{UidValidity}:{Uid}");

        skipped.State.ShouldBe(ProcessingState.Failed);
        skipped.ServiceKey.ShouldBe(KnownServices.LinkedInKey);
        skipped.Platform.ShouldBe(expected);
    }

    private static SourceMessage Mail()
    {
        var mime = new MimeMessage { Subject = "Subject", Body = new TextPart("plain") { Text = "Body" }, Date = new DateTimeOffset(Now) };
        mime.From.Add(new MailboxAddress("GitHub", "notifications@github.com"));
        return ImapMessageMapper.Map(mime, UidValidity, Uid);
    }
}
