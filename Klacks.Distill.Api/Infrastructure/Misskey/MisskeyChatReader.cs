// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Misskey;

/// <summary>
/// Reads what is addressed to the owner in one Misskey account, read-only: a mention, a reply, a quote of his note (as a mention), a
/// direct note and a 1:1 chat message from someone else, one message per note or chat message
/// (<see cref="NotificationMessageMapper"/>, external id <see cref="MisskeyExternalId"/>, no subject); everything else is noise. A
/// pass asks the notification list (<see cref="MisskeyApiClient.ListAsync"/>, at most <see cref="MisskeyDefaults.MaxListPages"/>
/// pages, never marking anything read) and then the chat history once (<see cref="MisskeyApiClient.ChatHistoryAsync"/>, which
/// changes no read state); <see cref="MisskeyPass"/> decides the pages, which messages leave the pass and where the two cursor rows
/// move. The server host is the one stored with the account and must be exactly its normalised form, and the account must carry a
/// valid own user id; otherwise nothing is sent. A failure is a result, never an exception: a refused token asks for a new sign-in,
/// a rate limit writes <see cref="SourceAccountErrors.MisskeyRateLimited"/>, any other failure of the list
/// <see cref="SourceAccountErrors.MisskeyUnavailable"/>, a cancellation (the time limit of the account's pass; the chat pass
/// re-throws the caller's own) <see cref="SourceAccountErrors.MisskeyTimeLimit"/>, keeping what was read; a failure of the chat
/// history skips only the chat part. Only <see cref="SourceProcessingMode.Distill"/> hands the text on; a notify-only account gets the
/// preview or nothing. A stored message is read again by <c>notes/show</c> or <c>chat/messages/show</c> with the mode, context and
/// time of its reference. Log lines carry the account id and counts only, never a host, an id, a name or a text.
/// </summary>
/// <param name="client">The read-only Misskey client</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts without content</param>
public sealed class MisskeyChatReader(MisskeyApiClient client, IDistillClock clock, ILogger<MisskeyChatReader> logger) : IChatSourceKindReader
{
    public SourceKind Kind => SourceKind.Misskey;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        var now = clock.UtcNow;
        var context = NotificationReadContext.Create(account, mode, cursors, now, MisskeyId.IsId);
        var pass = new MisskeyPass(account, context, cursors, knownExternalIds, now);
        if (!IsReadable(account))
        {
            logger.LogWarning("Misskey source account {AccountId} has no valid server host or own user id; nothing was read", account.Id);
            return pass.Unchanged(SourceAccountErrors.MisskeyUnavailable);
        }

        var ownUserId = account.ExternalUserId!;
        try
        {
            for (var page = 0; pass.WantsPage(page); page++)
            {
                var (sinceId, untilId) = pass.NextPageBounds();
                var result = await client.ListAsync(
                    account.Id, account.Host, credential.Secret, sinceId, untilId, MisskeyDefaults.PageSize, ownUserId, cancellationToken);
                if (!pass.AcceptPage(result))
                {
                    break;
                }
            }

            if (pass.StartChat())
            {
                pass.AcceptChat(await client.ChatHistoryAsync(
                    account.Id, account.Host, credential.Secret, MisskeyDefaults.ChatPartnerLimit, ownUserId, cancellationToken));
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pass.StopForTimeLimit();
            logger.LogWarning("Reading Misskey source account {AccountId} reached its time limit; what was read is kept", account.Id);
        }

        var fetched = pass.Result();
        LogCounts(account.Id, pass);
        return fetched;
    }

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        if (!IsReadable(account) || !MisskeyExternalId.TryParse(messageRef.ExternalId, out var itemKind, out var itemId))
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        NetworkCallResult<AddressedNotification> result;
        try
        {
            result = itemKind == MisskeyItemKind.Note
                ? await client.NoteAsync(account.Id, account.Host, credential.Secret, account.ExternalUserId!, itemId, cancellationToken)
                : await client.ChatMessageAsync(account.Id, account.Host, credential.Secret, account.ExternalUserId!, itemId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        switch (result.Kind)
        {
            case NetworkCallKind.Ok when result.Value is { } item:
                var stored = item with { Kind = KindOf(messageRef.ChatContext), CreatedUtc = messageRef.ReceivedUtc };
                return new ChatStoredFetch(
                    ChatStoredStatus.Found,
                    NotificationMessageMapper.ToMessage(
                        stored, MessagePlatform.Misskey, messageRef.ExternalId, messageRef.Subject,
                        NotificationReadModeRule.StoredModeOf(account, messageRef.ExcludedFromAi), ChatBacklog.BoundaryOf(account, clock.UtcNow)));
            case NetworkCallKind.SignInRequired:
                return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
            case NetworkCallKind.RateLimited:
                return new ChatStoredFetch(ChatStoredStatus.Unavailable);
            default:
                return new ChatStoredFetch(ChatStoredStatus.Failed);
        }
    }

    private static bool IsReadable(SourceAccount account) =>
        MisskeyId.IsId(account.ExternalUserId)
        && NetworkHostRule.Normalize(account.Host) is { } host
        && string.Equals(host, account.Host, StringComparison.Ordinal);

    private static NetworkNotificationKind KindOf(ChatContext? context) => context switch
    {
        ChatContext.DirectMessage => NetworkNotificationKind.DirectMessage,
        ChatContext.Reply => NetworkNotificationKind.Reply,
        _ => NetworkNotificationKind.Mention,
    };

    private void LogCounts(Guid accountId, MisskeyPass pass)
    {
        if (pass.Dropped > 0)
        {
            logger.LogWarning("The Misskey pass of source account {AccountId} dropped {Count} malformed items", accountId, pass.Dropped);
        }

        if (pass.Skipped > 0)
        {
            logger.LogInformation(
                "The Misskey pass of source account {AccountId} skipped {Count} messages from before its backlog boundary",
                accountId, pass.Skipped);
        }

        if (pass.ChatSkipped)
        {
            logger.LogInformation("The Misskey pass of source account {AccountId} could not read the chat history; only it was skipped", accountId);
        }
    }
}
