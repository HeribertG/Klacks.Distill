// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// Decides whether a message is held back by a sender block rule. The sender is compared without regard to letter case: an address
/// rule with the whole address, a domain rule with the part after the last "@" (that domain only, not its sub-domains). A rule with a
/// subject phrase holds back only a message whose subject contains it (letter case ignored, format characters such as a zero-width
/// space removed from the subject first, as they are from the phrase). A message whose service verdict is
/// <see cref="ServiceAuthenticity.Failed"/> is never held back: its From line is forged, and the owner must see the warning note.
/// </summary>
public static class SenderBlockMatcher
{
    /// <returns>The first rule that holds the message back, or null</returns>
    public static SenderBlockRule? FirstMatch(
        IReadOnlyList<SenderBlockRule> rules, SenderBlockChannel channel, string senderAddress, string subject,
        ServiceAuthenticity authenticity)
    {
        if (authenticity == ServiceAuthenticity.Failed || rules.Count == 0)
        {
            return null;
        }

        var address = senderAddress.Trim();
        if (DomainOf(address) is not { } domain)
        {
            return null;
        }

        return rules.FirstOrDefault(rule =>
            rule.Channel == channel
            && SenderMatches(rule, address, domain)
            && SubjectMatches(rule.SubjectPhrase, subject));
    }

    /// <returns>The part after the last "@" of a plausible address, or null when there is none</returns>
    public static bool IsKnownServiceDomain(string address) =>
        DomainOf(address.Trim()) is { } domain && ServiceDomainRule.Claimed([MailDomain.Normalize(domain)]) is not null;

    public static string? DomainOf(string address)
    {
        var at = address.LastIndexOf(SenderBlockLimits.AddressSeparator);
        if (at <= 0 || at == address.Length - 1)
        {
            return null;
        }

        return address[(at + 1)..];
    }

    private static bool SenderMatches(SenderBlockRule rule, string address, string domain) => rule.Scope switch
    {
        SenderBlockScope.Address => string.Equals(rule.Sender, address, StringComparison.OrdinalIgnoreCase),
        SenderBlockScope.Domain => string.Equals(rule.Sender, domain, StringComparison.OrdinalIgnoreCase),
        _ => false,
    };

    private static bool SubjectMatches(string? phrase, string subject) =>
        string.IsNullOrEmpty(phrase)
        || TextSanitizer.RemoveFormatCharacters(subject).Contains(phrase, StringComparison.OrdinalIgnoreCase);
}
