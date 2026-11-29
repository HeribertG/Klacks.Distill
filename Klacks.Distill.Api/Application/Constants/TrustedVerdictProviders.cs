// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Constants;

/// <summary>
/// The reviewed provider rows (design D2/D3), keyed by the account's IMAP host and, where a row names them, the account's address
/// domains. **Empty in stage A** (design Amendment A): a row is
/// added only after a supervised, read-only look at real headers of that provider with the owner (checks C1 Outlook/Hotmail, C2
/// Gmail) and a security review. Without a row every mail of that provider is unverifiable: an ordinary note.
/// </summary>
public static class TrustedVerdictProviders
{
    public static IReadOnlyList<TrustedVerdictProvider> All { get; } = [];

    private const char AddressSeparator = '@';

    /// <param name="rows">The rows to search (the shipped <see cref="All"/>, or a test's own)</param>
    /// <param name="imapHost">The account's IMAP host</param>
    /// <param name="mailboxAddress">The account's login name (for a mailbox its address); its domain must be one of a row's
    /// <see cref="TrustedVerdictProvider.AccountDomains"/> when the row names any</param>
    public static TrustedVerdictProvider? Find(IReadOnlyList<TrustedVerdictProvider> rows, string? imapHost, string? mailboxAddress = null)
    {
        var host = imapHost?.Trim();
        if (string.IsNullOrEmpty(host))
        {
            return null;
        }

        var accountDomain = mailboxAddress is { } address && address.LastIndexOf(AddressSeparator) is var at and >= 0
            ? MailDomain.Normalize(address[(at + 1)..])
            : null;
        return rows.FirstOrDefault(row => string.Equals(row.ImapHost, host, StringComparison.OrdinalIgnoreCase)
            && (row.AccountDomains is null || (accountDomain is not null && row.AccountDomains.Contains(accountDomain, StringComparer.Ordinal))));
    }
}
