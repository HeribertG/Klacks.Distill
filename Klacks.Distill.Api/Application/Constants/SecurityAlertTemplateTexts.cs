// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed texts of the security alerts in the four languages of the owner notifications (Swiss German with "du" and no sharp s,
/// English, French, Italian), and the names of the platforms and browsers of the closed device vocabulary, which are the same in every
/// language. <c>{0}</c> is a count, an address or the date an announced change takes effect. No other text can reach a security alert.
/// </summary>
public static class SecurityAlertTemplateTexts
{
    public const string AddressFormat = "IP {0}";
    public const string DetailSeparator = ", ";
    public const string DeviceSeparator = " ";
    public const string TitleSeparator = ": ";
    public const string SentenceEnd = ".";

    public static readonly IReadOnlyDictionary<DevicePlatform, string> Platforms = new Dictionary<DevicePlatform, string>
    {
        [DevicePlatform.IPhone] = "iPhone",
        [DevicePlatform.IPad] = "iPad",
        [DevicePlatform.Android] = "Android",
        [DevicePlatform.Windows] = "Windows",
        [DevicePlatform.MacOs] = "macOS",
        [DevicePlatform.Linux] = "Linux",
    }.ToFrozenDictionary();

    public static readonly IReadOnlyDictionary<DeviceBrowser, string> Browsers = new Dictionary<DeviceBrowser, string>
    {
        [DeviceBrowser.Safari] = "Safari",
        [DeviceBrowser.Chrome] = "Chrome",
        [DeviceBrowser.Edge] = "Edge",
        [DeviceBrowser.Firefox] = "Firefox",
    }.ToFrozenDictionary();

    public static readonly IReadOnlyDictionary<string, SecurityAlertTemplateSet> ByLanguage =
        new Dictionary<string, SecurityAlertTemplateSet>
        {
            [OwnerNotificationLanguages.De] = new(
                Titles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.SignIn] = "Neue Anmeldung bei Distill",
                    [SignInEventKind.Setup] = "Distill wurde eingerichtet",
                    [SignInEventKind.PasswordChange] = "Das Passwort von Distill wurde geändert",
                    [SignInEventKind.SignOutEverywhere] = "Bei Distill wurden alle Geräte abgemeldet",
                    [SignInEventKind.SignInReset] = "Die Anmeldung von Distill wurde auf dem Server zurückgesetzt",
                    [SignInEventKind.TotpEnabled] = "Bei Distill wurde eine Authenticator-App verbunden",
                    [SignInEventKind.TotpDisabled] = "Bei Distill wurde die Authenticator-App entfernt",
                    [SignInEventKind.RecoveryCodesRenewed] = "Distill hat neue Wiederherstellungscodes erstellt",
                    [SignInEventKind.PasskeyAdded] = "Bei Distill wurde ein Passkey hinzugefügt",
                    [SignInEventKind.PasskeyRemoved] = "Bei Distill wurde ein Passkey entfernt",
                    [SignInEventKind.LocksLifted] = "Bei Distill wurden alle Anmeldesperren aufgehoben",
                    [SignInEventKind.NotificationRecipientChanged] = "Bei Distill wurde der Empfänger dieser Meldungen ersetzt (neuer Bot oder Chat); spätere Meldungen gehen nicht mehr hierher",
                    [SignInEventKind.NotificationRecipientRemoved] = "Bei Distill wurde der Empfänger dieser Meldungen entfernt; spätere Meldungen gehen nicht mehr hierher",
                    [SignInEventKind.LlmProviderEndpointChanged] = "Bei Distill wurde die Adresse eines KI-Anbieters gesetzt oder geändert; deine Nachrichten gehen von jetzt an dorthin",
                    [SignInEventKind.PasswordPathLocked] = "Distill hat die Anmeldung mit Passwort nach vielen Fehlversuchen gesperrt",
                    [SignInEventKind.RecoveryPathLocked] = "Distill hat die Anmeldung mit Wiederherstellungscode nach vielen Fehlversuchen gesperrt",
                    [SignInEventKind.PendingChangesCancelled] = "Bei Distill wurden die angekündigten Änderungen abgebrochen",
                    [SignInEventKind.PrivateDestinationsChanged] = "Bei Distill wurde die Liste der freigegebenen privaten Ziele geändert; sie bestimmt, mit welchen Adressen in einem privaten Netz sich Distill verbindet",
                }.ToFrozenDictionary(),
                FallbackTitle: "Sicherheitsereignis bei Distill",
                Methods: new Dictionary<OwnerAuthMethod, string>
                {
                    [OwnerAuthMethod.Password] = "Passwort",
                    [OwnerAuthMethod.PasswordTotp] = "Passwort und App-Code",
                    [OwnerAuthMethod.PasswordRecoveryCode] = "Passwort und Wiederherstellungscode",
                    [OwnerAuthMethod.Passkey] = "Passkey",
                }.ToFrozenDictionary(),
                UnknownPlatform: "unbekanntes Gerät",
                Advice: "Nicht du? In Distill unter «Mein Profil», «Angemeldete Geräte» überall abmelden und das Passwort ändern.",
                KindAdvice: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.Setup] = "Nicht du? Dann hat jemand anderes Distill eingerichtet: setze die Anmeldung auf dem Server zurück und richte Distill neu ein.",
                    [SignInEventKind.PasswordChange] = "Nicht du? Melde dich mit deinem Passkey an, entferne unter «Mein Profil», «Passkeys» unbekannte Passkeys und melde unter «Angemeldete Geräte» überall ab. Geht keine Anmeldung mehr, setze die Anmeldung auf dem Server zurück.",
                    [SignInEventKind.SignOutEverywhere] = "Nicht du? Melde dich neu an, ändere das Passwort und prüfe unter «Mein Profil», «Passkeys» die Liste.",
                    [SignInEventKind.SignInReset] = "Nicht du? Dann hat jemand Zugang zu deinem Server. Prüfe den Server und nach der neuen Einrichtung den Empfänger dieser Meldungen, die KI-Anbieter und die Konten.",
                    [SignInEventKind.TotpEnabled] = "Nicht du? Melde dich mit deinem Passkey an, verbinde unter «Mein Profil», «Authenticator-App» deine eigene App neu und ändere das Passwort.",
                    [SignInEventKind.TotpDisabled] = "Nicht du? Melde dich an, verbinde unter «Mein Profil», «Authenticator-App» deine App neu und ändere das Passwort.",
                    [SignInEventKind.RecoveryCodesRenewed] = "Nicht du? Deine bisherigen Wiederherstellungscodes gelten nicht mehr. Melde dich mit Passkey oder App-Code an, erstelle neue Codes und ändere das Passwort.",
                    [SignInEventKind.PasskeyAdded] = "Nicht du? Prüfe unter «Mein Profil», «Passkeys» die Liste und entferne unbekannte Passkeys; ändere danach das Passwort und melde überall ab.",
                    [SignInEventKind.PasskeyRemoved] = "Nicht du? Prüfe unter «Mein Profil», «Passkeys» die Liste, entferne unbekannte Passkeys, füge deinen wieder hinzu und ändere das Passwort.",
                    [SignInEventKind.LocksLifted] = "Nicht du? Dann hat sich jemand mit einem Passkey angemeldet: prüfe unter «Mein Profil», «Passkeys» die Liste und melde unter «Angemeldete Geräte» überall ab.",
                    [SignInEventKind.NotificationRecipientChanged] = "Nicht du? Melde dich an, richte unter Einstellungen, «Benachrichtigungen» deinen eigenen Bot und Chat wieder ein und ändere das Passwort.",
                    [SignInEventKind.NotificationRecipientRemoved] = "Nicht du? Melde dich an, richte unter Einstellungen, «Benachrichtigungen» deinen eigenen Bot und Chat wieder ein und ändere das Passwort.",
                    [SignInEventKind.LlmProviderEndpointChanged] = "Nicht du? Prüfe in den Einstellungen, Bereich «KI», die Anbieter und ihre Adressen, lösche unbekannte und ändere das Passwort.",
                    [SignInEventKind.PendingChangesCancelled] = "Nicht du? Dann konnte jemand anderes abbrechen: mit einem Passkey, mit Passwort und App-Code oder mit einem Code deiner Authenticator-App. Prüfe unter «Mein Profil» die Passkeys und die App und ändere das Passwort.",
                    [SignInEventKind.PrivateDestinationsChanged] = "Nicht du? Prüfe in den Einstellungen, Bereich «Konten», die Karte «Freigegebene private Ziele», entferne unbekannte Einträge und ändere das Passwort.",
                }.ToFrozenDictionary(),
                LockAdvice: "Jemand probiert Passwörter aus. Details unter «Mein Profil», «Sicherheit: Anmeldungen».",
                RecoveryLockAdvice: "Jemand kennt dein Passwort und hat falsche Wiederherstellungscodes probiert. Ändere sofort dein Passwort unter «Mein Profil».",
                RecoveryAdvice: "Nicht du? Jemand kennt dein Passwort und einen Wiederherstellungscode. Melde dich mit einem Passkey oder mit Passwort und App-Code an: das beendet diese Sitzung und bricht ihre Ankündigungen ab. Ändere danach das Passwort und erstelle neue Wiederherstellungscodes.",
                AnnouncedTitles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.PasskeyAdded] = "Bei Distill wurde mit einem Wiederherstellungscode ein Passkey hinzugefügt",
                    [SignInEventKind.PasswordChange] = "Bei Distill wurde angekündigt, das Passwort zu ändern",
                    [SignInEventKind.TotpEnabled] = "Bei Distill wurde angekündigt, die Authenticator-App zu ersetzen",
                    [SignInEventKind.TotpDisabled] = "Bei Distill wurde angekündigt, die Authenticator-App zu entfernen",
                    [SignInEventKind.RecoveryCodesRenewed] = "Bei Distill wurde angekündigt, neue Wiederherstellungscodes zu erstellen",
                    [SignInEventKind.PasskeyRemoved] = "Bei Distill wurde angekündigt, einen Passkey zu entfernen",
                },
                AnnouncedEffective: "Die Sitzung, die mit einem Wiederherstellungscode angemeldet ist, kann das ab {0} tun, wenn es niemand vorher abbricht.",
                AnnouncedAdvice: "Nicht du? Melde dich mit einem Passkey oder mit Passwort und App-Code an: das bricht alle Ankündigungen ab und meldet die Wiederherstellungs-Sitzungen ab. Ändere danach das Passwort und erstelle neue Wiederherstellungscodes.",
                ReminderPrefix: "Erinnerung: ",
                PasskeyTrustedFrom: "Er gilt ab {0} als dein eigener Passkey, wenn es niemand vorher abbricht.",
                ReminderAdvice: "Nicht du? Brich es jetzt ab: melde dich mit einem früheren Passkey oder mit Passwort und App-Code an, oder öffne die Seite «Angekündigte Änderungen abbrechen» und gib einen App-Code ein.",
                CancelLink: "Ohne Anmeldung abbrechen, nur mit einem App-Code (trau diesem Link nur in einer Nachricht deines eigenen Distill-Bots, prüfe die Adresse; die Seite fragt nie nach dem Passwort): {0}",
                Summary: "Distill: {0} weitere Sicherheitsereignisse. Details unter «Mein Profil», «Sicherheit: Anmeldungen»."),
            [OwnerNotificationLanguages.En] = new(
                Titles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.SignIn] = "New sign-in to Distill",
                    [SignInEventKind.Setup] = "Distill was set up",
                    [SignInEventKind.PasswordChange] = "The password of Distill was changed",
                    [SignInEventKind.SignOutEverywhere] = "Distill signed out every device",
                    [SignInEventKind.SignInReset] = "The sign-in of Distill was reset on the server",
                    [SignInEventKind.TotpEnabled] = "An authenticator app was connected to Distill",
                    [SignInEventKind.TotpDisabled] = "The authenticator app was removed from Distill",
                    [SignInEventKind.RecoveryCodesRenewed] = "Distill made new recovery codes",
                    [SignInEventKind.PasskeyAdded] = "A passkey was added to Distill",
                    [SignInEventKind.PasskeyRemoved] = "A passkey was removed from Distill",
                    [SignInEventKind.LocksLifted] = "Every sign-in lock of Distill was lifted",
                    [SignInEventKind.NotificationRecipientChanged] = "The recipient of these alerts was replaced in Distill (new bot or chat); later alerts no longer come here",
                    [SignInEventKind.NotificationRecipientRemoved] = "The recipient of these alerts was removed in Distill; later alerts no longer come here",
                    [SignInEventKind.LlmProviderEndpointChanged] = "The address of an AI provider was set or changed in Distill; your messages go there from now on",
                    [SignInEventKind.PasswordPathLocked] = "Distill locked the password sign-in after many failed attempts",
                    [SignInEventKind.RecoveryPathLocked] = "Distill locked the recovery-code sign-in after many failed attempts",
                    [SignInEventKind.PendingChangesCancelled] = "Announced changes at Distill were cancelled",
                    [SignInEventKind.PrivateDestinationsChanged] = "The list of approved private destinations was changed in Distill; it decides which addresses in a private network Distill connects to",
                }.ToFrozenDictionary(),
                FallbackTitle: "Security event at Distill",
                Methods: new Dictionary<OwnerAuthMethod, string>
                {
                    [OwnerAuthMethod.Password] = "password",
                    [OwnerAuthMethod.PasswordTotp] = "password and app code",
                    [OwnerAuthMethod.PasswordRecoveryCode] = "password and recovery code",
                    [OwnerAuthMethod.Passkey] = "passkey",
                }.ToFrozenDictionary(),
                UnknownPlatform: "unknown device",
                Advice: "Not you? In Distill, \"My Profile\", \"Signed-in devices\": sign out everywhere and change the password.",
                KindAdvice: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.Setup] = "Not you? Then somebody else set up Distill: reset the sign-in on the server and set Distill up again.",
                    [SignInEventKind.PasswordChange] = "Not you? Sign in with your passkey, remove unknown passkeys in \"My Profile\", \"Passkeys\" and sign out everywhere in \"Signed-in devices\". If no sign-in works any more, reset the sign-in on the server.",
                    [SignInEventKind.SignOutEverywhere] = "Not you? Sign in again, change the password and check the list in \"My Profile\", \"Passkeys\".",
                    [SignInEventKind.SignInReset] = "Not you? Then somebody has access to your server. Check the server, and after the new setup check the recipient of these alerts, the AI providers and the accounts.",
                    [SignInEventKind.TotpEnabled] = "Not you? Sign in with your passkey, connect your own app again in \"My Profile\", \"Authenticator app\" and change the password.",
                    [SignInEventKind.TotpDisabled] = "Not you? Sign in, connect your app again in \"My Profile\", \"Authenticator app\" and change the password.",
                    [SignInEventKind.RecoveryCodesRenewed] = "Not you? Your earlier recovery codes no longer work. Sign in with your passkey or an app code, make new codes and change the password.",
                    [SignInEventKind.PasskeyAdded] = "Not you? Check the list in \"My Profile\", \"Passkeys\" and remove unknown passkeys; then change the password and sign out everywhere.",
                    [SignInEventKind.PasskeyRemoved] = "Not you? Check the list in \"My Profile\", \"Passkeys\", remove unknown passkeys, add yours again and change the password.",
                    [SignInEventKind.LocksLifted] = "Not you? Then somebody signed in with a passkey: check the list in \"My Profile\", \"Passkeys\" and sign out everywhere in \"Signed-in devices\".",
                    [SignInEventKind.NotificationRecipientChanged] = "Not you? Sign in, set up your own bot and chat again in Settings, \"Notifications\" and change the password.",
                    [SignInEventKind.NotificationRecipientRemoved] = "Not you? Sign in, set up your own bot and chat again in Settings, \"Notifications\" and change the password.",
                    [SignInEventKind.LlmProviderEndpointChanged] = "Not you? Check the providers and their addresses in the settings, section \"AI\", delete unknown ones and change the password.",
                    [SignInEventKind.PendingChangesCancelled] = "Not you? Then somebody else could cancel: with a passkey, with the password and an app code, or with a code of your authenticator app. Check the passkeys and the app under \"My Profile\" and change the password.",
                    [SignInEventKind.PrivateDestinationsChanged] = "Not you? Check the card \"Approved private destinations\" in the settings, section \"Accounts\", remove unknown entries and change the password.",
                }.ToFrozenDictionary(),
                LockAdvice: "Somebody is trying passwords. Details in \"My Profile\", \"Security: sign-ins\".",
                RecoveryLockAdvice: "Somebody knows your password and tried wrong recovery codes. Change your password at once in \"My Profile\".",
                RecoveryAdvice: "Not you? Somebody knows your password and a recovery code. Sign in with a passkey or with your password and an app code: that ends this session and cancels its announcements. Then change the password and make new recovery codes.",
                AnnouncedTitles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.PasskeyAdded] = "A passkey was added at Distill with a recovery code",
                    [SignInEventKind.PasswordChange] = "A password change was announced at Distill",
                    [SignInEventKind.TotpEnabled] = "A replacement of the authenticator app was announced at Distill",
                    [SignInEventKind.TotpDisabled] = "A removal of the authenticator app was announced at Distill",
                    [SignInEventKind.RecoveryCodesRenewed] = "New recovery codes were announced at Distill",
                    [SignInEventKind.PasskeyRemoved] = "The removal of a passkey was announced at Distill",
                },
                AnnouncedEffective: "The session signed in with a recovery code can do it from {0}, unless somebody cancels it first.",
                AnnouncedAdvice: "Not you? Sign in with a passkey or with your password and an app code: that cancels every announcement and signs out the recovery sessions. Then change the password and make new recovery codes.",
                ReminderPrefix: "Reminder: ",
                PasskeyTrustedFrom: "It counts as your own passkey from {0}, unless somebody cancels it first.",
                ReminderAdvice: "Not you? Cancel it now: sign in with an earlier passkey or with your password and an app code, or open the page \"Cancel announced changes\" and enter an app code.",
                CancelLink: "Cancel without signing in, with an app code only (trust this link only in a message of your own Distill bot, check the address; the page never asks for the password): {0}",
                Summary: "Distill: {0} more security events. Details in \"My Profile\", \"Security: sign-ins\"."),
            [OwnerNotificationLanguages.Fr] = new(
                Titles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.SignIn] = "Nouvelle connexion à Distill",
                    [SignInEventKind.Setup] = "Distill a été configuré",
                    [SignInEventKind.PasswordChange] = "Le mot de passe de Distill a été changé",
                    [SignInEventKind.SignOutEverywhere] = "Distill a déconnecté tous les appareils",
                    [SignInEventKind.SignInReset] = "La connexion à Distill a été réinitialisée sur le serveur",
                    [SignInEventKind.TotpEnabled] = "Une application d'authentification a été connectée à Distill",
                    [SignInEventKind.TotpDisabled] = "L'application d'authentification a été retirée de Distill",
                    [SignInEventKind.RecoveryCodesRenewed] = "Distill a créé de nouveaux codes de récupération",
                    [SignInEventKind.PasskeyAdded] = "Une clé d'accès a été ajoutée à Distill",
                    [SignInEventKind.PasskeyRemoved] = "Une clé d'accès a été supprimée de Distill",
                    [SignInEventKind.LocksLifted] = "Tous les blocages de connexion de Distill ont été levés",
                    [SignInEventKind.NotificationRecipientChanged] = "Le destinataire de ces alertes a été remplacé dans Distill (nouveau bot ou chat) ; les alertes suivantes n'arriveront plus ici",
                    [SignInEventKind.NotificationRecipientRemoved] = "Le destinataire de ces alertes a été supprimé dans Distill ; les alertes suivantes n'arriveront plus ici",
                    [SignInEventKind.LlmProviderEndpointChanged] = "L'adresse d'un fournisseur d'IA a été définie ou modifiée dans Distill ; vos messages y sont envoyés désormais",
                    [SignInEventKind.PasswordPathLocked] = "Distill a bloqué la connexion par mot de passe après de nombreux échecs",
                    [SignInEventKind.RecoveryPathLocked] = "Distill a bloqué la connexion par code de récupération après de nombreux échecs",
                    [SignInEventKind.PendingChangesCancelled] = "Les modifications annoncées chez Distill ont été annulées",
                    [SignInEventKind.PrivateDestinationsChanged] = "La liste des destinations privées approuvées a été modifiée dans Distill ; elle détermine à quelles adresses d'un réseau privé Distill se connecte",
                }.ToFrozenDictionary(),
                FallbackTitle: "Événement de sécurité chez Distill",
                Methods: new Dictionary<OwnerAuthMethod, string>
                {
                    [OwnerAuthMethod.Password] = "mot de passe",
                    [OwnerAuthMethod.PasswordTotp] = "mot de passe et code d'application",
                    [OwnerAuthMethod.PasswordRecoveryCode] = "mot de passe et code de récupération",
                    [OwnerAuthMethod.Passkey] = "clé d'accès",
                }.ToFrozenDictionary(),
                UnknownPlatform: "appareil inconnu",
                Advice: "Ce n'est pas vous ? Dans Distill, « Mon profil », « Appareils connectés » : déconnectez-vous partout et changez le mot de passe.",
                KindAdvice: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.Setup] = "Ce n'est pas vous ? Alors quelqu'un d'autre a configuré Distill : réinitialisez la connexion sur le serveur et configurez Distill à nouveau.",
                    [SignInEventKind.PasswordChange] = "Ce n'est pas vous ? Connectez-vous avec votre clé d'accès, supprimez les clés inconnues dans « Mon profil », « Clés d'accès » et déconnectez-vous partout dans « Appareils connectés ». Si plus aucune connexion ne fonctionne, réinitialisez la connexion sur le serveur.",
                    [SignInEventKind.SignOutEverywhere] = "Ce n'est pas vous ? Reconnectez-vous, changez le mot de passe et vérifiez la liste dans « Mon profil », « Clés d'accès ».",
                    [SignInEventKind.SignInReset] = "Ce n'est pas vous ? Alors quelqu'un a accès à votre serveur. Vérifiez le serveur et, après la nouvelle configuration, le destinataire de ces alertes, les fournisseurs d'IA et les comptes.",
                    [SignInEventKind.TotpEnabled] = "Ce n'est pas vous ? Connectez-vous avec votre clé d'accès, reconnectez votre propre application dans « Mon profil », « Application d'authentification » et changez le mot de passe.",
                    [SignInEventKind.TotpDisabled] = "Ce n'est pas vous ? Connectez-vous, reconnectez votre application dans « Mon profil », « Application d'authentification » et changez le mot de passe.",
                    [SignInEventKind.RecoveryCodesRenewed] = "Ce n'est pas vous ? Vos anciens codes de récupération ne fonctionnent plus. Connectez-vous avec votre clé d'accès ou un code d'application, créez de nouveaux codes et changez le mot de passe.",
                    [SignInEventKind.PasskeyAdded] = "Ce n'est pas vous ? Vérifiez la liste dans « Mon profil », « Clés d'accès » et supprimez les clés inconnues ; changez ensuite le mot de passe et déconnectez-vous partout.",
                    [SignInEventKind.PasskeyRemoved] = "Ce n'est pas vous ? Vérifiez la liste dans « Mon profil », « Clés d'accès », supprimez les clés inconnues, ajoutez à nouveau la vôtre et changez le mot de passe.",
                    [SignInEventKind.LocksLifted] = "Ce n'est pas vous ? Alors quelqu'un s'est connecté avec une clé d'accès : vérifiez la liste dans « Mon profil », « Clés d'accès » et déconnectez-vous partout dans « Appareils connectés ».",
                    [SignInEventKind.NotificationRecipientChanged] = "Ce n'est pas vous ? Connectez-vous, configurez à nouveau votre propre bot et chat dans Paramètres, « Notifications » et changez le mot de passe.",
                    [SignInEventKind.NotificationRecipientRemoved] = "Ce n'est pas vous ? Connectez-vous, configurez à nouveau votre propre bot et chat dans Paramètres, « Notifications » et changez le mot de passe.",
                    [SignInEventKind.LlmProviderEndpointChanged] = "Ce n'est pas vous ? Vérifiez les fournisseurs et leurs adresses dans les paramètres, section « IA », supprimez les inconnus et changez le mot de passe.",
                    [SignInEventKind.PendingChangesCancelled] = "Ce n'est pas vous ? Quelqu'un d'autre a alors pu annuler : avec une clé d'accès, avec le mot de passe et un code d'application, ou avec un code de votre application d'authentification. Vérifiez les clés d'accès et l'application sous « Mon profil » et changez le mot de passe.",
                    [SignInEventKind.PrivateDestinationsChanged] = "Ce n'est pas vous ? Vérifiez la carte « Destinations privées approuvées » dans les paramètres, section « Comptes », supprimez les entrées inconnues et changez le mot de passe.",
                }.ToFrozenDictionary(),
                LockAdvice: "Quelqu'un essaie des mots de passe. Détails dans « Mon profil », « Sécurité : connexions ».",
                RecoveryLockAdvice: "Quelqu'un connaît votre mot de passe et a essayé de faux codes de récupération. Changez tout de suite votre mot de passe dans « Mon profil ».",
                RecoveryAdvice: "Ce n'est pas vous ? Quelqu'un connaît votre mot de passe et un code de récupération. Connectez-vous avec une clé d'accès ou avec le mot de passe et un code d'application : cela met fin à cette session et annule ses annonces. Changez ensuite le mot de passe et créez de nouveaux codes de récupération.",
                AnnouncedTitles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.PasskeyAdded] = "Une clé d'accès a été ajoutée chez Distill avec un code de récupération",
                    [SignInEventKind.PasswordChange] = "Un changement du mot de passe a été annoncé sur Distill",
                    [SignInEventKind.TotpEnabled] = "Le remplacement de l'application d'authentification a été annoncé sur Distill",
                    [SignInEventKind.TotpDisabled] = "La suppression de l'application d'authentification a été annoncée sur Distill",
                    [SignInEventKind.RecoveryCodesRenewed] = "De nouveaux codes de récupération ont été annoncés sur Distill",
                    [SignInEventKind.PasskeyRemoved] = "La suppression d'une clé d'accès a été annoncée sur Distill",
                },
                AnnouncedEffective: "La session connectée avec un code de récupération pourra le faire à partir du {0}, sauf si quelqu'un l'annule avant.",
                AnnouncedAdvice: "Ce n'est pas vous ? Connectez-vous avec une clé d'accès ou avec le mot de passe et un code d'application : cela annule toutes les annonces et déconnecte les sessions de récupération. Changez ensuite le mot de passe et créez de nouveaux codes de récupération.",
                ReminderPrefix: "Rappel : ",
                PasskeyTrustedFrom: "Elle comptera comme votre propre clé d'accès à partir du {0}, sauf si quelqu'un l'annule avant.",
                ReminderAdvice: "Ce n'est pas vous ? Annulez maintenant : connectez-vous avec une ancienne clé d'accès ou avec le mot de passe et un code d'application, ou ouvrez la page « Annuler les modifications annoncées » et saisissez un code d'application.",
                CancelLink: "Annuler sans vous connecter, avec un code d'application seulement (ne faites confiance à ce lien que dans un message de votre propre bot Distill, vérifiez l'adresse ; la page ne demande jamais le mot de passe) : {0}",
                Summary: "Distill : {0} autres événements de sécurité. Détails dans « Mon profil », « Sécurité : connexions »."),
            [OwnerNotificationLanguages.It] = new(
                Titles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.SignIn] = "Nuovo accesso a Distill",
                    [SignInEventKind.Setup] = "Distill è stato configurato",
                    [SignInEventKind.PasswordChange] = "La password di Distill è stata cambiata",
                    [SignInEventKind.SignOutEverywhere] = "Distill ha disconnesso tutti i dispositivi",
                    [SignInEventKind.SignInReset] = "L'accesso a Distill è stato reimpostato sul server",
                    [SignInEventKind.TotpEnabled] = "Un'app di autenticazione è stata collegata a Distill",
                    [SignInEventKind.TotpDisabled] = "L'app di autenticazione è stata rimossa da Distill",
                    [SignInEventKind.RecoveryCodesRenewed] = "Distill ha creato nuovi codici di recupero",
                    [SignInEventKind.PasskeyAdded] = "Una passkey è stata aggiunta a Distill",
                    [SignInEventKind.PasskeyRemoved] = "Una passkey è stata rimossa da Distill",
                    [SignInEventKind.LocksLifted] = "Tutti i blocchi di accesso di Distill sono stati rimossi",
                    [SignInEventKind.NotificationRecipientChanged] = "In Distill il destinatario di questi avvisi è stato sostituito (nuovo bot o chat); gli avvisi successivi non arriveranno più qui",
                    [SignInEventKind.NotificationRecipientRemoved] = "In Distill il destinatario di questi avvisi è stato rimosso; gli avvisi successivi non arriveranno più qui",
                    [SignInEventKind.LlmProviderEndpointChanged] = "In Distill è stato impostato o cambiato l'indirizzo di un fornitore di IA; d'ora in poi i tuoi messaggi vanno lì",
                    [SignInEventKind.PasswordPathLocked] = "Distill ha bloccato l'accesso con password dopo molti tentativi falliti",
                    [SignInEventKind.RecoveryPathLocked] = "Distill ha bloccato l'accesso con codice di recupero dopo molti tentativi falliti",
                    [SignInEventKind.PendingChangesCancelled] = "Le modifiche annunciate in Distill sono state annullate",
                    [SignInEventKind.PrivateDestinationsChanged] = "In Distill è stato cambiato l'elenco delle destinazioni private approvate; decide a quali indirizzi di una rete privata Distill si collega",
                }.ToFrozenDictionary(),
                FallbackTitle: "Evento di sicurezza in Distill",
                Methods: new Dictionary<OwnerAuthMethod, string>
                {
                    [OwnerAuthMethod.Password] = "password",
                    [OwnerAuthMethod.PasswordTotp] = "password e codice dell'app",
                    [OwnerAuthMethod.PasswordRecoveryCode] = "password e codice di recupero",
                    [OwnerAuthMethod.Passkey] = "passkey",
                }.ToFrozenDictionary(),
                UnknownPlatform: "dispositivo sconosciuto",
                Advice: "Non sei tu? In Distill, «Il mio profilo», «Dispositivi connessi»: esci ovunque e cambia la password.",
                KindAdvice: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.Setup] = "Non sei tu? Allora qualcun altro ha configurato Distill: reimposta l'accesso sul server e configura di nuovo Distill.",
                    [SignInEventKind.PasswordChange] = "Non sei tu? Accedi con la tua passkey, rimuovi le passkey sconosciute in «Il mio profilo», «Passkey» ed esci ovunque in «Dispositivi connessi». Se nessun accesso funziona più, reimposta l'accesso sul server.",
                    [SignInEventKind.SignOutEverywhere] = "Non sei tu? Accedi di nuovo, cambia la password e controlla l'elenco in «Il mio profilo», «Passkey».",
                    [SignInEventKind.SignInReset] = "Non sei tu? Allora qualcuno ha accesso al tuo server. Controlla il server e, dopo la nuova configurazione, il destinatario di questi avvisi, i fornitori di IA e gli account.",
                    [SignInEventKind.TotpEnabled] = "Non sei tu? Accedi con la tua passkey, collega di nuovo la tua app in «Il mio profilo», «App di autenticazione» e cambia la password.",
                    [SignInEventKind.TotpDisabled] = "Non sei tu? Accedi, collega di nuovo la tua app in «Il mio profilo», «App di autenticazione» e cambia la password.",
                    [SignInEventKind.RecoveryCodesRenewed] = "Non sei tu? I tuoi codici di recupero precedenti non valgono più. Accedi con la passkey o un codice dell'app, crea nuovi codici e cambia la password.",
                    [SignInEventKind.PasskeyAdded] = "Non sei tu? Controlla l'elenco in «Il mio profilo», «Passkey» e rimuovi le passkey sconosciute; poi cambia la password ed esci ovunque.",
                    [SignInEventKind.PasskeyRemoved] = "Non sei tu? Controlla l'elenco in «Il mio profilo», «Passkey», rimuovi le passkey sconosciute, aggiungi di nuovo la tua e cambia la password.",
                    [SignInEventKind.LocksLifted] = "Non sei tu? Allora qualcuno ha effettuato l'accesso con una passkey: controlla l'elenco in «Il mio profilo», «Passkey» ed esci ovunque in «Dispositivi connessi».",
                    [SignInEventKind.NotificationRecipientChanged] = "Non sei tu? Accedi, configura di nuovo il tuo bot e la tua chat in Impostazioni, «Notifiche» e cambia la password.",
                    [SignInEventKind.NotificationRecipientRemoved] = "Non sei tu? Accedi, configura di nuovo il tuo bot e la tua chat in Impostazioni, «Notifiche» e cambia la password.",
                    [SignInEventKind.LlmProviderEndpointChanged] = "Non sei tu? Controlla i fornitori e i loro indirizzi nelle impostazioni, sezione «IA», elimina quelli sconosciuti e cambia la password.",
                    [SignInEventKind.PendingChangesCancelled] = "Non sei tu? Allora qualcun altro ha potuto annullare: con una passkey, con la password e un codice dell'app, o con un codice della tua app di autenticazione. Controlla le passkey e l'app in «Il mio profilo» e cambia la password.",
                    [SignInEventKind.PrivateDestinationsChanged] = "Non sei tu? Controlla la scheda «Destinazioni private approvate» nelle impostazioni, sezione «Account», rimuovi le voci sconosciute e cambia la password.",
                }.ToFrozenDictionary(),
                LockAdvice: "Qualcuno sta provando delle password. Dettagli in «Il mio profilo», «Sicurezza: accessi».",
                RecoveryLockAdvice: "Qualcuno conosce la tua password e ha provato codici di recupero sbagliati. Cambia subito la password in «Il mio profilo».",
                RecoveryAdvice: "Non sei tu? Qualcuno conosce la tua password e un codice di recupero. Accedi con una passkey o con la password e un codice dell'app: così questa sessione finisce e i suoi annunci vengono annullati. Poi cambia la password e crea nuovi codici di recupero.",
                AnnouncedTitles: new Dictionary<SignInEventKind, string>
                {
                    [SignInEventKind.PasskeyAdded] = "In Distill è stata aggiunta una passkey con un codice di recupero",
                    [SignInEventKind.PasswordChange] = "Su Distill è stato annunciato un cambio della password",
                    [SignInEventKind.TotpEnabled] = "Su Distill è stata annunciata la sostituzione dell'app di autenticazione",
                    [SignInEventKind.TotpDisabled] = "Su Distill è stata annunciata la rimozione dell'app di autenticazione",
                    [SignInEventKind.RecoveryCodesRenewed] = "Su Distill sono stati annunciati nuovi codici di recupero",
                    [SignInEventKind.PasskeyRemoved] = "Su Distill è stata annunciata la rimozione di una passkey",
                },
                AnnouncedEffective: "La sessione entrata con un codice di recupero potrà farlo dal {0}, se nessuno lo annulla prima.",
                AnnouncedAdvice: "Non sei tu? Accedi con una passkey o con la password e un codice dell'app: così tutti gli annunci vengono annullati e le sessioni di recupero escono. Poi cambia la password e crea nuovi codici di recupero.",
                ReminderPrefix: "Promemoria: ",
                PasskeyTrustedFrom: "Conterà come tua passkey dal {0}, se nessuno lo annulla prima.",
                ReminderAdvice: "Non sei tu? Annulla ora: accedi con una passkey precedente o con la password e un codice dell'app, oppure apri la pagina «Annulla le modifiche annunciate» e inserisci un codice dell'app.",
                CancelLink: "Annulla senza accedere, solo con un codice dell'app (fidati di questo link solo in un messaggio del tuo bot Distill, controlla l'indirizzo; la pagina non chiede mai la password): {0}",
                Summary: "Distill: altri {0} eventi di sicurezza. Dettagli in «Il mio profilo», «Sicurezza: accessi»."),
        }.ToFrozenDictionary(StringComparer.Ordinal);
}
