// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides whether a stored account already reads a given mailbox: same mail server and same user name, each compared without case and
/// surrounding spaces. Any kind of account counts, a password account and a Microsoft account alike.
/// </summary>
public static class SourceAccountMailbox
{
    public static bool IsMicrosoftMailbox(SourceAccount account, string mailboxAddress) =>
        IsMailbox(account, MicrosoftMailboxDefaults.ImapHost, mailboxAddress);

    public static bool IsMailbox(SourceAccount account, string host, string userName) =>
        IsSameHost(account.Host, host)
        && string.Equals(account.UserName.Trim(), userName.Trim(), StringComparison.OrdinalIgnoreCase);

    public static bool IsSameHost(string host, string otherHost) =>
        string.Equals(host.Trim().TrimEnd('.'), otherHost.Trim().TrimEnd('.'), StringComparison.OrdinalIgnoreCase);
}
