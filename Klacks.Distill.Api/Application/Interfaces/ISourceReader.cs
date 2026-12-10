// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

public interface ISourceReader
{
    /// <summary>
    /// Reads the new messages of the account's folder, read-only. With <paramref name="readState"/> it also asks, in the same
    /// session and without changing anything, for the read state of the new messages and of the stored notes listed there; without
    /// it no read state is asked at all. A failure to read the states never fails the read.
    /// </summary>
    Task<SourceFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken, MailReadStateRequest? readState = null);

    /// <summary>
    /// Asks the account's folder, read-only and without reading any message, for the read state and the answered flag of the stored
    /// notes listed in <paramref name="readState"/>, exactly as <see cref="FetchNewAsync"/> asks for them (a checked UID that left the
    /// folder is looked up in the trash by its Message-ID). The answer has the folder's UID validity, no messages and no position; a
    /// failure to read the states gives empty answers. A mailbox that cannot be reached or a refused login throws, as in
    /// <see cref="FetchNewAsync"/>.
    /// </summary>
    Task<SourceFetchResult> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, MailReadStateRequest readState, CancellationToken cancellationToken);

    /// <summary>
    /// Reads one stored message again, read-only, by the UID validity and UID it was stored with. Never matches by UID alone when the
    /// folder's UID validity changed. A mailbox that cannot be reached or a refused login throws, as in <see cref="FetchNewAsync"/>.
    /// </summary>
    Task<StoredMessageFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, long uidValidity, long uid, CancellationToken cancellationToken);
}
