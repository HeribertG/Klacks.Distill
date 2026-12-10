// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Application.Resources;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Turns the owner's input for a sender block rule into the stored form: the sender in lower case (the address, or with the whole
/// domain chosen the part after the last "@"), the subject phrase cleaned like an untrusted name (one line, no control or format characters, trimmed; blank is none), and finds a rule
/// that already says the same.
/// </summary>
public static class SenderBlockInputRule
{
    /// <returns>The stored sender, or null when the address is not a plausible address</returns>
    public static string? SenderOf(string storedAddress, bool wholeDomain)
    {
        var address = storedAddress.Trim();
        if (address.Length == 0 || address.Any(char.IsWhiteSpace) || SenderBlockMatcher.DomainOf(address) is not { } domain)
        {
            return null;
        }

        return (wholeDomain ? domain : address).ToLowerInvariant();
    }

    /// <returns>The cleaned phrase, or null when it is blank</returns>
    public static string? SubjectPhraseOf(string? raw)
    {
        var phrase = TextSanitizer.CleanName(raw, SenderBlockLimits.MaxSubjectPhraseLength);
        return phrase.Length == 0 ? null : phrase;
    }

    public static bool IsTaken(
        IEnumerable<SenderBlockRule> existing, SenderBlockScope scope, string sender, string? phrase, Guid? exceptId = null) =>
        existing.Any(rule =>
            rule.Id != exceptId
            && rule.Scope == scope
            && string.Equals(rule.Sender, sender, StringComparison.OrdinalIgnoreCase)
            && string.Equals(rule.SubjectPhrase ?? string.Empty, phrase ?? string.Empty, StringComparison.OrdinalIgnoreCase));

    public static SenderBlockRuleSummary SummaryOf(SenderBlockRule rule) =>
        new(rule.Id, rule.Channel, rule.Scope, rule.Sender, rule.SubjectPhrase, rule.HitCount, rule.LastHitUtc, rule.CreatedUtc);
}
