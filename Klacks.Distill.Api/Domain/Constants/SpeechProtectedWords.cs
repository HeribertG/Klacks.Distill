// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The words a speech correction must leave where they are: the negations of German (with Swiss and spoken forms), English, French
/// and Italian, the stems whose every form negates ("kein", "keinen", "keineswegs" all count as "kein"), the contracted negations
/// ("don't", "n'est") with every apostrophe a recogniser may write, and the signs that belong to a number. Words that are also common
/// non-negating words or names ("mai", "nul") are left out, so correcting them never trips the guard.
/// </summary>
public static class SpeechProtectedWords
{
    public static readonly FrozenSet<string> Negations = new[]
    {
        "nicht", "nich", "nichts", "nix", "nie", "niemals", "nimmer", "nirgends", "nirgendwo", "ohne", "weder", "nein", "nee", "nö",
        "nöd", "nid", "ned",
        "not", "no", "never", "nothing", "none", "nobody", "nowhere", "without", "neither", "nor", "cannot",
        "ne", "pas", "jamais", "rien", "aucun", "aucune", "sans", "non", "ni", "personne", "guère",
        "niente", "nulla", "nessuno", "nessuna", "nessun", "senza", "né", "mica", "nemmeno", "neanche", "neppure",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly string[] NegationStems = ["kein", "niemand"];

    public static readonly char[] Apostrophes = ['\'', '’', 'ʼ', '`'];

    public static readonly char[] NumberSigns = ['-', '+', '−'];

    public const string ContractedNegationSuffix = "n't";

    public const string ContractedNegationPrefix = "n'";
}
