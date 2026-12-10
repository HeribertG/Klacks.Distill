// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Stands in for a chat source: returns the configured messages every pass (like a source that delivers a message again), one
/// conversation cursor on a first pass (or the configured next cursor set), the configured last error, the protected secret a reader
/// that reads the secret itself would report, and the stored messages for a re-read; records what it was asked. <see cref="DuringFetch"/> runs inside the read, so a test can remove or disable the account
/// while it is being read.
/// </summary>
internal sealed class FakeChatSourceReader : IChatSourceReader
{
    internal const string FakeConversation = "D0FAKE01";
    internal const string FakeCursorTs = "1795766000.000001";

    internal Dictionary<Guid, List<SourceMessage>> MessagesByAccount { get; } = [];

    internal Dictionary<string, SourceMessage> StoredMessages { get; } = new(StringComparer.Ordinal);

    internal Dictionary<string, ChatStoredStatus> StoredStatuses { get; } = new(StringComparer.Ordinal);

    internal HashSet<Guid> FailingAccounts { get; } = [];

    internal HashSet<Guid> SignInRequiredAccounts { get; } = [];

    internal Dictionary<Guid, string> LastErrors { get; } = [];

    internal Dictionary<Guid, string> UsedProtectedSecrets { get; } = [];

    internal Dictionary<Guid, string> NextCursorTs { get; } = [];

    internal List<Guid> ReadAccountIds { get; } = [];

    internal List<SourceProcessingMode> Modes { get; } = [];

    internal List<IReadOnlySet<string>> KnownIds { get; } = [];

    internal List<IReadOnlySet<string>> AiExcludedIds { get; } = [];

    internal List<Guid>? ReadOrder { get; set; }

    internal List<string> StoredFetches { get; } = [];

    internal string FailureMessage { get; set; } = "slack is down";

    internal Func<Guid, Task>? DuringFetch { get; set; }

    internal List<IReadOnlyList<ChatReadStateCandidate>?> ReadStateRequests { get; } = [];

    internal Dictionary<Guid, ChatReadStateCheck> ReadStatesByAccount { get; } = [];

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        if (DuringFetch is { } duringFetch)
        {
            await duringFetch(account.Id);
        }

        ReadStateRequests.Add(readState);
        var fetch = Fetch(account, mode, cursors, knownExternalIds, aiExcludedExternalIds);
        return readState is not null && ReadStatesByAccount.TryGetValue(account.Id, out var states) ? fetch with { ReadStates = states } : fetch;
    }

    private ChatFetchResult Fetch(
        SourceAccount account, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors, IReadOnlySet<string> knownExternalIds,
        IReadOnlySet<string> aiExcludedExternalIds)
    {
        ReadAccountIds.Add(account.Id);
        ReadOrder?.Add(account.Id);
        AiExcludedIds.Add(aiExcludedExternalIds);
        Modes.Add(mode);
        KnownIds.Add(knownExternalIds);
        if (FailingAccounts.Contains(account.Id))
        {
            throw new IOException(FailureMessage);
        }

        if (SignInRequiredAccounts.Contains(account.Id))
        {
            return new ChatFetchResult(
                [], cursors, SourceAccountErrors.SignInRequired, true, 0, UsedProtectedSecret: UsedProtectedSecrets.GetValueOrDefault(account.Id));
        }

        var nextTs = NextCursorTs.GetValueOrDefault(account.Id) ?? FakeCursorTs;
        IReadOnlyList<ChatCursor> next = cursors.Count > 0
            ? cursors.Select(cursor => Moved(cursor, nextTs)).ToList()
            :
            [
                new ChatCursor
                {
                    Id = Guid.NewGuid(), SourceAccountId = account.Id, CursorKind = ChatCursorKind.Conversation,
                    ConversationId = FakeConversation, ConversationLabel = "Anna", LastTs = nextTs,
                },
            ];
        return new ChatFetchResult(
            MessagesByAccount.GetValueOrDefault(account.Id) ?? [], next, LastErrors.GetValueOrDefault(account.Id), false, 0);
    }

    public Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        StoredFetches.Add(messageRef.ExternalId);
        if (StoredStatuses.TryGetValue(messageRef.ExternalId, out var status))
        {
            return Task.FromResult(new ChatStoredFetch(status));
        }

        return Task.FromResult(StoredMessages.TryGetValue(messageRef.ExternalId, out var message)
            ? new ChatStoredFetch(ChatStoredStatus.Found, message)
            : new ChatStoredFetch(ChatStoredStatus.Gone));
    }

    private static ChatCursor Moved(ChatCursor cursor, string ts)
    {
        cursor.LastTs = ts;
        return cursor;
    }
}
