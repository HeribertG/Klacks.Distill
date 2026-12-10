// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Puts the names of the name list into a recognised text: every mishearing of a rule that applies to the language becomes its term.
/// Conservative on purpose: a mishearing matches only as a whole word or phrase (no letter or digit right before or after it, so
/// "Distelblüte" stays), without regard to letter case, with any run of white space between the words of a phrase. All mishearings
/// are searched in one pass, the longest first, so a replaced name is never searched again and two rules never chain. A text whose
/// search runs longer than <see cref="SpeechGlossaryLimits.MatchTimeoutMilliseconds"/> is returned as it is.
/// </summary>
public static class SpeechGlossaryApplier
{
    private const string WordStart = @"(?<![\p{L}\p{N}])(?:";
    private const string WordEnd = @")(?![\p{L}\p{N}])";
    private const string Alternative = "|";
    private const string AnyWhiteSpace = @"\s+";
    private const char Space = ' ';

    /// <param name="text">The recognised text</param>
    /// <param name="language">The language of the speech (de, en, fr or it)</param>
    /// <param name="rules">The built-in rules and the owner's entries</param>
    public static string Apply(string text, string language, IEnumerable<SpeechGlossaryRule> rules)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return text;
        }

        var replacements = Replacements(language, rules);
        if (replacements.Count == 0)
        {
            return text;
        }

        var pattern = new StringBuilder(WordStart);
        pattern.AppendJoin(Alternative, replacements.Keys.OrderByDescending(key => key.Length).ThenBy(key => key, StringComparer.Ordinal).Select(Escape));
        pattern.Append(WordEnd);
        try
        {
            var regex = new Regex(
                pattern.ToString(),
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
                TimeSpan.FromMilliseconds(SpeechGlossaryLimits.MatchTimeoutMilliseconds));
            return regex.Replace(text, match => replacements.TryGetValue(Normalise(match.Value), out var term) ? term : match.Value);
        }
        catch (RegexMatchTimeoutException)
        {
            return text;
        }
    }

    private static Dictionary<string, string> Replacements(string language, IEnumerable<SpeechGlossaryRule> rules)
    {
        var replacements = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rule in rules.Where(rule => rule.AppliesTo(language) && !string.IsNullOrWhiteSpace(rule.Term)))
        {
            foreach (var mishearing in rule.Mishearings.Select(Normalise).Where(mishearing => mishearing.Length > 0))
            {
                if (!string.Equals(mishearing, rule.Term, StringComparison.OrdinalIgnoreCase))
                {
                    replacements.TryAdd(mishearing, rule.Term);
                }
            }
        }

        return replacements;
    }

    private static string Escape(string phrase) =>
        string.Join(AnyWhiteSpace, phrase.Split(Space).Select(Regex.Escape));

    private static string Normalise(string phrase) =>
        string.Join(Space, phrase.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
}
