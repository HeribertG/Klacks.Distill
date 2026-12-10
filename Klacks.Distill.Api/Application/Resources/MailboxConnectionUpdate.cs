// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The tested connection settings of a password mailbox, ready to be stored. The string form leaves both encrypted passwords out.
/// </summary>
/// <param name="AccountId">The password mailbox to change</param>
/// <param name="Host">Mail server</param>
/// <param name="Port">Mail server port</param>
/// <param name="UseSsl">Whether the connection is encrypted from the start</param>
/// <param name="UserName">Login name</param>
/// <param name="NewProtectedSecret">The encrypted new password, or null to keep the stored one</param>
/// <param name="TestedProtectedSecret">The encrypted stored password the test used, or null when a new password was tested; the write
/// happens only while the stored password is still this one, so settings are never stored next to a password they were not tested with</param>
/// <param name="ResetPosition">True when server or user name changed: the reader then starts the mailbox fresh instead of resuming from
/// the old mailbox's position (many servers reuse the same UIDVALIDITY)</param>
public sealed record MailboxConnectionUpdate(
    Guid AccountId,
    string Host,
    int Port,
    bool UseSsl,
    string UserName,
    string? NewProtectedSecret,
    string? TestedProtectedSecret,
    bool ResetPosition)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(AccountId)).Append(" = ").Append(AccountId)
            .Append(", ").Append(nameof(Host)).Append(" = ").Append(Host)
            .Append(", ").Append(nameof(Port)).Append(" = ").Append(Port)
            .Append(", ").Append(nameof(UseSsl)).Append(" = ").Append(UseSsl)
            .Append(", ").Append(nameof(ResetPosition)).Append(" = ").Append(ResetPosition);
        return true;
    }
}
