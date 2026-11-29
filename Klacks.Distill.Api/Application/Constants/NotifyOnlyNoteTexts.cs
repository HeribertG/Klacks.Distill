// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed texts of a note made without AI in the four core languages German, English, French (a person is addressed with
/// "vous") and Italian (a person is addressed with "tu"); English serves every other note language. Placeholders: <c>{0}</c> the
/// sender's name, <c>{1}</c> the conversation label. When the sender's name is not known, the "someone" word stands at the start of
/// the gist sentence and the topic has no sender; when the conversation label is empty, the "a conversation" wording fills
/// <c>{1}</c>. The sentences keep the sender as their subject, so no language needs elision before a name. When a bot or an app sent
/// the message, the topic says so and the sender of the gist sentence is "the app …" (or "an app" without a name), because an app
/// chooses its name freely. When the account shows a preview (design Amendment A), the preview replaces the gist sentence.
/// </summary>
public static class NotifyOnlyNoteTexts
{
    public const string TopicGerman = "Neue Nachricht von {0}";
    public const string TopicEnglish = "New message from {0}";
    public const string TopicFrench = "{0} vous a envoyé un message";
    public const string TopicItalian = "Nuovo messaggio da {0}";

    public const string TopicWithoutSenderGerman = "Neue Nachricht";
    public const string TopicWithoutSenderEnglish = "New message";
    public const string TopicWithoutSenderFrench = "Nouveau message";
    public const string TopicWithoutSenderItalian = "Nuovo messaggio";

    public const string SomeoneGerman = "Jemand";
    public const string SomeoneEnglish = "Someone";
    public const string SomeoneFrench = "Quelqu'un";
    public const string SomeoneItalian = "Qualcuno";

    public const string AConversationGerman = "einer Unterhaltung";
    public const string AConversationEnglish = "a conversation";
    public const string AConversationFrench = "une conversation";
    public const string AConversationItalian = "una conversazione";

    public const string DirectGerman = "{0} hat dir direkt geschrieben.";
    public const string GroupGerman = "{0} hat dir in der Gruppe geschrieben.";
    public const string ThreadGerman = "{0} hat dir im Thread in {1} geschrieben.";
    public const string MentionGerman = "{0} hat dich in {1} erwähnt.";
    public const string ReplyGerman = "{0} hat in {1} auf deine Nachricht geantwortet.";
    public const string OtherGerman = "{0} hat dir geschrieben.";

    public const string DirectEnglish = "{0} wrote to you directly.";
    public const string GroupEnglish = "{0} wrote to you in the group.";
    public const string ThreadEnglish = "{0} replied in a thread in {1}.";
    public const string MentionEnglish = "{0} mentioned you in {1}.";
    public const string ReplyEnglish = "{0} replied to your message in {1}.";
    public const string OtherEnglish = "{0} wrote to you.";

    public const string DirectFrench = "{0} vous a écrit directement.";
    public const string GroupFrench = "{0} vous a écrit dans le groupe.";
    public const string ThreadFrench = "{0} a répondu à un fil de discussion dans {1}.";
    public const string MentionFrench = "{0} a mentionné votre nom dans {1}.";
    public const string ReplyFrench = "{0} a répondu à votre message dans {1}.";
    public const string OtherFrench = "{0} vous a écrit.";

    public const string DirectItalian = "{0} ti ha scritto direttamente.";
    public const string GroupItalian = "{0} ti ha scritto nel gruppo.";
    public const string ThreadItalian = "{0} ha risposto in un thread in {1}.";
    public const string MentionItalian = "{0} ti ha menzionato in {1}.";
    public const string ReplyItalian = "{0} ha risposto al tuo messaggio in {1}.";
    public const string OtherItalian = "{0} ti ha scritto.";

    public const string EphemeralGerman = "{0} hat dir eine Nachricht geschickt, die sich selbst löscht oder nur einmal angesehen werden kann. Distill zeigt davon nichts.";
    public const string EphemeralEnglish = "{0} sent you a disappearing or view-once message. Distill shows none of it.";
    public const string EphemeralFrench = "{0} vous a envoyé un message éphémère ou à vue unique. Distill n'en montre rien.";
    public const string EphemeralItalian = "{0} ti ha inviato un messaggio effimero o visualizzabile una sola volta. Distill non ne mostra nulla.";

    public const string TopicFromAppGerman = "Neue Nachricht von der App {0}";
    public const string TopicFromAppEnglish = "New message from the app {0}";
    public const string TopicFromAppFrench = "L'application {0} vous a envoyé un message";
    public const string TopicFromAppItalian = "Nuovo messaggio dall'app {0}";

    public const string TopicFromUnnamedAppGerman = "Neue Nachricht von einer App";
    public const string TopicFromUnnamedAppEnglish = "New message from an app";
    public const string TopicFromUnnamedAppFrench = "Une application vous a envoyé un message";
    public const string TopicFromUnnamedAppItalian = "Nuovo messaggio da un'app";

    public const string AppSenderGerman = "Die App {0}";
    public const string AppSenderEnglish = "The app {0}";
    public const string AppSenderFrench = "L'application {0}";
    public const string AppSenderItalian = "L'app {0}";

    public const string SomeAppGerman = "Eine App";
    public const string SomeAppEnglish = "An app";
    public const string SomeAppFrench = "Une application";
    public const string SomeAppItalian = "Un'app";

    public const string ReasonGerman = "Feste Regel: Quelle ohne KI, Wichtigkeit nach Art der Nachricht.";
    public const string ReasonEnglish = "Fixed rule: source without AI, importance by kind of message.";
    public const string ReasonFrench = "Règle fixe : source sans IA, importance selon le type de message.";
    public const string ReasonItalian = "Regola fissa: fonte senza IA, importanza secondo il tipo di messaggio.";
}
