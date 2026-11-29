// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Picks the warning texts by the primary subtag of the note language (<c>de</c>, <c>fr</c>, <c>it</c>, any case), English for every
/// other value, as <see cref="ChatNoteTextSelector"/> does for the notify-only texts.
/// </summary>
internal static class ServiceWarningTextSelector
{
    private static readonly ServiceWarningTexts German =
        new(ServiceWarningNoteTexts.TopicGerman, ServiceWarningNoteTexts.AdviceGerman, ServiceWarningNoteTexts.ReasonGerman);

    private static readonly ServiceWarningTexts English =
        new(ServiceWarningNoteTexts.TopicEnglish, ServiceWarningNoteTexts.AdviceEnglish, ServiceWarningNoteTexts.ReasonEnglish);

    private static readonly ServiceWarningTexts French =
        new(ServiceWarningNoteTexts.TopicFrench, ServiceWarningNoteTexts.AdviceFrench, ServiceWarningNoteTexts.ReasonFrench);

    private static readonly ServiceWarningTexts Italian =
        new(ServiceWarningNoteTexts.TopicItalian, ServiceWarningNoteTexts.AdviceItalian, ServiceWarningNoteTexts.ReasonItalian);

    internal static ServiceWarningTexts For(string? noteLanguage) =>
        (noteLanguage ?? string.Empty).Split(NotifyOnlyDefaults.LanguageSubtagSeparator)[0].ToLowerInvariant() switch
        {
            NotifyOnlyDefaults.GermanLanguage => German,
            NotifyOnlyDefaults.FrenchLanguage => French,
            NotifyOnlyDefaults.ItalianLanguage => Italian,
            _ => English,
        };
}
