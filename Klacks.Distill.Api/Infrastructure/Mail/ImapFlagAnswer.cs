// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using MailKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// One line of the answer to a flags-only fetch: the UID and its system flags, or null when the server sent the UID without flags.
/// <see cref="Of"/> takes the system flags of a fetched summary only; its keywords (such as <c>$Forwarded</c>) are left out.
/// </summary>
/// <param name="Uid">The message UID in the opened folder</param>
/// <param name="Flags">The system flags of the message, or null when the answer carried none</param>
internal sealed record ImapFlagAnswer(long Uid, MessageFlags? Flags)
{
    /// <param name="summary">One line of a fetch of UID and FLAGS</param>
    internal static ImapFlagAnswer Of(IMessageSummary summary) => new(summary.UniqueId.Id, summary.Flags);
}
