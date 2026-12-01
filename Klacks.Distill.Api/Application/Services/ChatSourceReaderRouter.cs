// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The chat reader the pass sees (decision D12): a Slack account goes to the Slack reader, a Telegram account to the Telegram reader, a
/// Mastodon account to the Mastodon reader, by <see cref="SourceAccountKinds"/>; any other account reaches no reader (the pass never
/// hands one over, so this is a defect and throws). Scoped, because the Telegram reader is.
/// </summary>
/// <param name="slack">Reads Slack accounts</param>
/// <param name="telegram">Reads Telegram accounts</param>
/// <param name="mastodon">Reads Mastodon accounts</param>
public sealed class ChatSourceReaderRouter(IChatSourceReader slack, IChatSourceReader telegram, IChatSourceReader mastodon) : IChatSourceReader
{
    private const string NoReaderMessage = "No chat reader reads this pair of source kind and sign-in kind.";

    public Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken) =>
        ReaderFor(account).FetchNewAsync(account, credential, mode, cursors, knownExternalIds, aiExcludedExternalIds, cancellationToken);

    public Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken) =>
        ReaderFor(account).FetchStoredAsync(account, credential, messageRef, aiExcludedExternalIds, cancellationToken);

    private IChatSourceReader ReaderFor(SourceAccount account) =>
        SourceAccountKinds.IsSlack(account) ? slack
        : SourceAccountKinds.IsTelegram(account) ? telegram
        : SourceAccountKinds.IsMastodon(account) ? mastodon
        : throw new InvalidOperationException(NoReaderMessage);
}
