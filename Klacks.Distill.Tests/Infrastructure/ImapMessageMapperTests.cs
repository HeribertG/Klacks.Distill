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

    private static MimeMessage NewMessage(string name, string address, string subject, MimeEntity body)
    {
        var message = new MimeMessage { Subject = subject, Body = body, Date = new DateTimeOffset(2026, 11, 26, 8, 0, 0, TimeSpan.FromHours(1)) };
        message.From.Add(new MailboxAddress(name, address));
        return message;
    }
}
