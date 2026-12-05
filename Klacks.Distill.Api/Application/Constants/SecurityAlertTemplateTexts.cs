// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed texts of the security alerts in the four languages of the owner notifications (Swiss German with "du" and no sharp s,
/// English, French, Italian), and the names of the platforms and browsers of the closed device vocabulary, which are the same in every
/// language. <c>{0}</c> is a count or an address. No other text can reach a security alert.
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
                    [SignInEventKind.PasswordPathLocked] = "Distill hat die Anmeldung mit Passwort nach vielen Fehlversuchen gesperrt",
                    [SignInEventKind.RecoveryPathLocked] = "Distill hat die Anmeldung mit Wiederherstellungscode nach vielen Fehlversuchen gesperrt",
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
                LockAdvice: "Jemand probiert Passwörter aus. Details unter «Mein Profil», «Sicherheit: Anmeldungen».",
                RecoveryLockAdvice: "Jemand kennt dein Passwort und hat falsche Wiederherstellungscodes probiert. Ändere sofort dein Passwort unter «Mein Profil».",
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
                    [SignInEventKind.PasswordPathLocked] = "Distill locked the password sign-in after many failed attempts",
                    [SignInEventKind.RecoveryPathLocked] = "Distill locked the recovery-code sign-in after many failed attempts",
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
                LockAdvice: "Somebody is trying passwords. Details in \"My Profile\", \"Security: sign-ins\".",
                RecoveryLockAdvice: "Somebody knows your password and tried wrong recovery codes. Change your password at once in \"My Profile\".",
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
                    [SignInEventKind.PasswordPathLocked] = "Distill a bloqué la connexion par mot de passe après de nombreux échecs",
                    [SignInEventKind.RecoveryPathLocked] = "Distill a bloqué la connexion par code de récupération après de nombreux échecs",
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
                LockAdvice: "Quelqu'un essaie des mots de passe. Détails dans « Mon profil », « Sécurité : connexions ».",
                RecoveryLockAdvice: "Quelqu'un connaît votre mot de passe et a essayé de faux codes de récupération. Changez tout de suite votre mot de passe dans « Mon profil ».",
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
                    [SignInEventKind.PasswordPathLocked] = "Distill ha bloccato l'accesso con password dopo molti tentativi falliti",
                    [SignInEventKind.RecoveryPathLocked] = "Distill ha bloccato l'accesso con codice di recupero dopo molti tentativi falliti",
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
                LockAdvice: "Qualcuno sta provando delle password. Dettagli in «Il mio profilo», «Sicurezza: accessi».",
                RecoveryLockAdvice: "Qualcuno conosce la tua password e ha provato codici di recupero sbagliati. Cambia subito la password in «Il mio profilo».",
                Summary: "Distill: altri {0} eventi di sicurezza. Dettagli in «Il mio profilo», «Sicurezza: accessi»."),
        }.ToFrozenDictionary(StringComparer.Ordinal);
}
