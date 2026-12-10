// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a mail note is built only from what Distill stored (account kind, sign-in kind, mailbox address, mail server,
/// the normalised Message-ID, the open-link state), never from message content (decisions D15 to D18).
/// </summary>
[TestFixture]
public class MailNoteLinkBuilderTests
{
    private const string MessageId = "<abc.123@mail.example.org>";

    private readonly MailNoteLinkBuilder _builder = new();

    [Test]
    public void A_microsoft_mail_with_message_id_and_enabled_open_links_is_resolved_on_request()
    {
        var link = _builder.Link(Microsoft(MessageId, MailOpenLinkState.Enabled));

        link.ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Exact, NoteOpenVia.OnRequest, null));
        _builder.Build(Microsoft(MessageId, MailOpenLinkState.Enabled)).ShouldBeNull();
    }

    [Test]
    public void A_microsoft_mail_without_message_id_has_no_link()
    {
        _builder.Link(Microsoft(null, MailOpenLinkState.Enabled)).ShouldBeNull();
    }

    [Test]
    public void A_microsoft_mail_with_an_unusable_message_id_has_no_link()
    {
        _builder.Link(Microsoft("not a message id", MailOpenLinkState.Enabled)).ShouldBeNull();
    }

    [TestCase(MailOpenLinkState.NotSetUp)]
    [TestCase(MailOpenLinkState.NeedsRenewal)]
    public void A_microsoft_mail_without_enabled_open_links_offers_the_setup_first(MailOpenLinkState state)
    {
        var link = _builder.Link(Microsoft(MessageId, state));

        link.ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Exact, NoteOpenVia.SetUp, null));
        _builder.Build(Microsoft(MessageId, state)).ShouldBeNull();
    }

    [TestCase(MailOpenLinkState.NotSetUp)]
    [TestCase(MailOpenLinkState.NeedsRenewal)]
    public void A_microsoft_mail_without_enabled_open_links_and_without_message_id_has_no_link(MailOpenLinkState state)
    {
        _builder.Link(Microsoft(null, state)).ShouldBeNull();
    }

    [TestCase("me@hotmail.com", "https://outlook.live.com/mail/0/")]
    [TestCase("me@Outlook.de", "https://outlook.live.com/mail/0/")]
    [TestCase("me@live.co.uk", "https://outlook.live.com/mail/0/")]
    [TestCase("me@contoso.example", "https://outlook.office.com/mail/")]
    [TestCase("not-an-address", "https://outlook.office.com/mail/")]
    public void A_declined_microsoft_mailbox_opens_outlook_at_the_inbox(string address, string expected)
    {
        foreach (var state in new[] { MailOpenLinkState.NotSetUp, MailOpenLinkState.NeedsRenewal })
        {
            foreach (var messageId in new[] { MessageId, null })
            {
                _builder.Link(Microsoft(messageId, state, address, declined: true))
                    .ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Mailbox, NoteOpenVia.Direct, expected));
            }
        }
    }

    [Test]
    public void Enabled_open_links_win_over_a_declined_choice()
    {
        _builder.Link(Microsoft(MessageId, MailOpenLinkState.Enabled, declined: true)).ShouldBe(NoteOpenLink.OnRequest());
        _builder.Link(Microsoft(null, MailOpenLinkState.Enabled, declined: true)).ShouldBeNull();
    }

    [Test]
    public void The_declined_choice_of_a_password_mailbox_changes_nothing()
    {
        var source = Password("me@example.org", "imap.example.org", MessageId) with { OpenLinksDeclined = true };

        _builder.Link(source).ShouldBeNull();
    }

    [Test]
    public void A_gmail_mail_links_to_the_search_for_its_id_in_the_owners_account()
    {
        var link = _builder.Link(Password("me@gmail.com", "imap.gmail.com", MessageId));

        link.ShouldNotBeNull();
        link.Kind.ShouldBe(NoteOpenLinkKind.Search);
        link.Via.ShouldBe(NoteOpenVia.Direct);
        link.Url.ShouldBe(
            "https://mail.google.com/mail/u/?authuser=me%40gmail.com#search/in%3Aanywhere%20rfc822msgid%3Aabc.123%40mail.example.org");
    }

    [Test]
    public void A_workspace_mailbox_on_the_gmail_server_also_gets_the_search()
    {
        _builder.Link(Password("anna@firma.example", "IMAP.GMAIL.COM", MessageId))!.Kind.ShouldBe(NoteOpenLinkKind.Search);
    }

    [TestCase("<a{b}@example.org>")]
    [TestCase("<a'b@example.org>")]
    [TestCase(null)]
    public void A_gmail_mail_without_a_plain_id_gets_the_gmail_mailbox(string? messageId)
    {
        var link = _builder.Link(Password("me@gmail.com", "imap.gmail.com", messageId));

        link.ShouldBe(new NoteOpenLink(NoteOpenLinkKind.Mailbox, NoteOpenVia.Direct, "https://mail.google.com/mail/u/?authuser=me%40gmail.com"));
    }

    [Test]
    public void An_address_with_url_characters_cannot_add_a_path_a_query_or_a_fragment()
    {
        var link = _builder.Link(Password("x/..?y=z#evil@gmail.com", "imap.gmail.com", MessageId));

        link.ShouldNotBeNull();
        var uri = new Uri(link.Url!);
        uri.Scheme.ShouldBe(Uri.UriSchemeHttps);
        uri.Host.ShouldBe("mail.google.com");
        uri.AbsolutePath.ShouldBe("/mail/u/");
        uri.Query.ShouldBe("?authuser=x%2F..%3Fy%3Dz%23evil%40gmail.com");
        uri.Fragment.ShouldStartWith("#search/in%3Aanywhere%20rfc822msgid%3A");
    }

    [TestCase("me@gmx.net", "imap.gmx.net", "https://www.gmx.net/mail/")]
    [TestCase("me@GMX.CH", "imap.gmx.net", "https://www.gmx.ch/mail/")]
    [TestCase("me@web.de", "IMAP.WEB.DE", "https://web.de/email/")]
    [TestCase("me@hostpoint.ch", "imap.mail.hostpoint.ch", "https://office.hostpoint.ch/")]
    [TestCase("me@my-own-company.ch", "IMAP.MAIL.HOSTPOINT.CH", "https://office.hostpoint.ch/")]
    [TestCase("me@icloud.com", "imap.mail.me.com", "https://www.icloud.com/mail")]
    [TestCase("me@me.com", "imap.mail.me.com", "https://www.icloud.com/mail")]
    [TestCase("me@mac.com", "imap.mail.me.com", "https://www.icloud.com/mail")]
    public void A_known_provider_gets_its_webmail_start_page_with_or_without_message_id(string address, string host, string url)
    {
        var expected = new NoteOpenLink(NoteOpenLinkKind.Mailbox, NoteOpenVia.Direct, url);

        _builder.Link(Password(address, host, MessageId)).ShouldBe(expected);
        _builder.Link(Password(address, host, null)).ShouldBe(expected);
    }

    [TestCase("me@gmx.at", "imap.gmx.net")]
    [TestCase("me@example.ch", "imap.mail.hostpoint.ch.evil.example")]
    [TestCase("me@example.ch", "evilimap.mail.hostpoint.ch")]
    [TestCase("me@example.ch", "imap.hostpoint.ch")]
    [TestCase("me@gmx.de", "imap.gmx.net")]
    [TestCase("me@bluewin.ch", "imaps.bluewin.ch")]
    [TestCase("me@gmx.net", "imap.evil.example")]
    [TestCase("me@example.org", "imap.example.org")]
    [TestCase("me gmail.com", "imap.gmail.com")]
    [TestCase("me @gmail.com", "imap.gmail.com")]
    [TestCase("", "imap.gmail.com")]
    [TestCase("me@gmail.com", "")]
    [TestCase("me@gmail.com", " ")]
    [TestCase("me@gmail.com", "imap.gmail.com.evil.example")]
    [TestCase("me@gmail.com", "evilgmail.com")]
    [TestCase("me@gmail.com", "imap.gmail.com.")]
    [TestCase("me@gmail.com", "ximap.gmail.com")]
    [TestCase("me@gmx.net", "imap.gmx.net.evil.example")]
    [TestCase("me@gmx.net", "evilimap.gmx.net")]
    [TestCase("me@gmx.net.evil.example", "imap.gmx.net")]
    [TestCase("me@evilgmx.net", "imap.gmx.net")]
    [TestCase("me@xweb.de", "imap.web.de")]
    [TestCase("me@icloud.com.evil.example", "imap.mail.me.com")]
    [TestCase("a@b@gmx.net", "imap.gmx.net")]
    [TestCase("@gmx.net", "imap.gmx.net")]
    [TestCase("me@", "imap.gmx.net")]
    public void Other_or_unusable_mailboxes_get_no_link(string address, string host)
    {
        _builder.Link(Password(address, host, MessageId)).ShouldBeNull();
    }

    [Test]
    public void A_password_mailbox_on_the_microsoft_server_has_no_link()
    {
        _builder.Link(Password("me@hotmail.com", "outlook.office365.com", MessageId)).ShouldBeNull();
    }

    [Test]
    public void A_microsoft_mail_link_needs_no_server_or_address_from_the_row()
    {
        var link = _builder.Link(new NoteLinkSource(
            SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.MicrosoftOAuth, null, null, MessageId, MailOpenLinkState.Enabled));

        link.ShouldBe(NoteOpenLink.OnRequest());
    }

    [Test]
    public void The_builder_belongs_to_mail()
    {
        _builder.Kind.ShouldBe(SourceKind.Imap);
    }

    [Test]
    public void The_string_forms_never_show_the_address_the_message_id_or_the_url()
    {
        var source = Password("marker-address@gmail.com", "imap.gmail.com", "<marker-id@example.org>");

        source.ToString().ShouldNotContain("marker");
        var link = _builder.Link(source)!;
        link.ToString().ShouldNotContain("marker");
        var resolved = new MailOpenLinkResolved(link.Kind, link.Url!);
        resolved.ToString().ShouldNotContain("marker");
        resolved.ToString().ShouldContain(nameof(MailOpenLinkResolved.LinkKind));
        var listed = new NoteListItem(
            Guid.NewGuid(), Guid.NewGuid(), "Account", MessagePlatform.Mail, "Sender", "sender@example.org", "Subject",
            DateTime.UnixEpoch, "Topic", "Gist", null, null, 3, NoteKind.Notification, "Reason", NoteGistKind.Summary,
            OpenUrl: link.Url, OpenLinkKind: link.Kind, OpenVia: link.Via);
        listed.ToString().ShouldNotContain("marker");
        listed.ToString().ShouldContain(nameof(NoteListItem.OpenLinkKind));
    }

    private static NoteLinkSource Microsoft(
        string? messageId, MailOpenLinkState state, string address = "me@hotmail.com", bool declined = false) => new(
        SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.MicrosoftOAuth, address, "outlook.office365.com",
        messageId, state, OpenLinksDeclined: declined);

    private static NoteLinkSource Password(string address, string host, string? messageId) => new(
        SourceKind.Imap, null, "7:42", null, Guid.NewGuid(), SourceAuthKind.Password, address, host, messageId);
}
