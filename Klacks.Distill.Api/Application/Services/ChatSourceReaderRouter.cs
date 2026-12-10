// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The chat reader the pass sees (decision D12): a chat account (<see cref="SourceAccountKinds.IsChat"/>: a valid pair of a chat kind,
/// not a linked device) goes to the one reader registered for its kind (<see cref="IChatSourceKindReader.Kind"/>); any other account,
/// or a chat account whose kind has no reader, reaches no reader (the pass never hands one over, so this is a defect and throws). Two
/// readers of one kind are refused at construction. Scoped, because the Telegram reader is. The read-state check of stored notes
/// (feature F37) goes to the reader of the account's kind when that reader checks read states (<see cref="IChatReadStateReader"/>:
/// Telegram and Slack); every other account gets empty answers without a call.
/// </summary>
public sealed class ChatSourceReaderRouter : IChatSourceReader, IChatReadStateReader
{
    private const string NoReaderMessage = "No chat reader reads this pair of source kind and sign-in kind.";
    private const string DuplicateKindMessage = "Two chat readers are registered for one source kind.";

    private readonly Dictionary<SourceKind, IChatSourceKindReader> _readers = [];

    /// <param name="readers">The chat readers, one per source kind</param>
    public ChatSourceReaderRouter(IEnumerable<IChatSourceKindReader> readers)
    {
        foreach (var reader in readers)
        {
            if (!_readers.TryAdd(reader.Kind, reader))
            {
                throw new ArgumentException(DuplicateKindMessage, nameof(readers));
            }
        }
    }

    public Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null) =>
        ReaderFor(account).FetchNewAsync(account, credential, mode, cursors, knownExternalIds, aiExcludedExternalIds, cancellationToken, readState);

    public Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken) =>
        ReaderFor(account).FetchStoredAsync(account, credential, messageRef, aiExcludedExternalIds, cancellationToken);

    public Task<ChatReadStateCheck> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, IReadOnlyList<ChatReadStateCandidate> candidates,
        CancellationToken cancellationToken) =>
        SourceAccountKinds.IsChat(account) && _readers.TryGetValue(account.Kind, out var reader) && reader is IChatReadStateReader checker
            ? checker.CheckReadStatesAsync(account, credential, candidates, cancellationToken)
            : Task.FromResult(ChatReadStateCheck.Empty);

    private IChatSourceReader ReaderFor(SourceAccount account) =>
        SourceAccountKinds.IsChat(account) && _readers.TryGetValue(account.Kind, out var reader)
            ? reader
            : throw new InvalidOperationException(NoReaderMessage);
}
