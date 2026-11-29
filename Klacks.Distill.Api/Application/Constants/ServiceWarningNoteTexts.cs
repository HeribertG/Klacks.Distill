// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The fixed texts of the warning note of a forged service mail (design S4 to S6), placeholder <c>{0}</c> the service's display name.
/// German is the owner's wording unchanged; French addresses the reader with "vous", Italian with "tu" (as the other note texts).
/// Stored with the note at capture in the note language.
/// </summary>
public static class ServiceWarningNoteTexts
{
    public const string TopicGerman = "Betrugsversuch: Jemand gibt sich als {0} aus.";
    public const string AdviceGerman = "Klick auf keinen Link. Gib nirgends ein Passwort ein. Wenn du unsicher bist, öffne {0} selbst im Browser.";
    public const string ReasonGerman = "Dein Mailanbieter hat geprüft: Diese Mail kommt nicht von {0}, obwohl sie so tut.";

    public const string TopicEnglish = "Fraud attempt: someone is pretending to be {0}.";
    public const string AdviceEnglish = "Don't click any link. Don't enter a password anywhere. If you're unsure, open {0} yourself in your browser.";
    public const string ReasonEnglish = "Your mail provider checked it: this mail does not come from {0}, although it claims to.";

    public const string TopicFrench = "Tentative de fraude : quelqu'un se fait passer pour {0}.";
    public const string AdviceFrench = "Ne cliquez sur aucun lien. Ne saisissez votre mot de passe nulle part. En cas de doute, ouvrez vous-même {0} dans votre navigateur.";
    public const string ReasonFrench = "Votre fournisseur de messagerie l'a vérifié : ce message ne vient pas de {0}, bien qu'il le prétende.";

    public const string TopicItalian = "Tentativo di truffa: qualcuno si spaccia per {0}.";
    public const string AdviceItalian = "Non cliccare su nessun link. Non inserire la password da nessuna parte. Se hai dubbi, apri tu stesso {0} nel browser.";
    public const string ReasonItalian = "Il tuo provider di posta ha verificato: questa mail non viene da {0}, anche se vuole farlo credere.";
}
