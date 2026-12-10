// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One mail provider recognised from the mail exchanger (MX) records of a domain: the exchanger hosts the provider documents for its
/// customers' own domains, and what Distill proposes for such a mailbox.
/// </summary>
/// <param name="Name">Name shown to the user</param>
/// <param name="ExchangerHosts">Exact exchanger host names, lower case ASCII without a trailing dot</param>
/// <param name="ExchangerSuffixes">Exchanger host name endings that start at a label boundary (each begins with a dot)</param>
/// <param name="Kind">IMAP with a password, the Microsoft sign-in, or a provider Distill cannot read</param>
/// <param name="ImapHost">IMAP server with implicit TLS; null unless <paramref name="Kind"/> is IMAP</param>
/// <param name="AppPasswordLikely">True when the provider wants a separate password for mail programs instead of the normal one</param>
public sealed record KnownMailExchanger(
    string Name,
    IReadOnlyList<string> ExchangerHosts,
    IReadOnlyList<string> ExchangerSuffixes,
    MailboxProposalKind Kind,
    string? ImapHost,
    bool AppPasswordLikely);
