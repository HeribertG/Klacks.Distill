// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The negation words of German, English, French and Italian whose count a speech correction must keep, and the contracted endings
/// and beginnings that also negate ("don't", "n'est"). The class is counted, not the single word, so a grammar fix such as
/// "keinen" to "keine" keeps the count.
/// </summary>
public static class SpeechProtectedWords
{
    public static readonly FrozenSet<string> Negations = new[]
    {
        "nicht", "nichts", "kein", "keine", "keinen", "keinem", "keiner", "keines", "nie", "niemals", "niemand", "niemanden",
        "niemandem", "nirgends", "nirgendwo", "ohne", "weder", "nein", "nee",
        "not", "no", "never", "nothing", "none", "nobody", "nowhere", "without", "neither", "nor", "cannot",
        "ne", "pas", "jamais", "rien", "aucun", "aucune", "sans", "non", "ni", "nulle", "nul",
        "mai", "niente", "nulla", "nessuno", "nessuna", "nessun", "senza", "né",
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static readonly string[] NegatingSuffixes = ["n't", "n’t"];

    public static readonly string[] NegatingPrefixes = ["n'", "n’"];
}
