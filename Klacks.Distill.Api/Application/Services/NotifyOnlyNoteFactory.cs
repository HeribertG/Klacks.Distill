// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Builds the note of a message that must not reach any AI (design section 2.4 and Amendment A) from the stored reference alone: topic
/// "new message from …", the gist is the preview when one is given, otherwise a fixed sentence per chat context; no expected action,
/// no deadline, kind Notification, importance by context, language "und". German texts for a German note language, English for every
/// other one. A reference without a sender name (the name could not be resolved) gets the "someone" wording; the sender's address
/// (a raw platform id) is never shown. No model is involved.
/// </summary>
internal static class NotifyOnlyNoteFactory
{
    internal static DistilledNote Create(MessageRef messageRef, string noteLanguage, string? preview)
    {
        var german = IsGerman(noteLanguage);
        var known = !string.IsNullOrWhiteSpace(messageRef.SenderName);
        var sender = known ? messageRef.SenderName : german ? NotifyOnlyNoteTexts.SomeoneGerman : NotifyOnlyNoteTexts.SomeoneEnglish;
        var label = ChatSubject.LabelOf(messageRef.Subject);
        var topic = known
            ? Format(german ? NotifyOnlyNoteTexts.TopicGerman : NotifyOnlyNoteTexts.TopicEnglish, sender, label)
            : german ? NotifyOnlyNoteTexts.TopicWithoutSenderGerman : NotifyOnlyNoteTexts.TopicWithoutSenderEnglish;
        var gist = string.IsNullOrWhiteSpace(preview) ? Format(GistTemplate(messageRef.ChatContext, german), sender, label) : preview;
        return new DistilledNote(
            topic,
            gist,
            null,
            null,
            NotifyOnlyImportance.For(messageRef.ChatContext),
            german ? NotifyOnlyNoteTexts.ReasonGerman : NotifyOnlyNoteTexts.ReasonEnglish,
            NotifyOnlyDefaults.UndeterminedLanguage,
            NoteKind.Notification);
    }

    private static string GistTemplate(ChatContext? context, bool german) => context switch
    {
        ChatContext.DirectMessage => german ? NotifyOnlyNoteTexts.DirectGerman : NotifyOnlyNoteTexts.DirectEnglish,
        ChatContext.GroupMessage => german ? NotifyOnlyNoteTexts.GroupGerman : NotifyOnlyNoteTexts.GroupEnglish,
        ChatContext.ThreadReply => german ? NotifyOnlyNoteTexts.ThreadGerman : NotifyOnlyNoteTexts.ThreadEnglish,
        ChatContext.Mention => german ? NotifyOnlyNoteTexts.MentionGerman : NotifyOnlyNoteTexts.MentionEnglish,
        _ => german ? NotifyOnlyNoteTexts.OtherGerman : NotifyOnlyNoteTexts.OtherEnglish,
    };

    private static bool IsGerman(string noteLanguage) =>
        string.Equals(noteLanguage.Split(NotifyOnlyDefaults.LanguageSubtagSeparator)[0], NotifyOnlyDefaults.GermanLanguage, StringComparison.OrdinalIgnoreCase);

    private static string Format(string template, string sender, string label) =>
        string.Format(CultureInfo.InvariantCulture, template, sender, label);
}
