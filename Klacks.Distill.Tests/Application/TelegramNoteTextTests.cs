// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The note of a Telegram reply to the owner's message, made without AI: its own sentence in the four core languages, importance 4
/// like every message addressed to him, and the shared direct-message and mention sentences for the other two contexts. A reply from
/// a bot gets the shared app wording at the sender word, so the reply sentence needs no app variant of its own.
/// </summary>
[TestFixture]
public class TelegramNoteTextTests
{
    [TestCase("de", "Anna hat in Team auf deine Nachricht geantwortet.")]
    [TestCase("en", "Anna replied to your message in Team.")]
    [TestCase("fr", "Anna a répondu à votre message dans Team.")]
    [TestCase("it", "Anna ha risposto al tuo messaggio in Team.")]
    [TestCase("pt", "Anna replied to your message in Team.")]
    public void A_reply_gets_its_own_sentence_in_the_note_language(string language, string expected)
    {
        var note = NotifyOnlyNoteFactory.Create(Reference(ChatContext.Reply, "Anna", "Team"), language, null);

        note.Note.Gist.ShouldBe(expected);
        note.GistKind.ShouldBe(NoteGistKind.Template);
    }

    [TestCase("de", "Die App Anna hat in Team auf deine Nachricht geantwortet.")]
    [TestCase("en", "The app Anna replied to your message in Team.")]
    [TestCase("fr", "L'application Anna a répondu à votre message dans Team.")]
    [TestCase("it", "L'app Anna ha risposto al tuo messaggio in Team.")]
    public void A_reply_from_a_bot_gets_the_app_wording(string language, string expected)
    {
        var reference = Reference(ChatContext.Reply, "Anna", "Team");
        reference.SenderIsBot = true;

        NotifyOnlyNoteFactory.Create(reference, language, null).Note.Gist.ShouldBe(expected);
    }

    [TestCase(ChatContext.Reply)]
    [TestCase(ChatContext.Mention)]
    [TestCase(ChatContext.DirectMessage)]
    public void Every_telegram_context_is_addressed_to_the_owner_and_gets_importance_four(ChatContext context)
    {
        NotifyOnlyImportance.For(context).ShouldBe(NotifyOnlyDefaults.AddressedImportance);
    }

    [Test]
    public void A_reply_without_a_chat_label_uses_the_conversation_wording()
    {
        var note = NotifyOnlyNoteFactory.Create(Reference(ChatContext.Reply, "Anna", string.Empty), "en", null);

        note.Note.Gist.ShouldBe("Anna replied to your message in a conversation.");
    }

    [Test]
    public void The_importance_floor_treats_a_reply_like_a_mention()
    {
        NoteImportanceFloor.Apply(NoteKind.Notification, 1, ChatContext.Reply)
            .ShouldBe(NoteImportanceFloor.Apply(NoteKind.Notification, 1, ChatContext.Mention));
    }

    private static MessageRef Reference(ChatContext context, string sender, string label) => new()
    {
        Id = Guid.NewGuid(),
        SenderName = sender,
        Subject = label,
        ChatContext = context,
        Platform = MessagePlatform.Telegram,
        ExcludedFromAi = true,
    };
}
