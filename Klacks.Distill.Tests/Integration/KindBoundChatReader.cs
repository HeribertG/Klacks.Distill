// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Binds a test chat reader (a substitute or a fake) to one source kind, so the router can pick it like a production reader.
/// </summary>
/// <param name="kind">The source kind the reader stands for</param>
/// <param name="inner">The reader every call is handed to</param>
internal sealed class KindBoundChatReader(SourceKind kind, IChatSourceReader inner) : IChatSourceKindReader
{
    public SourceKind Kind => kind;

    public Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null) =>
        inner.FetchNewAsync(account, credential, mode, cursors, knownExternalIds, aiExcludedExternalIds, cancellationToken, readState);

    public Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken) =>
        inner.FetchStoredAsync(account, credential, messageRef, aiExcludedExternalIds, cancellationToken);
}
