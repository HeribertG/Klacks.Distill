// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What one read of a chat account returned. The string form shows the state only, never the protected secret.
/// </summary>
/// <param name="Messages">The captured messages, oldest first, at most the per-pass cap</param>
/// <param name="Cursors">The complete new cursor set of the account; store it only after the references of the messages were stored</param>
/// <param name="LastError">The account's state for the UI (<c>SourceAccountErrors</c>), null when everything worked</param>
/// <param name="SignInRequired">True when the provider refused the token; then nothing else counts and the cursors must not be stored</param>
/// <param name="SkippedFirstRun">Messages from before the account's backlog boundary dropped on purpose (beyond the backlog budget)</param>
/// <param name="BacklogWalked">True when every step has now walked the account's backlog window once (nothing left unread in it); the
/// backlog may then be closed for good, once the cursors are stored</param>
/// <param name="UsedProtectedSecret">The protected secret the read ended with when the reader read the account's secret itself (it may
/// have been renewed or rotated since the account was handed over); null when the read used the handed account's secret. A conditional
/// "needs a new sign-in" write after the read matches this one</param>
/// <param name="ReadMode">The mode the messages were really read with, when the reader decided it itself (the Telegram reader reads
/// the account again under its session lock and may read more strictly than it was told); null when it read as told. The chat pass
/// decides the AI exclusion of the new references by it</param>
/// <param name="ReadStates">What the source said about the read state and the answered flag of the stored notes the read was asked
/// about (feature F37), or null when nothing was asked or the reader does not ask (every reader but Telegram and Slack)</param>
public sealed record ChatFetchResult(
    IReadOnlyList<SourceMessage> Messages, IReadOnlyList<ChatCursor> Cursors, string? LastError, bool SignInRequired, int SkippedFirstRun,
    bool BacklogWalked = false, string? UsedProtectedSecret = null, SourceProcessingMode? ReadMode = null,
    ChatReadStateCheck? ReadStates = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append(nameof(LastError)).Append(" = ").Append(LastError)
            .Append(", ").Append(nameof(SignInRequired)).Append(" = ").Append(SignInRequired)
            .Append(", ").Append(nameof(SkippedFirstRun)).Append(" = ").Append(SkippedFirstRun)
            .Append(", ").Append(nameof(BacklogWalked)).Append(" = ").Append(BacklogWalked);
        return true;
    }
}
