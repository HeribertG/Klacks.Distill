// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Picks the chat note texts by the primary subtag of the note language (<c>de</c>, <c>en</c>, <c>fr</c>, <c>it</c>, any case);
/// English for every other value, also an empty or malformed one.
/// </summary>
internal static class ChatNoteTextSelector
{
    private static readonly ChatNoteTexts German = new(
        NotifyOnlyNoteTexts.TopicGerman, NotifyOnlyNoteTexts.TopicWithoutSenderGerman, NotifyOnlyNoteTexts.SomeoneGerman,
        NotifyOnlyNoteTexts.AConversationGerman, NotifyOnlyNoteTexts.DirectGerman, NotifyOnlyNoteTexts.GroupGerman,
        NotifyOnlyNoteTexts.ThreadGerman, NotifyOnlyNoteTexts.MentionGerman, NotifyOnlyNoteTexts.ReplyGerman, NotifyOnlyNoteTexts.OtherGerman,
        NotifyOnlyNoteTexts.ReasonGerman, ChatLabelTexts.GroupMessageGerman, NotifyOnlyNoteTexts.TopicFromAppGerman,
        NotifyOnlyNoteTexts.TopicFromUnnamedAppGerman, NotifyOnlyNoteTexts.AppSenderGerman, NotifyOnlyNoteTexts.SomeAppGerman,
        NotifyOnlyNoteTexts.EphemeralGerman);

    private static readonly ChatNoteTexts English = new(
        NotifyOnlyNoteTexts.TopicEnglish, NotifyOnlyNoteTexts.TopicWithoutSenderEnglish, NotifyOnlyNoteTexts.SomeoneEnglish,
        NotifyOnlyNoteTexts.AConversationEnglish, NotifyOnlyNoteTexts.DirectEnglish, NotifyOnlyNoteTexts.GroupEnglish,
        NotifyOnlyNoteTexts.ThreadEnglish, NotifyOnlyNoteTexts.MentionEnglish, NotifyOnlyNoteTexts.ReplyEnglish, NotifyOnlyNoteTexts.OtherEnglish,
        NotifyOnlyNoteTexts.ReasonEnglish, ChatLabelTexts.GroupMessageEnglish, NotifyOnlyNoteTexts.TopicFromAppEnglish,
        NotifyOnlyNoteTexts.TopicFromUnnamedAppEnglish, NotifyOnlyNoteTexts.AppSenderEnglish, NotifyOnlyNoteTexts.SomeAppEnglish,
        NotifyOnlyNoteTexts.EphemeralEnglish);

    private static readonly ChatNoteTexts French = new(
        NotifyOnlyNoteTexts.TopicFrench, NotifyOnlyNoteTexts.TopicWithoutSenderFrench, NotifyOnlyNoteTexts.SomeoneFrench,
        NotifyOnlyNoteTexts.AConversationFrench, NotifyOnlyNoteTexts.DirectFrench, NotifyOnlyNoteTexts.GroupFrench,
        NotifyOnlyNoteTexts.ThreadFrench, NotifyOnlyNoteTexts.MentionFrench, NotifyOnlyNoteTexts.ReplyFrench, NotifyOnlyNoteTexts.OtherFrench,
        NotifyOnlyNoteTexts.ReasonFrench, ChatLabelTexts.GroupMessageFrench, NotifyOnlyNoteTexts.TopicFromAppFrench,
        NotifyOnlyNoteTexts.TopicFromUnnamedAppFrench, NotifyOnlyNoteTexts.AppSenderFrench, NotifyOnlyNoteTexts.SomeAppFrench,
        NotifyOnlyNoteTexts.EphemeralFrench);

    private static readonly ChatNoteTexts Italian = new(
        NotifyOnlyNoteTexts.TopicItalian, NotifyOnlyNoteTexts.TopicWithoutSenderItalian, NotifyOnlyNoteTexts.SomeoneItalian,
        NotifyOnlyNoteTexts.AConversationItalian, NotifyOnlyNoteTexts.DirectItalian, NotifyOnlyNoteTexts.GroupItalian,
        NotifyOnlyNoteTexts.ThreadItalian, NotifyOnlyNoteTexts.MentionItalian, NotifyOnlyNoteTexts.ReplyItalian, NotifyOnlyNoteTexts.OtherItalian,
        NotifyOnlyNoteTexts.ReasonItalian, ChatLabelTexts.GroupMessageItalian, NotifyOnlyNoteTexts.TopicFromAppItalian,
        NotifyOnlyNoteTexts.TopicFromUnnamedAppItalian, NotifyOnlyNoteTexts.AppSenderItalian, NotifyOnlyNoteTexts.SomeAppItalian,
        NotifyOnlyNoteTexts.EphemeralItalian);

    internal static ChatNoteTexts For(string? noteLanguage)
    {
        var primary = (noteLanguage ?? string.Empty).Split(NotifyOnlyDefaults.LanguageSubtagSeparator)[0];
        return primary.ToLowerInvariant() switch
        {
            NotifyOnlyDefaults.GermanLanguage => German,
            NotifyOnlyDefaults.FrenchLanguage => French,
            NotifyOnlyDefaults.ItalianLanguage => Italian,
            _ => English,
        };
    }
}
