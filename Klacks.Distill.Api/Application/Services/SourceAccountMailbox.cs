// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// Decides whether a stored account already reads a given Microsoft mailbox: same mail server (the fixed Microsoft host) and same user
/// name, compared without case and surrounding spaces. Any kind of account counts, a password account included.
/// </summary>
public static class SourceAccountMailbox
{
    public static bool IsMicrosoftMailbox(SourceAccount account, string mailboxAddress) =>
        string.Equals(account.Host.Trim(), MicrosoftMailboxDefaults.ImapHost, StringComparison.OrdinalIgnoreCase)
        && string.Equals(account.UserName.Trim(), mailboxAddress.Trim(), StringComparison.OrdinalIgnoreCase);
}
