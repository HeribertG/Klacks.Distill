// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed texts of the notification messages in the four languages (Swiss German with "du" and no sharp s, English, French,
/// Italian). <c>{0}</c> is a count or the link. No other text can reach a message.
/// </summary>
public static class OwnerNotificationTemplateTexts
{
    public static readonly IReadOnlyDictionary<string, OwnerNotificationTemplateSet> ByLanguage =
        new Dictionary<string, OwnerNotificationTemplateSet>
        {
            [OwnerNotificationLanguages.De] = new(
                Header: "Distill: Es gibt etwas zu tun.",
                DeadlineSoon: "Notizen mit Frist heute oder morgen: {0}",
                SignInLost: "Konten, die eine neue Anmeldung brauchen: {0}",
                FetchFailing: "Abrufe, die seit Stunden scheitern: {0}",
                BudgetUsedUp: "Das heutige KI-Budget ist aufgebraucht.",
                OpenLink: "Öffnen: {0}",
                NoLink: "Details findest du in Distill.",
                Test: "Distill: Testnachricht. Deine Benachrichtigungen kommen hier an."),
            [OwnerNotificationLanguages.En] = new(
                Header: "Distill: something needs your attention.",
                DeadlineSoon: "Notes with a deadline today or tomorrow: {0}",
                SignInLost: "Accounts that need a new sign-in: {0}",
                FetchFailing: "Fetches failing for hours: {0}",
                BudgetUsedUp: "Today's AI budget is used up.",
                OpenLink: "Open: {0}",
                NoLink: "Details are in Distill.",
                Test: "Distill: test message. Your notifications arrive here."),
            [OwnerNotificationLanguages.Fr] = new(
                Header: "Distill : quelque chose demande votre attention.",
                DeadlineSoon: "Notes avec une échéance aujourd'hui ou demain : {0}",
                SignInLost: "Comptes qui demandent une nouvelle connexion : {0}",
                FetchFailing: "Relèves en échec depuis des heures : {0}",
                BudgetUsedUp: "Le budget IA du jour est épuisé.",
                OpenLink: "Ouvrir : {0}",
                NoLink: "Les détails sont dans Distill.",
                Test: "Distill : message de test. Vos notifications arrivent ici."),
            [OwnerNotificationLanguages.It] = new(
                Header: "Distill: c'è qualcosa che richiede la tua attenzione.",
                DeadlineSoon: "Note con scadenza oggi o domani: {0}",
                SignInLost: "Account che richiedono un nuovo accesso: {0}",
                FetchFailing: "Recuperi che falliscono da ore: {0}",
                BudgetUsedUp: "Il budget IA di oggi è esaurito.",
                OpenLink: "Apri: {0}",
                NoLink: "I dettagli sono in Distill.",
                Test: "Distill: messaggio di prova. Le tue notifiche arrivano qui."),
        }.ToFrozenDictionary(StringComparer.Ordinal);
}
