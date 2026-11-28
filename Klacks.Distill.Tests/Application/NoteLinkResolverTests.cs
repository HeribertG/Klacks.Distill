// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NoteLinkResolverTests
{
    private readonly NoteLinkResolver _resolver = new([new SlackNoteLinkBuilder()]);

    [Test]
    public void A_kind_without_a_builder_or_a_missing_source_gives_no_link()
    {
        _resolver.For(new NoteLinkSource(SourceKind.Imap, null, "7:42", null)).ShouldBeNull();
        _resolver.For(new NoteLinkSource(SourceKind.Imap, "https://example.slack.com/", "C0CHAN01:1.000001", null)).ShouldBeNull();
        _resolver.For(null).ShouldBeNull();
    }

    [Test]
    public void A_slack_link_is_exact_and_direct_and_a_mail_source_goes_to_the_mail_builder()
    {
        var resolver = new NoteLinkResolver([new SlackNoteLinkBuilder(), new MailNoteLinkBuilder()]);

        resolver.LinkFor(new NoteLinkSource(SourceKind.Slack, "https://example.slack.com/", "D0CONV01:1.000001", null))
            .ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Exact, NoteOpenVia.Direct, "https://example.slack.com/archives/D0CONV01/p1000001"));
        resolver.LinkFor(new NoteLinkSource(
                SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.Password, "me@gmx.net", "imap.gmx.net"))
            .ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Mailbox, NoteOpenVia.Direct, "https://www.gmx.net/mail/"));
    }

    [Test]
    public void The_direct_address_of_a_link_comes_from_the_same_decision_and_an_on_request_link_has_none()
    {
        var resolver = new NoteLinkResolver([new MailNoteLinkBuilder()]);

        resolver.For(new NoteLinkSource(
                SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.Password, "me@gmx.net", "imap.gmx.net"))
            .ShouldBe("https://www.gmx.net/mail/");
        resolver.For(new NoteLinkSource(
                SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.MicrosoftOAuth, "me@hotmail.com", "outlook.office365.com",
                "<a@b.example>", MailOpenLinkState.Enabled))
            .ShouldBeNull();
    }

    [Test]
    public void A_missing_source_and_a_kind_without_a_builder_give_no_link_of_any_kind()
    {
        _resolver.LinkFor(null).ShouldBeNull();
        _resolver.LinkFor(new NoteLinkSource(SourceKind.Imap, null, "7:42", null)).ShouldBeNull();
    }

    [Test]
    public void A_slack_source_goes_to_the_slack_builder()
    {
        _resolver.For(new NoteLinkSource(SourceKind.Slack, "https://example.slack.com/", "D0CONV01:1.000001", null))
            .ShouldBe("https://example.slack.com/archives/D0CONV01/p1000001");
    }

    [Test]
    public void A_note_without_a_link_gets_the_refusal_the_ui_can_word()
    {
        var resolver = new NoteLinkResolver([new SlackNoteLinkBuilder(), new TelegramNoteLinkBuilder(), new MailNoteLinkBuilder()]);
        var account = Guid.NewGuid();

        resolver.RefusalFor(new NoteLinkSource(SourceKind.Telegram, null, "u123456789:4521", null)).ShouldBe(MailOpenLinkRefusal.NotMailNote);
        resolver.RefusalFor(new NoteLinkSource(SourceKind.Slack, "https://evil.test/", "C0CHAN01:1.000001", null))
            .ShouldBe(MailOpenLinkRefusal.NotMailNote);
        resolver.RefusalFor(Microsoft(account, "<a@b>", MailOpenLinkState.NotSetUp)).ShouldBe(MailOpenLinkRefusal.OpenLinksNotSetUp);
        resolver.RefusalFor(Microsoft(account, "<a@b>", MailOpenLinkState.NeedsRenewal)).ShouldBe(MailOpenLinkRefusal.OpenLinksNeedRenewal);
        resolver.RefusalFor(Microsoft(account, null, MailOpenLinkState.NotSetUp)).ShouldBe(MailOpenLinkRefusal.NoOpenLink);
        resolver.RefusalFor(new NoteLinkSource(
                SourceKind.Imap, null, "7:1", null, account, SourceAuthKind.Password, "me@example.org", "imap.example.org", "<a@b>"))
            .ShouldBe(MailOpenLinkRefusal.NoOpenLink);
    }

    [Test]
    public void A_blocked_note_gets_neither_a_link_nor_a_set_up_offer_from_either_method()
    {
        var blocker = Substitute.For<INoteLinkBlocker>();
        blocker.Blocks(Arg.Any<NoteLinkSource>()).Returns(true);
        var resolver = new NoteLinkResolver([new SlackNoteLinkBuilder(), new MailNoteLinkBuilder()], blocker);
        var account = Guid.NewGuid();
        var notSetUp = Microsoft(account, "<a@b>", MailOpenLinkState.NotSetUp);
        var webmail = new NoteLinkSource(
            SourceKind.Imap, null, "7:42", null, account, SourceAuthKind.Password, "me@gmx.net", "imap.gmx.net", "<a@b>");

        resolver.LinkFor(webmail).ShouldBeNull();
        resolver.For(webmail).ShouldBeNull();
        resolver.LinkFor(Microsoft(account, "<a@b>", MailOpenLinkState.Enabled)).ShouldBeNull();
        resolver.LinkFor(notSetUp).ShouldBeNull();
        resolver.RefusalFor(notSetUp).ShouldBe(MailOpenLinkRefusal.NoOpenLink);
        resolver.RefusalFor(Microsoft(account, "<a@b>", MailOpenLinkState.NeedsRenewal)).ShouldBe(MailOpenLinkRefusal.NoOpenLink);
        blocker.Received().Blocks(notSetUp);
    }

    [Test]
    public void Without_a_blocker_and_with_one_that_blocks_nothing_the_decisions_stay_as_they_are()
    {
        var blocker = Substitute.For<INoteLinkBlocker>();
        var resolver = new NoteLinkResolver([new MailNoteLinkBuilder()], blocker);
        var notSetUp = Microsoft(Guid.NewGuid(), "<a@b>", MailOpenLinkState.NotSetUp);

        resolver.RefusalFor(notSetUp).ShouldBe(MailOpenLinkRefusal.OpenLinksNotSetUp);
        new NoteLinkResolver([new MailNoteLinkBuilder()]).RefusalFor(notSetUp).ShouldBe(MailOpenLinkRefusal.OpenLinksNotSetUp);
        resolver.IsBlocked(notSetUp).ShouldBeFalse();
    }

    private static NoteLinkSource Microsoft(Guid account, string? messageId, MailOpenLinkState state) => new(
        SourceKind.Imap, null, "7:42", null, account, SourceAuthKind.MicrosoftOAuth, "me@hotmail.com", "outlook.office365.com", messageId, state);
}
