// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed lines Distill stores in the assistant history for its action cards, in the four interface languages (English when the
/// owner's language is none of them): the line after a proposal, which ends in Distill's own question so that a "yes" can only refer
/// to the card, and the lines after a confirmation by message that ran or did not run.
/// </summary>
public static class AssistantActionTexts
{
    public const string FallbackLanguage = "en";

    public static IReadOnlyDictionary<string, string> Proposed { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["de"] = "Ich habe dir dafür eine Aktion vorgeschlagen; sie steht auf der Karte. Bestätigen?",
        ["en"] = "I proposed an action for this; it is on the card. Confirm?",
        ["fr"] = "Je t'ai proposé une action pour cela ; elle est sur la carte. Confirmer ?",
        ["it"] = "Ti ho proposto un'azione per questo; è sulla scheda. Confermi?",
    };

    public static IReadOnlyDictionary<string, string> Executed { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["de"] = "Die Aktion auf der Karte wurde ausgeführt.",
        ["en"] = "The action on the card was carried out.",
        ["fr"] = "L'action de la carte a été exécutée.",
        ["it"] = "L'azione della scheda è stata eseguita.",
    };

    public static IReadOnlyDictionary<string, string> NotExecuted { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["de"] = "Die Aktion auf der Karte wurde nicht ausgeführt; die Karte zeigt den Grund.",
        ["en"] = "The action on the card was not carried out; the card shows why.",
        ["fr"] = "L'action de la carte n'a pas été exécutée ; la carte en indique la raison.",
        ["it"] = "L'azione della scheda non è stata eseguita; la scheda ne mostra il motivo.",
    };

    public static string In(IReadOnlyDictionary<string, string> texts, string? language) =>
        language is not null && texts.TryGetValue(language, out var text) ? text : texts[FallbackLanguage];
}
