// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The texts of the security alerts (delivery L10): the exact message of the design, a title for every trigger in every language, the
/// address only in its parsed, canonical form, no foreign text for a hostile stored address or for numbers outside the closed lists,
/// the method on a sign-in only, the lock advice on a lock, and the summary.
/// </summary>
[TestFixture]
public class SecurityAlertTemplatesTests
{
    private static readonly TimeOnly At = new(14, 3);

    [Test]
    public void A_passkey_sign_in_reads_like_the_design()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.SignIn, OwnerAuthMethod.Passkey, DevicePlatform.IPhone, DeviceBrowser.Safari, "203.0.113.7", At));

        text.ShouldBe(
            "Neue Anmeldung bei Distill: Passkey, iPhone Safari, IP 203.0.113.7, 14:03.\n"
            + "Nicht du? In Distill unter «Mein Profil», «Angemeldete Geräte» überall abmelden und das Passwort ändern.");
    }

    [Test]
    public void A_sign_in_with_a_recovery_code_names_the_code()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.SignIn, OwnerAuthMethod.PasswordRecoveryCode, DevicePlatform.Windows, DeviceBrowser.Edge, "198.51.100.4", At), "en");

        text.ShouldStartWith("New sign-in to Distill: password and recovery code, Windows Edge, IP 198.51.100.4, 14:03.");
    }

    [Test]
    public void Every_trigger_has_a_title_in_every_language()
    {
        var triggers = Enum.GetValues<SignInEventKind>()
            .Where(kind => SecurityAlertTriggers.IsAlert(kind, SignInEventOutcome.Succeeded)
                || SecurityAlertTriggers.IsAlert(kind, SignInEventOutcome.Failed))
            .ToList();

        foreach (var language in OwnerNotificationLanguages.All)
        {
            var set = SecurityAlertTemplateTexts.ByLanguage[language];
            triggers.Where(kind => !set.Titles.ContainsKey(kind)).ShouldBeEmpty(language);
            Enum.GetValues<OwnerAuthMethod>().Where(method => !set.Methods.ContainsKey(method)).ShouldBeEmpty(language);
        }
    }

    [Test]
    public void Every_change_but_a_sign_in_has_its_own_advice_in_every_language()
    {
        var changes = SecurityAlertTriggers.AlertWhenSucceeded.Where(kind => kind != SignInEventKind.SignIn).ToList();

        foreach (var language in OwnerNotificationLanguages.All)
        {
            var set = SecurityAlertTemplateTexts.ByLanguage[language];
            changes.Where(kind => !set.KindAdvice.ContainsKey(kind)).ShouldBeEmpty(language);
            set.KindAdvice.Values.ShouldAllBe(advice => advice != set.Advice, language);
        }
    }

    [Test]
    public void A_new_passkey_asks_to_check_the_passkeys_and_remove_unknown_ones()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.PasskeyAdded, OwnerAuthMethod.Passkey, DevicePlatform.IPhone, DeviceBrowser.Safari, "203.0.113.7", At), "en");

        text.Split('\n')[1].ShouldBe(
            "Not you? Check the list in \"My Profile\", \"Passkeys\" and remove unknown passkeys; then change the password and sign out everywhere.");
    }

    [TestCase("203.0.113.7\nhttps://evil.example click", "")]
    [TestCase("<b>hi</b>", "")]
    [TestCase("fe80::1%4", "IP fe80::1, ")]
    [TestCase("::ffff:203.0.113.7", "IP 203.0.113.7, ")]
    [TestCase("2001:0db8:0000:0000:0000:0000:0000:0001", "IP 2001:db8::1, ")]
    public void The_address_is_printed_only_parsed_and_in_canonical_form(string stored, string expectedPart)
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.PasskeyRemoved, null, DevicePlatform.Linux, DeviceBrowser.Firefox, stored, At));

        text.ShouldStartWith($"Bei Distill wurde ein Passkey entfernt: Linux Firefox, {expectedPart}14:03.");
        text.ShouldNotContain("evil");
        text.ShouldNotContain("<b>");
    }

    [Test]
    public void Every_announced_change_has_a_title_and_the_recovery_way_its_texts_in_every_language()
    {
        foreach (var language in OwnerNotificationLanguages.All)
        {
            var set = SecurityAlertTemplateTexts.ByLanguage[language];
            SecurityAlertTriggers.AlertWhenAnnounced.Where(kind => !set.AnnouncedTitles.ContainsKey(kind)).ShouldBeEmpty(language);
            set.AnnouncedEffective.ShouldContain("{0}", Case.Sensitive, language);
            new[] { set.AnnouncedAdvice, set.RecoveryAdvice }.ShouldAllBe(text => !string.IsNullOrWhiteSpace(text) && text != set.Advice, language);
        }
    }

    [Test]
    public void A_sign_in_with_a_recovery_code_says_how_to_end_that_session()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.SignIn, OwnerAuthMethod.PasswordRecoveryCode, DevicePlatform.Windows, DeviceBrowser.Edge, "198.51.100.4", At), "en");

        text.Split('\n')[1].ShouldBe(
            "Not you? Somebody knows your password and a recovery code. Sign in with a passkey or with your password and an app code: "
            + "that ends this session and cancels its announcements. Then change the password and make new recovery codes.");
    }

    [Test]
    public void An_announced_change_names_when_it_may_be_done()
    {
        var text = Render(
            new SecurityAlertFacts(
                SignInEventKind.PasswordChange, OwnerAuthMethod.Password, DevicePlatform.Windows, DeviceBrowser.Edge, "198.51.100.4", At,
                new DateTime(2026, 12, 8, 14, 3, 0, DateTimeKind.Unspecified)),
            "en");

        text.Split('\n').ShouldBe(
        [
            "A password change was announced at Distill: Windows Edge, IP 198.51.100.4, 14:03.",
            "The session signed in with a recovery code can do it from 2026-12-08 14:03, unless somebody cancels it first.",
            "Not you? Sign in with a passkey or with your password and an app code: that cancels every announcement and signs out the "
            + "recovery sessions. Then change the password and make new recovery codes.",
        ]);
    }

    [Test]
    public void Everything_that_waits_has_a_reminder_in_every_language()
    {
        foreach (var language in OwnerNotificationLanguages.All)
        {
            var set = SecurityAlertTemplateTexts.ByLanguage[language];
            SecurityAlertTriggers.Waiting.Where(kind => !set.AnnouncedTitles.ContainsKey(kind)).ShouldBeEmpty(language);
            set.PasskeyTrustedFrom.ShouldContain("{0}", Case.Sensitive, language);
            new[] { set.ReminderPrefix, set.ReminderAdvice }.ShouldAllBe(text => !string.IsNullOrWhiteSpace(text), language);
            set.CancelLink.ShouldContain("{0}", Case.Sensitive, language);
            set.Titles.ContainsKey(SignInEventKind.PendingChangesCancelled).ShouldBeTrue(language);
            set.KindAdvice.ContainsKey(SignInEventKind.PendingChangesCancelled).ShouldBeTrue(language);
        }
    }

    [Test]
    public void A_reminder_of_a_waiting_passkey_names_when_it_counts_and_how_to_cancel_now()
    {
        var text = Render(
            new SecurityAlertFacts(
                SignInEventKind.PasskeyAdded, null, DevicePlatform.Unknown, DeviceBrowser.Other, null, At,
                new DateTime(2026, 12, 8, 14, 3, 0, DateTimeKind.Unspecified), Reminder: true),
            "en");

        text.Split('\n').ShouldBe(
        [
            "Reminder: A passkey was added at Distill with a recovery code.",
            "It counts as your own passkey from 2026-12-08 14:03, unless somebody cancels it first.",
            "Not you? Cancel it now: sign in with an earlier passkey or with your password and an app code, or open the page \"Cancel "
            + "announced changes\" and enter an app code.",
        ]);
    }

    [Test]
    public void A_reminder_ends_with_the_link_to_the_cancel_page_when_distill_has_an_address()
    {
        var text = OwnerNotificationTemplates.RenderSecurity(
            new SecurityAlertFacts(
                SignInEventKind.PasswordChange, null, DevicePlatform.Unknown, DeviceBrowser.Other, null, At,
                new DateTime(2026, 12, 8, 14, 3, 0, DateTimeKind.Unspecified), Reminder: true),
            "de",
            "https://distill.example.org/").Value;

        text.Split('\n')[^1].ShouldBe(
            "Ohne Anmeldung abbrechen, nur mit einem App-Code (trau diesem Link nur in einer Nachricht deines eigenen Distill-Bots, prüfe die "
            + "Adresse; die Seite fragt nie nach dem Passwort): https://distill.example.org/cancel-changes");
    }

    [Test]
    public void An_announced_change_ends_with_the_link_to_the_cancel_page_in_every_language()
    {
        foreach (var language in OwnerNotificationLanguages.All)
        {
            var text = OwnerNotificationTemplates.RenderSecurity(
                new SecurityAlertFacts(
                    SignInEventKind.TotpDisabled, OwnerAuthMethod.Password, DevicePlatform.Windows, DeviceBrowser.Edge, null, At,
                    new DateTime(2026, 12, 8, 14, 3, 0, DateTimeKind.Unspecified)),
                language,
                "http://127.0.0.1:5080").Value;

            var lines = text.Split('\n');
            lines.Length.ShouldBe(4, language);
            lines[^1].ShouldEndWith(": http://127.0.0.1:5080/cancel-changes", Case.Sensitive, language);
        }
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("https://user@evil.example/")]
    [TestCase("https://distill.example.org/?next=evil")]
    public void Without_a_valid_address_an_announced_change_has_no_link_line(string? linkBaseUrl)
    {
        var text = OwnerNotificationTemplates.RenderSecurity(
            new SecurityAlertFacts(
                SignInEventKind.PasswordChange, OwnerAuthMethod.Password, DevicePlatform.Windows, DeviceBrowser.Edge, null, At,
                new DateTime(2026, 12, 8, 14, 3, 0, DateTimeKind.Unspecified)),
            "en",
            linkBaseUrl).Value;

        text.Split('\n').Length.ShouldBe(3);
        text.ShouldNotContain("cancel-changes");
    }

    [Test]
    public void A_sign_in_alert_never_carries_the_cancel_link()
    {
        var text = OwnerNotificationTemplates.RenderSecurity(
            new SecurityAlertFacts(
                SignInEventKind.SignIn, OwnerAuthMethod.PasswordRecoveryCode, DevicePlatform.Windows, DeviceBrowser.Edge, null, At),
            "en",
            "https://distill.example.org").Value;

        text.ShouldNotContain("cancel-changes");
    }

    [Test]
    public void A_reminder_of_an_announced_change_names_when_it_may_be_done()
    {
        var text = Render(
            new SecurityAlertFacts(
                SignInEventKind.PasswordChange, null, DevicePlatform.Unknown, DeviceBrowser.Other, null, At,
                new DateTime(2026, 12, 8, 14, 3, 0, DateTimeKind.Unspecified), Reminder: true),
            "de");

        text.Split('\n')[0].ShouldBe("Erinnerung: Bei Distill wurde angekündigt, das Passwort zu ändern.");
        text.Split('\n')[1].ShouldContain("2026-12-08 14:03");
    }

    [Test]
    public void Numbers_outside_the_closed_lists_never_reach_the_text()
    {
        var text = Render(new SecurityAlertFacts(
            (SignInEventKind)999, (OwnerAuthMethod)77, (DevicePlatform)55, (DeviceBrowser)66, null, At));

        text.ShouldBe(
            "Sicherheitsereignis bei Distill: 14:03.\n"
            + "Nicht du? In Distill unter «Mein Profil», «Angemeldete Geräte» überall abmelden und das Passwort ändern.");
    }

    [Test]
    public void A_sign_in_from_an_unknown_device_says_so()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.SignIn, OwnerAuthMethod.PasswordTotp, DevicePlatform.Unknown, DeviceBrowser.Other, "203.0.113.7", At));

        text.ShouldStartWith("Neue Anmeldung bei Distill: Passwort und App-Code, unbekanntes Gerät, IP 203.0.113.7, 14:03.");
    }

    [Test]
    public void The_reset_on_the_server_has_no_device_and_no_address()
    {
        var text = Render(new SecurityAlertFacts(SignInEventKind.SignInReset, null, DevicePlatform.Unknown, DeviceBrowser.Other, null, At));

        text.ShouldStartWith("Die Anmeldung von Distill wurde auf dem Server zurückgesetzt: 14:03.");
    }

    [Test]
    public void Only_a_sign_in_and_the_setup_name_the_method()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.TotpEnabled, OwnerAuthMethod.PasswordTotp, DevicePlatform.MacOs, DeviceBrowser.Chrome, null, At));

        text.ShouldStartWith("Bei Distill wurde eine Authenticator-App verbunden: macOS Chrome, 14:03.");
    }

    [Test]
    public void A_lock_has_its_own_advice()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.PasswordPathLocked, OwnerAuthMethod.Password, DevicePlatform.Android, DeviceBrowser.Chrome, "203.0.113.9", At), "it");

        text.ShouldBe(
            "Distill ha bloccato l'accesso con password dopo molti tentativi falliti: Android Chrome, IP 203.0.113.9, 14:03.\n"
            + "Qualcuno sta provando delle password. Dettagli in «Il mio profilo», «Sicurezza: accessi».");
    }

    [Test]
    public void A_lock_of_the_recovery_way_says_that_the_password_is_known()
    {
        var text = Render(new SecurityAlertFacts(
            SignInEventKind.RecoveryPathLocked, OwnerAuthMethod.PasswordRecoveryCode, DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.9", At), "en");

        text.Split('\n')[1].ShouldBe("Somebody knows your password and tried wrong recovery codes. Change your password at once in \"My Profile\".");
    }

    [TestCase("de", "Distill: 7 weitere Sicherheitsereignisse.")]
    [TestCase("en", "Distill: 7 more security events.")]
    [TestCase("fr", "Distill : 7 autres événements de sécurité.")]
    [TestCase("it", "Distill: altri 7 eventi di sicurezza.")]
    [TestCase("xx", "Distill: 7 weitere Sicherheitsereignisse.")]
    public void The_summary_holds_the_count_only(string language, string start)
    {
        OwnerNotificationTemplates.RenderSecuritySummary(7, language).Value.ShouldStartWith(start);
    }

    [Test]
    public void The_facts_print_no_address()
    {
        new SecurityAlertFacts(SignInEventKind.SignIn, null, DevicePlatform.IPhone, DeviceBrowser.Safari, "203.0.113.7", At)
            .ToString().ShouldNotContain("203");
    }

    private static string Render(SecurityAlertFacts facts, string language = OwnerNotificationLanguages.De) =>
        OwnerNotificationTemplates.RenderSecurity(facts, language).Value;
}
