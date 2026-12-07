// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mail;
using MimeKit;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class ImapMessageMapperTests
{
    private const long UidValidity = 7;
    private const uint Uid = 42;

    [Test]
    public void A_plain_text_mail_is_mapped_with_sender_subject_time_and_body()
    {
        var message = NewMessage("Anna Muster", "anna@example.org", "Offer", new TextPart("plain") { Text = "Please reply by Friday." });

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.Uid.ShouldBe(42);
        mapped.ExternalId.ShouldBe("7:42");
        mapped.SenderName.ShouldBe("Anna Muster");
        mapped.SenderAddress.ShouldBe("anna@example.org");
        mapped.Subject.ShouldBe("Offer");
        mapped.ReceivedUtc.ShouldBe(new DateTime(2026, 11, 26, 7, 0, 0, DateTimeKind.Utc));
        mapped.ReceivedUtc.Kind.ShouldBe(DateTimeKind.Utc);
        mapped.BodyText.ShouldBe("Please reply by Friday.");
        mapped.IsBulk.ShouldBeFalse();
        mapped.Platform.ShouldBe(MessagePlatform.Mail);
    }

    [Test]
    public void An_html_only_mail_is_reduced_to_its_visible_text()
    {
        var html = "<html><head><style>p{color:red}</style><script>alert('x')</script></head><body><p>Hello &amp; welcome</p></body></html>";
        var message = NewMessage("Shop", "shop@example.org", "News", new TextPart("html") { Text = html });

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.BodyText.ShouldContain("Hello & welcome");
        mapped.BodyText.ShouldNotContain("color:red");
        mapped.BodyText.ShouldNotContain("alert");
        mapped.BodyText.ShouldNotContain("<p>");
    }

    [Test]
    public void A_stray_closing_style_tag_does_not_unhide_a_later_style_block()
    {
        var html = "</style><style>p{color:red}</style><p>Visible text</p>";
        var message = NewMessage("Shop", "shop@example.org", "News", new TextPart("html") { Text = html });

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.BodyText.ShouldContain("Visible text");
        mapped.BodyText.ShouldNotContain("color:red");
    }

    [Test]
    public void A_mail_with_a_second_from_address_gets_no_platform_and_takes_the_bulk_check()
    {
        var message = NewMessage("Discord", "notifications@discord.com", "News", new TextPart("plain") { Text = "x" });
        message.From.Add(new MailboxAddress("Other", "someone@evil.example"));
        message.Headers.Add("List-Unsubscribe", "<mailto:leave@discord.com>");

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.Platform.ShouldBe(MessagePlatform.Mail);
        mapped.IsBulk.ShouldBeTrue();
    }

    [Test]
    public void A_sender_domain_the_normalisation_refuses_gets_no_platform_and_takes_the_bulk_check()
    {
        var message = NewMessage("Discord", "notifications@a_b.discord.com", "News", new TextPart("plain") { Text = "x" });
        message.Headers.Add("List-Unsubscribe", "<mailto:leave@discord.com>");

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.Platform.ShouldBe(MessagePlatform.Mail);
        mapped.IsBulk.ShouldBeTrue();
    }

    [Test]
    public void A_platform_notification_is_not_treated_as_bulk_even_with_list_headers()
    {
        var message = NewMessage("LinkedIn", "messages-noreply@linkedin.com", "New message", new TextPart("plain") { Text = "x" });
        message.Headers.Add("List-Unsubscribe", "<mailto:leave@linkedin.com>");

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.Platform.ShouldBe(MessagePlatform.LinkedIn);
        mapped.IsBulk.ShouldBeFalse();
    }

    [Test]
    public void A_newsletter_is_bulk()
    {
        var message = NewMessage("News", "news@example.org", "Weekly", new TextPart("plain") { Text = "x" });
        message.Headers.Add("List-Unsubscribe", "<mailto:leave@example.org>");

        ImapMessageMapper.Map(message, UidValidity, Uid).IsBulk.ShouldBeTrue();
    }

    [Test]
    public void The_message_id_is_kept_in_its_bracket_form()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.MessageId = "abc.123@mail.example.org";

        ImapMessageMapper.Map(message, UidValidity, Uid).InternetMessageId.ShouldBe("<abc.123@mail.example.org>");
    }

    [Test]
    public void A_mail_without_a_message_id_header_has_none()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.Headers.Remove(HeaderId.MessageId);

        ImapMessageMapper.Map(message, UidValidity, Uid).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public void A_mail_with_two_message_id_headers_has_none_because_no_one_is_guessed()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.MessageId = "first@example.org";
        message.Headers.Add(HeaderId.MessageId, "<second@example.org>");

        ImapMessageMapper.Map(message, UidValidity, Uid).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public void An_empty_message_id_header_has_none()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.Headers[HeaderId.MessageId] = string.Empty;

        ImapMessageMapper.Map(message, UidValidity, Uid).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public void A_message_id_header_that_is_not_an_id_has_none()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.Headers[HeaderId.MessageId] = "this is no id (at all)";

        ImapMessageMapper.Map(message, UidValidity, Uid).InternetMessageId.ShouldBeNull();
    }

    [Test]
    public void An_over_long_message_id_header_has_none_and_does_not_make_the_mapping_fail()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.Headers[HeaderId.MessageId] = $"<{new string('a', 5000)}@example.org>";

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.InternetMessageId.ShouldBeNull();
        mapped.Subject.ShouldBe("Offer");
    }

    [Test]
    public void The_string_form_of_a_mapped_mail_never_shows_its_message_id()
    {
        var message = NewMessage("Anna", "anna@example.org", "Offer", new TextPart("plain") { Text = "x" });
        message.MessageId = "string-form-marker@example.org";

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.InternetMessageId.ShouldBe("<string-form-marker@example.org>");
        mapped.ToString().ShouldNotContain("string-form-marker");
    }

    [Test]
    public void The_mapped_mail_carries_the_authentication_facts_of_its_headers()
    {
        var message = Klacks.Distill.Tests.Infrastructure.RawMail.Load(
            Klacks.Distill.Tests.Domain.AuthenticityFixtures.Mail(
                "GitHub <notifications@github.com>", Klacks.Distill.Tests.Domain.AuthenticityFixtures.GmailPass));

        var mapped = ImapMessageMapper.Map(message, UidValidity, Uid);

        mapped.Authentication.ShouldNotBeNull();
        mapped.Authentication.Fields.Single().AuthServId.ShouldBe("mx.google.com");
        mapped.ToString().ShouldNotContain("mx.google.com");
    }

    private static MimeMessage NewMessage(string name, string address, string subject, MimeEntity body)
    {
        var message = new MimeMessage { Subject = subject, Body = body, Date = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.FromHours(1)) };
        message.From.Add(new MailboxAddress(name, address));
        return message;
    }
}
