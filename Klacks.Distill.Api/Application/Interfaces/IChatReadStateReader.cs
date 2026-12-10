// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Asks a Telegram or Slack account, read-only and without reading new messages, for the read state and the answered flag of the
/// listed stored notes (feature F37, the recheck on the owner's return), by the same rules as a pass asks
/// (<see cref="IChatSourceReader.FetchNewAsync"/> with a read-state request). Never writes to the source and never marks anything
/// read. A failure is a result (empty answers, or <see cref="ChatReadStateCheck.SignInRequired"/> for a refused secret); a cancellation
/// may also end as empty answers (the Telegram reader stops quietly, as its re-read does). An account of any other kind gets empty
/// answers.
/// </summary>
public interface IChatReadStateReader
{
    /// <param name="account">The chat account</param>
    /// <param name="credential">Its token (the Telegram reader reads its stored session itself, under its session lock)</param>
    /// <param name="candidates">The notes to ask about</param>
    /// <param name="cancellationToken">Cancels the calls</param>
    Task<ChatReadStateCheck> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, IReadOnlyList<ChatReadStateCandidate> candidates,
        CancellationToken cancellationToken);
}
