// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Discourse;

/// <summary>
/// Reads what is addressed to the owner on one Discourse forum, read-only: a mention, a quote of his post (shown as a mention), a reply
/// and a private message, one message per post (<see cref="NotificationMessageMapper"/>; the external id is the post id); every other
/// notification is noise and leaves no trace. A pass asks the notification list (<see cref="DiscourseApiClient.ListAsync"/>, at most
/// <see cref="DiscourseDefaults.MaxListPages"/> pages) and then, only when the read mode needs the text, one post per candidate
/// (<see cref="DiscourseApiClient.GetPostAsync"/>); <see cref="DiscoursePass"/> decides which, in what order and where the cursor moves.
/// The forum host is the one stored with the account and is checked before anything is sent; an account whose host is not in its
/// normalised form makes no request. A failure is a result, never an exception: a refused key asks for a new sign-in, a rate limit
/// writes <see cref="SourceAccountErrors.DiscourseRateLimited"/>, any other failure <see cref="SourceAccountErrors.DiscourseUnavailable"/>,
/// and a cancellation (the time limit of the account's pass; the chat pass re-throws the caller's own)
/// <see cref="SourceAccountErrors.DiscourseTimeLimit"/>, keeping what was read. Only <see cref="SourceProcessingMode.Distill"/> hands the
/// text on; a notify-only account gets the preview or nothing. A stored message is read again by its post id with the mode of its
/// reference (<see cref="NotificationReadModeRule.StoredModeOf"/>), its stored subject, context and time. Log lines carry the account
/// id and counts only, never a host, an id, a name, a title or a text.
/// </summary>
/// <param name="client">The read-only Discourse client</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts without content</param>
public sealed class DiscourseChatReader(DiscourseApiClient client, IDistillClock clock, ILogger<DiscourseChatReader> logger) : IChatSourceKindReader
{
    public SourceKind Kind => SourceKind.Discourse;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        var pass = new DiscoursePass(account, mode, cursors, knownExternalIds, clock.UtcNow);
        if (NetworkHostRule.Normalize(account.Host) is not { } host || !string.Equals(host, account.Host, StringComparison.Ordinal))
        {
            logger.LogWarning("Discourse source account {AccountId} has no valid forum host; nothing was read", account.Id);
            return pass.Unchanged(SourceAccountErrors.DiscourseUnavailable);
        }

        try
        {
            for (var page = 0; pass.WantsPage(page); page++)
            {
                if (!pass.AcceptPage(await client.ListAsync(account.Id, host, credential.Secret, page, cancellationToken)))
                {
                    break;
                }
            }

            if (pass.ListUsable && !pass.Stopped)
            {
                await ReadPostsAsync(pass, host, credential.Secret, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pass.StopForTimeLimit();
            logger.LogWarning("Reading Discourse source account {AccountId} reached its time limit; what was read is kept", account.Id);
        }

        LogCounts(account.Id, pass);
        return pass.Result();
    }

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        if (!DiscourseId.IsId(messageRef.ExternalId))
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        NetworkCallResult<DiscoursePost> result;
        try
        {
            result = await client.GetPostAsync(account.Id, account.Host, credential.Secret, messageRef.ExternalId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        switch (result.Kind)
        {
            case NetworkCallKind.Ok when result.Value is { } post:
                var reply = new AddressedNotification(
                    messageRef.ExternalId, messageRef.ExternalId, KindOf(messageRef.ChatContext), post.UserName, post.UserName,
                    TextSanitizer.Clean(post.Raw, DiscourseDefaults.MaxBodyChars, allowLineBreaks: true), messageRef.ReceivedUtc, false, null);
                return new ChatStoredFetch(
                    ChatStoredStatus.Found,
                    NotificationMessageMapper.ToMessage(
                        reply, MessagePlatform.Discourse, messageRef.ExternalId, messageRef.Subject,
                        NotificationReadModeRule.StoredModeOf(account, messageRef.ExcludedFromAi), ChatBacklog.BoundaryOf(account, clock.UtcNow)));
            case NetworkCallKind.Gone:
                return new ChatStoredFetch(ChatStoredStatus.Gone);
            case NetworkCallKind.SignInRequired:
                return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
            case NetworkCallKind.RateLimited:
                return new ChatStoredFetch(ChatStoredStatus.Unavailable);
            default:
                return new ChatStoredFetch(ChatStoredStatus.Failed);
        }
    }

    private static NetworkNotificationKind KindOf(ChatContext? context) => context switch
    {
        ChatContext.DirectMessage => NetworkNotificationKind.DirectMessage,
        ChatContext.Reply => NetworkNotificationKind.Reply,
        _ => NetworkNotificationKind.Mention,
    };

    private async Task ReadPostsAsync(DiscoursePass pass, string host, string key, CancellationToken cancellationToken)
    {
        foreach (var candidate in pass.Candidates())
        {
            if (pass.Full)
            {
                break;
            }

            if (pass.ReadMode == NotificationReadMode.None)
            {
                pass.TakeWithoutText(candidate);
                continue;
            }

            if (!pass.AcceptPost(candidate, await client.GetPostAsync(pass.Account.Id, host, key, candidate.PostId, cancellationToken)))
            {
                break;
            }
        }
    }

    private void LogCounts(Guid accountId, DiscoursePass pass)
    {
        if (pass.Dropped > 0)
        {
            logger.LogWarning(
                "The Discourse pass of source account {AccountId} dropped {Count} malformed notifications", accountId, pass.Dropped);
        }

        if (pass.Skipped > 0)
        {
            logger.LogInformation(
                "The Discourse pass of source account {AccountId} skipped {Count} messages from before its backlog boundary",
                accountId, pass.Skipped);
        }
    }
}
