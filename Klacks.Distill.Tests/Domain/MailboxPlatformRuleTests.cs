// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mail;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

/// <summary>
/// The rule on which platforms a message of an account may carry, and its tie to the mail sender recognition: a platform the detector
/// can produce for a mail is never refused for a mailbox, and no platform of a chat source is ever recognised from a mail's sender.
/// </summary>
[TestFixture]
public class MailboxPlatformRuleTests
{
    private const string LocalPart = "someone";
    private const string SubDomainLabel = "e";

    [Test]
    public void Every_platform_the_detector_can_produce_is_allowed_for_a_mailbox()
    {
        var mailbox = AccountOf(SourceKind.Imap, SourceAuthKind.Password);
        var producible = SourceAccountKinds.MailSenderDomains
            .SelectMany(entry => new[] { $"{LocalPart}@{entry.Domain}", $"{LocalPart}@{SubDomainLabel}.{entry.Domain}" })
            .Select(PlatformDetector.Detect)
            .Append(PlatformDetector.Detect(string.Empty))
            .Distinct()
            .ToList();

        producible.ShouldContain(MessagePlatform.Mail);
        producible.Count.ShouldBeGreaterThan(1);
        producible.Where(platform => !SourceAccountKinds.PlatformsOf(mailbox)!.Contains(platform)).ShouldBeEmpty();
    }

    [Test]
    public void The_detector_returns_the_platform_the_table_names_for_every_domain()
    {
        foreach (var (domain, platform) in SourceAccountKinds.MailSenderDomains)
        {
            PlatformDetector.Detect($"{LocalPart}@{domain}").ShouldBe(platform);
        }
    }

    [Test]
    public void No_platform_of_a_chat_source_is_recognised_from_a_mails_sender()
    {
        var chatPlatforms = SourceAccountKinds.ValidPairs
            .Select(pair => AccountOf(pair.Kind, pair.AuthKind))
            .Where(SourceAccountKinds.IsChat)
            .SelectMany(account => SourceAccountKinds.PlatformsOf(account)!)
            .ToHashSet();

        chatPlatforms.ShouldNotBeEmpty();
        SourceAccountKinds.MailSenderDomains.Select(entry => entry.Platform).ShouldNotContain(platform => chatPlatforms.Contains(platform));
    }

    [TestCase(SourceAuthKind.Password)]
    [TestCase(SourceAuthKind.MicrosoftOAuth)]
    public void A_mailbox_may_carry_mail_and_the_platforms_recognised_from_a_sender_and_nothing_else(SourceAuthKind authKind)
    {
        var allowed = SourceAccountKinds.PlatformsOf(AccountOf(SourceKind.Imap, authKind))!;
        var recognised = SourceAccountKinds.MailSenderDomains.Select(entry => entry.Platform).ToHashSet();

        allowed.ShouldContain(MessagePlatform.Mail);
        allowed.ShouldNotContain(MessagePlatform.Slack);
        allowed.ShouldNotContain(MessagePlatform.Telegram);
        Enum.GetValues<MessagePlatform>()
            .Where(platform => platform != MessagePlatform.Mail && !recognised.Contains(platform))
            .ShouldAllBe(platform => !allowed.Contains(platform));
        recognised.ShouldAllBe(platform => allowed.Contains(platform));
    }

    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken, MessagePlatform.Slack)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.TelegramSession, MessagePlatform.Telegram)]
    public void A_chat_account_may_carry_exactly_its_own_platform(SourceKind kind, SourceAuthKind authKind, MessagePlatform own)
    {
        SourceAccountKinds.PlatformsOf(AccountOf(kind, authKind))!.ShouldBe([own]);
    }

    [TestCase(SourceKind.Imap, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Slack, SourceAuthKind.Password)]
    [TestCase((SourceKind)99, SourceAuthKind.Password)]
    public void An_account_of_a_pair_no_pass_reads_has_no_platforms(SourceKind kind, SourceAuthKind authKind)
    {
        SourceAccountKinds.PlatformsOf(AccountOf(kind, authKind)).ShouldBeNull();
    }

    private static SourceAccount AccountOf(SourceKind kind, SourceAuthKind authKind) => new() { Kind = kind, AuthKind = authKind };
}
