// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class NotifyOnlyNoteFactoryTests
{
    private const string AnnaId = "U0ANNA01";

    [TestCase(ChatContext.DirectMessage, "Anna", "de", "Anna hat dir direkt geschrieben.", 4)]
    [TestCase(ChatContext.GroupMessage, "Gruppennachricht", "de", "Anna hat dir in der Gruppe geschrieben.", 3)]
    [TestCase(ChatContext.ThreadReply, "#general (Thread)", "de-CH", "Anna hat dir im Thread in #general geschrieben.", 3)]
    [TestCase(ChatContext.Mention, "#general (Thread)", "de", "Anna hat dich in #general erwähnt.", 4)]
    [TestCase(ChatContext.DirectMessage, "Anna", "en", "Anna wrote to you directly.", 4)]
    [TestCase(ChatContext.ThreadReply, "#general (Thread)", "en-GB", "Anna replied in a thread in #general.", 3)]
    [TestCase(ChatContext.Mention, "#general", "fr", "Anna mentioned you in #general.", 4)]
    [TestCase(ChatContext.GroupMessage, "Gruppennachricht", "it", "Anna wrote to you in the group.", 3)]
    public void Without_a_preview_the_gist_is_the_fixed_sentence_of_the_context(
        ChatContext context, string subject, string language, string expectedGist, int expectedImportance)
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(context, subject, "Anna"), language, preview: null);

        note.Gist.ShouldBe(expectedGist);
        note.Importance.ShouldBe(expectedImportance);
        note.Kind.ShouldBe(NoteKind.Notification);
        note.Language.ShouldBe("und");
        note.ExpectedAction.ShouldBeNull();
        note.Deadline.ShouldBeNull();
    }

    [Test]
    public void A_preview_becomes_the_gist_and_the_template_keeps_topic_and_reason()
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(ChatContext.DirectMessage, "Anna", "Anna"), "de", preview: "Kommst du morgen?");

        note.Gist.ShouldBe("Kommst du morgen?");
        note.Topic.ShouldBe("Neue Nachricht von Anna");
        note.Reason.ShouldBe("Feste Regel: Quelle ohne KI, Wichtigkeit nach Art der Nachricht.");
    }

    [TestCase("en", "New message", "Someone wrote to you directly.", "Fixed rule: source without AI, importance by kind of message.")]
    [TestCase("de", "Neue Nachricht", "Jemand hat dir direkt geschrieben.", "Feste Regel: Quelle ohne KI, Wichtigkeit nach Art der Nachricht.")]
    public void A_missing_sender_name_uses_the_someone_wording_and_never_the_raw_id(
        string language, string expectedTopic, string expectedGist, string expectedReason)
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(ChatContext.DirectMessage, "Gruppennachricht", string.Empty), language, preview: "   ");

        note.Topic.ShouldBe(expectedTopic);
        note.Gist.ShouldBe(expectedGist);
        note.Reason.ShouldBe(expectedReason);
        note.Topic.ShouldNotContain(AnnaId);
        note.Gist.ShouldNotContain(AnnaId);
    }

    [Test]
    public void A_missing_sender_name_keeps_the_conversation_label_of_a_mention()
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(ChatContext.Mention, "#general", "  "), "de", preview: null);

        note.Gist.ShouldBe("Jemand hat dich in #general erwähnt.");
    }

    private static MessageRef Ref(ChatContext context, string subject, string senderName) => new()
    {
        Id = Guid.NewGuid(), SenderName = senderName, SenderAddress = AnnaId, Subject = subject, ChatContext = context,
        Platform = MessagePlatform.Slack, ExcludedFromAi = true,
    };
}
