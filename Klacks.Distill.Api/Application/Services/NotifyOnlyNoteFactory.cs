// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Builds the note of a message that must not reach any AI (design section 2.4 and Amendment A) from the stored reference alone: topic
/// "new message from …", the gist is the preview when one is given (it keeps its kind: Preview for the other person's words,
/// ContentLabel for a label key), otherwise a fixed sentence per chat context (kind Template); no expected action,
/// no deadline, kind Notification, importance by context, language "und". The texts follow the note language
/// (<see cref="ChatNoteTextSelector"/>: German, English, French, Italian, English for every other one). A reference without a sender
/// name (the name could not be resolved) gets the "someone" wording, one without a conversation label the "a conversation" wording;
/// the sender's address (a raw platform id) is never shown. No model is involved.
/// </summary>
internal static class NotifyOnlyNoteFactory
{
    internal static NotifyOnlyNote Create(MessageRef messageRef, string noteLanguage, NoteGist? preview)
    {
        var texts = ChatNoteTextSelector.For(noteLanguage);
        var known = !string.IsNullOrWhiteSpace(messageRef.SenderName);
        var sender = known ? messageRef.SenderName : texts.Someone;
        var label = ChatSubject.LabelOf(messageRef.Subject);
        if (string.IsNullOrWhiteSpace(label))
        {
            label = texts.AConversation;
        }

        var topic = known ? Format(texts.Topic, sender, label) : texts.TopicWithoutSender;
        var gist = preview is not null && !string.IsNullOrWhiteSpace(preview.Text)
            ? preview
            : new NoteGist(Format(GistTemplate(messageRef.ChatContext, texts), sender, label), NoteGistKind.Template);
        var note = new DistilledNote(
            topic,
            gist.Text,
            null,
            null,
            NotifyOnlyImportance.For(messageRef.ChatContext),
            texts.Reason,
            NotifyOnlyDefaults.UndeterminedLanguage,
            NoteKind.Notification);
        return new NotifyOnlyNote(note, gist.Kind);
    }

    private static string GistTemplate(ChatContext? context, ChatNoteTexts texts) => context switch
    {
        ChatContext.DirectMessage => texts.Direct,
        ChatContext.GroupMessage => texts.Group,
        ChatContext.ThreadReply => texts.Thread,
        ChatContext.Mention => texts.Mention,
        _ => texts.Other,
    };

    private static string Format(string template, string sender, string label) =>
        string.Format(CultureInfo.InvariantCulture, template, sender, label);
}
