// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Cleans and checks a new or changed entry of the name list. The term and every mishearing are cleaned like an untrusted name (one
/// line, no control or format characters, trimmed); an empty term is refused, an empty or too long mishearing too. Mishearings that
/// repeat each other or the term (letter case ignored) are dropped. A term already in the list under another entry is refused.
/// </summary>
public static class SpeechGlossaryInputRule
{
    /// <param name="input">The entry as sent</param>
    /// <param name="existing">The stored entries</param>
    /// <param name="ownId">The id of the entry being changed; null for a new one</param>
    /// <param name="term">The cleaned term</param>
    /// <param name="mishearings">The cleaned mishearings</param>
    /// <returns>Null when the entry may be stored, otherwise why not</returns>
    public static SpeechGlossaryWriteOutcome? Check(
        SpeechGlossaryEntryInput input,
        IReadOnlyList<SpeechGlossaryEntry> existing,
        Guid? ownId,
        out string term,
        out IReadOnlyList<string> mishearings)
    {
        term = TextSanitizer.CleanName(input.Term, SpeechGlossaryLimits.MaxTermLength);
        mishearings = [];
        if (term.Length == 0)
        {
            return SpeechGlossaryWriteOutcome.TermNotValid;
        }

        var cleaned = new List<string>();
        foreach (var raw in input.Mishearings ?? [])
        {
            var mishearing = TextSanitizer.CleanName(raw, SpeechGlossaryLimits.MaxTermLength + 1);
            if (mishearing.Length == 0 || mishearing.Length > SpeechGlossaryLimits.MaxTermLength)
            {
                return SpeechGlossaryWriteOutcome.MishearingNotValid;
            }

            cleaned.Add(mishearing);
        }

        var cleanedTerm = term;
        if (existing.Any(entry => entry.Id != ownId && string.Equals(entry.Term, cleanedTerm, StringComparison.OrdinalIgnoreCase)))
        {
            return SpeechGlossaryWriteOutcome.TermTaken;
        }

        mishearings = cleaned
            .Where(mishearing => !string.Equals(mishearing, cleanedTerm, StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return null;
    }
}
