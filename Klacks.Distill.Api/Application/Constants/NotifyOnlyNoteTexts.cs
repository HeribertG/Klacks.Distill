// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed texts of a note made without AI, German and English (English for every other note language). Placeholders: <c>{0}</c> the
/// sender's name, <c>{1}</c> the conversation label. When the sender's name is not known, the "someone" word stands at the start of the
/// gist sentence and the topic has no sender. When the account shows a preview (design Amendment A), the preview replaces the gist
/// sentence.
/// </summary>
public static class NotifyOnlyNoteTexts
{
    public const string TopicGerman = "Neue Nachricht von {0}";
    public const string TopicEnglish = "New message from {0}";
    public const string TopicWithoutSenderGerman = "Neue Nachricht";
    public const string TopicWithoutSenderEnglish = "New message";

    public const string SomeoneGerman = "Jemand";
    public const string SomeoneEnglish = "Someone";

    public const string DirectGerman = "{0} hat dir direkt geschrieben.";
    public const string GroupGerman = "{0} hat dir in der Gruppe geschrieben.";
    public const string ThreadGerman = "{0} hat dir im Thread in {1} geschrieben.";
    public const string MentionGerman = "{0} hat dich in {1} erwähnt.";
    public const string OtherGerman = "{0} hat dir geschrieben.";

    public const string DirectEnglish = "{0} wrote to you directly.";
    public const string GroupEnglish = "{0} wrote to you in the group.";
    public const string ThreadEnglish = "{0} replied in a thread in {1}.";
    public const string MentionEnglish = "{0} mentioned you in {1}.";
    public const string OtherEnglish = "{0} wrote to you.";

    public const string ReasonGerman = "Feste Regel: Quelle ohne KI, Wichtigkeit nach Art der Nachricht.";
    public const string ReasonEnglish = "Fixed rule: source without AI, importance by kind of message.";
}
