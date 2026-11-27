// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Domain;

[TestFixture]
public class ChatMessageIdTests
{
    private const string Conversation = "D0123ABCD";
    private const string Timestamp = "1764230400.123456";
    private const string Expected = "D0123ABCD:1764230400.123456";

    [Test]
    public void The_id_is_conversation_and_timestamp_and_reads_back()
    {
        var id = ChatMessageId.Build(Conversation, Timestamp);

        id.ShouldBe(Expected);
        id.Length.ShouldBeLessThanOrEqualTo(FieldLimits.ExternalIdLength);
        ChatMessageId.TryParse(id, out var conversation, out var ts).ShouldBeTrue();
        conversation.ShouldBe(Conversation);
        ts.ShouldBe(Timestamp);
    }

    [TestCase("")]
    [TestCase("D0123ABCD")]
    [TestCase(":1764230400.123456")]
    [TestCase("D0123ABCD:")]
    [TestCase("D0123ABCD:1764230400")]
    [TestCase("D0123ABCD:.123456")]
    [TestCase("D0123ABCD:1764230400.")]
    [TestCase("D0123ABCD:1764230400.12.34")]
    [TestCase("D01-23:1764230400.123456")]
    [TestCase("D0123ABCD:1764230400.123456:x")]
    [TestCase("7:42")]
    public void A_malformed_id_does_not_parse(string externalId)
    {
        ChatMessageId.TryParse(externalId, out var conversation, out var ts).ShouldBeFalse();
        conversation.ShouldBeNull();
        ts.ShouldBeNull();
    }

    [Test]
    public void A_chat_id_is_never_read_as_a_mail_id()
    {
        ExternalMessageId.TryParse(Expected, out _, out _).ShouldBeFalse();
    }

    [Test]
    public void A_conversation_id_longer_than_the_column_does_not_parse()
    {
        var tooLong = new string('C', FieldLimits.ChatIdLength + 1);

        ChatMessageId.TryParse($"{tooLong}:{Timestamp}", out _, out _).ShouldBeFalse();
    }
}
