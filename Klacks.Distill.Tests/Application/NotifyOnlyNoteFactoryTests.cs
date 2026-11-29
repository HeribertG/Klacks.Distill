// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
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
    [TestCase(null, "Anna", "de", "Anna hat dir geschrieben.", 3)]
    [TestCase(ChatContext.DirectMessage, "Anna", "en", "Anna wrote to you directly.", 4)]
    [TestCase(ChatContext.GroupMessage, "Group message", "en", "Anna wrote to you in the group.", 3)]
    [TestCase(ChatContext.ThreadReply, "#general (Thread)", "en-GB", "Anna replied in a thread in #general.", 3)]
    [TestCase(ChatContext.Mention, "#general", "en", "Anna mentioned you in #general.", 4)]
    [TestCase(null, "Anna", "en", "Anna wrote to you.", 3)]
    [TestCase(ChatContext.DirectMessage, "Anna", "fr", "Anna vous a écrit directement.", 4)]
    [TestCase(ChatContext.GroupMessage, "Message de groupe", "fr-CH", "Anna vous a écrit dans le groupe.", 3)]
    [TestCase(ChatContext.ThreadReply, "#general (Thread)", "fr", "Anna a répondu à un fil de discussion dans #general.", 3)]
    [TestCase(ChatContext.Mention, "#general", "FR", "Anna a mentionné votre nom dans #general.", 4)]
    [TestCase(null, "Anna", "fr", "Anna vous a écrit.", 3)]
    [TestCase(ChatContext.DirectMessage, "Anna", "it", "Anna ti ha scritto direttamente.", 4)]
    [TestCase(ChatContext.GroupMessage, "Messaggio di gruppo", "it-CH", "Anna ti ha scritto nel gruppo.", 3)]
    [TestCase(ChatContext.ThreadReply, "#general (Thread)", "it", "Anna ha risposto in un thread in #general.", 3)]
    [TestCase(ChatContext.Mention, "#general", "it", "Anna ti ha menzionato in #general.", 4)]
    [TestCase(null, "Anna", "it", "Anna ti ha scritto.", 3)]
    public void Without_a_preview_the_gist_is_the_fixed_sentence_of_the_context_in_the_note_language(
        ChatContext? context, string subject, string language, string expectedGist, int expectedImportance)
    {
        var created = NotifyOnlyNoteFactory.Create(Ref(context, subject, "Anna"), language, preview: null);
        var note = created.Note;

        created.GistKind.ShouldBe(NoteGistKind.Template);
        note.Gist.ShouldBe(expectedGist);
        note.Importance.ShouldBe(expectedImportance);
        note.Kind.ShouldBe(NoteKind.Notification);
        note.Language.ShouldBe("und");
        note.ExpectedAction.ShouldBeNull();
        note.Deadline.ShouldBeNull();
    }

    [TestCase("de", "Neue Nachricht von Anna", "Feste Regel: Quelle ohne KI, Wichtigkeit nach Art der Nachricht.")]
    [TestCase("en", "New message from Anna", "Fixed rule: source without AI, importance by kind of message.")]
    [TestCase("fr", "Anna vous a envoyé un message", "Règle fixe : source sans IA, importance selon le type de message.")]
    [TestCase("it", "Nuovo messaggio da Anna", "Regola fissa: fonte senza IA, importanza secondo il tipo di messaggio.")]
    public void Topic_and_reason_follow_the_note_language(string language, string expectedTopic, string expectedReason)
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(ChatContext.DirectMessage, "Anna", "Anna"), language, preview: null).Note;

        note.Topic.ShouldBe(expectedTopic);
        note.Reason.ShouldBe(expectedReason);
    }

    [TestCase("es")]
    [TestCase("pt-BR")]
    [TestCase("")]
    [TestCase("deu")]
    [TestCase("frisian")]
    public void Any_other_note_language_gets_the_english_texts(string language)
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(ChatContext.Mention, "#general", "Anna"), language, preview: null).Note;

        note.Topic.ShouldBe("New message from Anna");
        note.Gist.ShouldBe("Anna mentioned you in #general.");
        note.Reason.ShouldBe("Fixed rule: source without AI, importance by kind of message.");
    }

    [Test]
    public void A_preview_becomes_the_gist_and_the_template_keeps_topic_and_reason()
    {
        var created = NotifyOnlyNoteFactory.Create(
            Ref(ChatContext.DirectMessage, "Anna", "Anna"), "de", new NoteGist("Kommst du morgen?", NoteGistKind.Preview));
        var note = created.Note;

        created.GistKind.ShouldBe(NoteGistKind.Preview);
        note.Gist.ShouldBe("Kommst du morgen?");
        note.Topic.ShouldBe("Neue Nachricht von Anna");
        note.Reason.ShouldBe("Feste Regel: Quelle ohne KI, Wichtigkeit nach Art der Nachricht.");
    }

    [TestCase("en", "New message", "Someone wrote to you directly.")]
    [TestCase("de", "Neue Nachricht", "Jemand hat dir direkt geschrieben.")]
    [TestCase("fr", "Nouveau message", "Quelqu'un vous a écrit directement.")]
    [TestCase("it", "Nuovo messaggio", "Qualcuno ti ha scritto direttamente.")]
    public void A_missing_sender_name_uses_the_someone_wording_and_never_the_raw_id(
        string language, string expectedTopic, string expectedGist)
    {
        var created = NotifyOnlyNoteFactory.Create(
            Ref(ChatContext.DirectMessage, string.Empty, string.Empty), language, new NoteGist("   ", NoteGistKind.Preview));
        var note = created.Note;

        created.GistKind.ShouldBe(NoteGistKind.Template);
        note.Topic.ShouldBe(expectedTopic);
        note.Gist.ShouldBe(expectedGist);
        note.Topic.ShouldNotContain(AnnaId);
        note.Gist.ShouldNotContain(AnnaId);
    }

    [Test]
    public void A_missing_sender_name_keeps_the_conversation_label_of_a_mention()
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(ChatContext.Mention, "#general", "  "), "de", preview: null).Note;

        note.Gist.ShouldBe("Jemand hat dich in #general erwähnt.");
    }

    [TestCase(ChatContext.Mention, "de", "Anna hat dich in einer Unterhaltung erwähnt.")]
    [TestCase(ChatContext.ThreadReply, "de", "Anna hat dir im Thread in einer Unterhaltung geschrieben.")]
    [TestCase(ChatContext.Mention, "en", "Anna mentioned you in a conversation.")]
    [TestCase(ChatContext.ThreadReply, "en", "Anna replied in a thread in a conversation.")]
    [TestCase(ChatContext.Mention, "fr", "Anna a mentionné votre nom dans une conversation.")]
    [TestCase(ChatContext.ThreadReply, "fr", "Anna a répondu à un fil de discussion dans une conversation.")]
    [TestCase(ChatContext.Mention, "it", "Anna ti ha menzionato in una conversazione.")]
    [TestCase(ChatContext.ThreadReply, "it", "Anna ha risposto in un thread in una conversazione.")]
    public void An_empty_conversation_label_uses_the_a_conversation_wording(ChatContext context, string language, string expectedGist)
    {
        var note = NotifyOnlyNoteFactory.Create(Ref(context, string.Empty, "Anna"), language, preview: null).Note;

        note.Gist.ShouldBe(expectedGist);
    }

    [TestCase("de", "Neue Nachricht von der App Anna", "Die App Anna hat dir direkt geschrieben.")]
    [TestCase("en", "New message from the app Anna", "The app Anna wrote to you directly.")]
    [TestCase("fr", "L'application Anna vous a envoyé un message", "L'application Anna vous a écrit directement.")]
    [TestCase("it", "Nuovo messaggio dall'app Anna", "L'app Anna ti ha scritto direttamente.")]
    public void A_message_from_an_app_named_like_a_person_says_that_the_sender_is_an_app(
        string language, string expectedTopic, string expectedGist)
    {
        var note = NotifyOnlyNoteFactory.Create(FromApp(Ref(ChatContext.DirectMessage, "Anna", "Anna")), language, preview: null).Note;

        note.Topic.ShouldBe(expectedTopic);
        note.Gist.ShouldBe(expectedGist);
    }

    [TestCase("de", "Neue Nachricht von einer App", "Eine App hat dich in #alerts erwähnt.")]
    [TestCase("en", "New message from an app", "An app mentioned you in #alerts.")]
    [TestCase("fr", "Une application vous a envoyé un message", "Une application a mentionné votre nom dans #alerts.")]
    [TestCase("it", "Nuovo messaggio da un'app", "Un'app ti ha menzionato in #alerts.")]
    public void A_message_from_an_app_without_a_name_says_that_an_app_sent_it(string language, string expectedTopic, string expectedGist)
    {
        var note = NotifyOnlyNoteFactory.Create(FromApp(Ref(ChatContext.Mention, "#alerts", string.Empty)), language, preview: null).Note;

        note.Topic.ShouldBe(expectedTopic);
        note.Gist.ShouldBe(expectedGist);
    }

    [Test]
    public void A_preview_of_an_app_message_keeps_the_app_in_the_topic()
    {
        var created = NotifyOnlyNoteFactory.Create(
            FromApp(Ref(ChatContext.DirectMessage, "CI Bot", "CI Bot")), "de", new NoteGist("Build failed", NoteGistKind.Preview));

        created.Note.Topic.ShouldBe("Neue Nachricht von der App CI Bot");
        created.Note.Gist.ShouldBe("Build failed");
    }

    [TestCase("de", NotifyOnlyNoteTexts.EphemeralGerman)]
    [TestCase("en", NotifyOnlyNoteTexts.EphemeralEnglish)]
    [TestCase("fr", NotifyOnlyNoteTexts.EphemeralFrench)]
    [TestCase("it", NotifyOnlyNoteTexts.EphemeralItalian)]
    public void A_disappearing_or_view_once_message_gets_the_fixed_sentence_and_never_its_preview(string language, string template)
    {
        var reference = new MessageRef { SenderName = "Anna", Subject = "Anna", ChatContext = ChatContext.DirectMessage };

        var note = NotifyOnlyNoteFactory.Create(reference, language, new NoteGist("secret words", NoteGistKind.Preview), ephemeral: true);

        note.GistKind.ShouldBe(NoteGistKind.Template);
        note.Note.Gist.ShouldBe(string.Format(CultureInfo.InvariantCulture, template, "Anna", "Anna"));
        note.Note.Gist.ShouldNotContain("secret words");
    }

    [TestCase("de", "Gruppennachricht")]
    [TestCase("de-AT", "Gruppennachricht")]
    [TestCase("en", "Group message")]
    [TestCase("fr", "Message de groupe")]
    [TestCase("it", "Messaggio di gruppo")]
    [TestCase("es", "Group message")]
    public void The_group_message_label_follows_the_note_language(string language, string expected)
    {
        ChatNoteTextSelector.For(language).GroupMessageLabel.ShouldBe(expected);
    }

    private static MessageRef FromApp(MessageRef messageRef)
    {
        messageRef.SenderIsBot = true;
        return messageRef;
    }

    private static MessageRef Ref(ChatContext? context, string subject, string senderName) => new()
    {
        Id = Guid.NewGuid(), SenderName = senderName, SenderAddress = AnnaId, Subject = subject, ChatContext = context,
        Platform = MessagePlatform.Slack, ExcludedFromAi = true,
    };
}
