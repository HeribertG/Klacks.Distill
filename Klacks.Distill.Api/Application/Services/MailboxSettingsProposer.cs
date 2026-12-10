// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Proposes how to connect a mailbox from its address, without any network access of its own: Microsoft consumer domains lead to the
/// Microsoft sign-in, the built-in provider table gives known servers, any other domain gets the guess <c>imap.&lt;domain&gt;</c>
/// on port 993 with TLS, which <see cref="FromExchangers"/> replaces when the domain's mail exchangers (looked up by the caller) name a
/// known provider. The address is untrusted: it must hold exactly one separator, no white space and no control or format
/// character, and its domain (international names converted to ASCII) must be a plain host name with a top-level label that holds a
/// letter. A proposal never holds anything but a host name built from that validated domain.
/// </summary>
internal static partial class MailboxSettingsProposer
{
    internal static MailboxProposal? Propose(string address, bool microsoftSignInConfigured)
    {
        if (ToAsciiDomain(address) is not { } domain)
        {
            return null;
        }

        if (MicrosoftConsumerDomain().IsMatch(domain))
        {
            return new MailboxProposal(address, domain, MailboxProposalKind.Microsoft, MailboxProposalSource.KnownProvider,
                MailboxProposalDefaults.MicrosoftProviderName, null, null, null, address, false, microsoftSignInConfigured);
        }

        var known = KnownMailProviders.All.FirstOrDefault(provider => provider.Domains.Contains(domain, StringComparer.Ordinal));
        if (known is not null)
        {
            return new MailboxProposal(address, domain, MailboxProposalKind.Imap, MailboxProposalSource.KnownProvider, known.Name,
                known.ImapHost, known.ImapPort, true, address, known.AppPasswordLikely, microsoftSignInConfigured);
        }

        var derivedHost = MailboxProposalDefaults.DerivedHostPrefix + domain;
        if (!DomainPattern().IsMatch(derivedHost))
        {
            return null;
        }

        return new MailboxProposal(address, domain, MailboxProposalKind.Imap, MailboxProposalSource.Derived, null,
            derivedHost, MailboxProposalDefaults.ImapTlsPort, true, address, false, microsoftSignInConfigured);
    }

    /// <summary>
    /// Replaces the guess of a derived proposal by the provider its domain's mail exchangers name, when one of them is in
    /// <see cref="KnownMailExchangers"/>; otherwise the derived proposal stays as it is. The exchanger names come from DNS and are
    /// untrusted: each is compared in lower case without a trailing dot, exactly or by an ending that starts at a label boundary, and
    /// nothing of it ever reaches the proposal; only the fixed server of the table does.
    /// </summary>
    /// <param name="derived">The proposal of <see cref="Propose"/> with the source Derived</param>
    /// <param name="exchangers">The mail exchanger host names of the domain, most preferred first</param>
    internal static MailboxProposal FromExchangers(MailboxProposal derived, IReadOnlyList<string> exchangers)
    {
        foreach (var exchanger in exchangers)
        {
            var name = exchanger.Trim().TrimEnd(MailboxProposalDefaults.DomainLabelSeparator).ToLowerInvariant();
            var known = KnownMailExchangers.All.FirstOrDefault(provider =>
                provider.ExchangerHosts.Contains(name, StringComparer.Ordinal)
                || provider.ExchangerSuffixes.Any(suffix => name.Length > suffix.Length && name.EndsWith(suffix, StringComparison.Ordinal)));
            if (known is null)
            {
                continue;
            }

            var imap = known.Kind == MailboxProposalKind.Imap;
            return derived with
            {
                Kind = known.Kind,
                Source = MailboxProposalSource.MailExchanger,
                ProviderName = known.Name,
                Host = imap ? known.ImapHost : null,
                Port = imap ? MailboxProposalDefaults.ImapTlsPort : null,
                UseSsl = imap ? true : null,
                AppPasswordLikely = known.AppPasswordLikely,
            };
        }

        return derived;
    }

    private static string? ToAsciiDomain(string address)
    {
        if (string.IsNullOrEmpty(address) || address.Length > FieldLimits.NameLength || ForbiddenCharacter().IsMatch(address))
        {
            return null;
        }

        var separator = address.IndexOf(MailboxProposalDefaults.AddressSeparator);
        if (separator <= 0 || separator != address.LastIndexOf(MailboxProposalDefaults.AddressSeparator) || separator == address.Length - 1)
        {
            return null;
        }

        var written = address[(separator + 1)..];
        if (written.EndsWith(MailboxProposalDefaults.DomainLabelSeparator))
        {
            written = written[..^1];
        }

        string domain;
        try
        {
            domain = new IdnMapping { UseStd3AsciiRules = true }.GetAscii(written).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (!DomainPattern().IsMatch(domain))
        {
            return null;
        }

        var topLevelLabel = domain[(domain.LastIndexOf(MailboxProposalDefaults.DomainLabelSeparator) + 1)..];
        return topLevelLabel.Any(char.IsAsciiLetter) ? domain : null;
    }

    [GeneratedRegex(MailboxProposalDefaults.DomainPattern, RegexOptions.CultureInvariant)]
    private static partial Regex DomainPattern();

    [GeneratedRegex(MailboxProposalDefaults.MicrosoftConsumerDomainPattern, RegexOptions.CultureInvariant)]
    private static partial Regex MicrosoftConsumerDomain();

    [GeneratedRegex(MailboxProposalDefaults.ForbiddenCharacterPattern, RegexOptions.CultureInvariant)]
    private static partial Regex ForbiddenCharacter();
}
