// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Reads what is addressed to the owner in a chat account, read-only, and never touches the database, except that the Telegram
/// reader reads the account again under its session lock and stores a session the library rotated (through
/// <c>TelegramSessionKeeper</c>). A failure is a result, never an
/// exception; only a cancellation by the caller propagates. With <see cref="SourceProcessingMode.NotifyOnly"/> no message text beyond
/// the preview and no context leaves the reader.
/// </summary>
public interface IChatSourceReader
{
    /// <param name="account">The chat account</param>
    /// <param name="credential">Its token</param>
    /// <param name="mode">The account's effective mode</param>
    /// <param name="cursors">The stored cursors (untracked copies; the reader changes them and returns the new set)</param>
    /// <param name="knownExternalIds">External ids already stored for the account in the search window</param>
    /// <param name="aiExcludedExternalIds">External ids of the account's references excluded from AI; such a message never becomes a
    /// context line of another message</param>
    /// <param name="cancellationToken">Cancels the calls</param>
    /// <param name="readState">The stored notes whose read state and answered flag the read also asks for, in the same session and
    /// without changing anything (feature F37; only the Telegram and Slack readers answer, in
    /// <see cref="ChatFetchResult.ReadStates"/>); null asks nothing. A failure to read the states never fails the read</param>
    Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null);

    /// <summary>
    /// Reads one stored chat message again by its conversation and timestamp, with its context (without the messages whose external
    /// id is in <paramref name="aiExcludedExternalIds"/>).
    /// </summary>
    Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken);
}
