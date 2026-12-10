// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.HackerNews;

/// <summary>
/// Reads the direct replies of other people to the owner's own Hacker News stories, comments and polls, read-only and without any
/// credential: one user request, then the owner's recent own items, then their new kids (<see cref="HackerNewsPass"/> decides which
/// and where the cursor moves). Each reply becomes one message with the context reply (<see cref="NotificationMessageMapper"/>); its
/// subject is the title of the owner's story or poll, or the site label for a reply to his comment. Everything else (votes, his own
/// replies, deleted or dead items, replies further down a thread) is noise and leaves no trace. A pass makes at most one user request,
/// <see cref="HackerNewsDefaults.MaxOwnItemFetches"/> own-item requests and <see cref="HackerNewsDefaults.MaxReplyFetchesPerPass"/>
/// reply requests, one after the other. A failure is a result, never an exception: a user the API no longer knows writes
/// <see cref="SourceAccountErrors.HackerNewsUserGone"/>, any other failure <see cref="SourceAccountErrors.HackerNewsUnavailable"/>, and
/// a cancellation (the time limit of the account's pass) <see cref="SourceAccountErrors.HackerNewsTimeLimit"/>, keeping what was read.
/// The reader never asks for a new sign-in. Only <see cref="SourceProcessingMode.Distill"/> hands the text on; a notify-only account
/// gets the preview or nothing. A stored reply is read again by its id and found only while it is still a live reply by someone else
/// under the same parent. Log lines carry the account id and counts only, never a name, an id, a title or a text.
/// </summary>
/// <param name="client">The read-only Hacker News client</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts without content</param>
public sealed class HackerNewsChatReader(HackerNewsApiClient client, IDistillClock clock, ILogger<HackerNewsChatReader> logger)
    : IChatSourceKindReader
{
    public SourceKind Kind => SourceKind.HackerNews;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken,
        IReadOnlyList<ChatReadStateCandidate>? readState = null)
    {
        var pass = new HackerNewsPass(account, mode, cursors, knownExternalIds, clock.UtcNow);
        if (!HackerNewsUserName.IsUserName(account.ExternalUserId))
        {
            logger.LogWarning("Hacker News source account {AccountId} has no valid user name; nothing was read", account.Id);
            return pass.Unchanged(SourceAccountErrors.HackerNewsUnavailable);
        }

        try
        {
            if (!pass.AcceptUser(await client.GetUserAsync(account.Id, account.ExternalUserId, cancellationToken)))
            {
                logger.LogWarning("Reading Hacker News source account {AccountId} stopped at its user: {Result}", account.Id, pass.LastError);
                return pass.Unchanged(pass.LastError);
            }

            foreach (var ownId in pass.OwnItemCandidates())
            {
                if (!pass.AcceptOwnItem(await client.GetItemAsync(account.Id, ownId, cancellationToken)))
                {
                    break;
                }
            }

            if (!pass.WatchComplete)
            {
                return pass.Unchanged(pass.LastError);
            }

            foreach (var candidate in pass.ReplyCandidates())
            {
                if (pass.Full)
                {
                    break;
                }

                if (pass.IsKnown(candidate))
                {
                    pass.MarkHandled(candidate);
                    continue;
                }

                if (!pass.AcceptReply(candidate, await client.GetItemAsync(account.Id, candidate.Id, cancellationToken)))
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pass.StopForTimeLimit();
            logger.LogWarning("Reading Hacker News source account {AccountId} reached its time limit; what was read is kept", account.Id);
        }

        var result = pass.Result((reply, subject) => NotificationMessageMapper.ToMessage(
            reply, MessagePlatform.HackerNews, HackerNewsId.BuildExternalId(reply.Id, reply.ItemId), subject, pass.ReadMode, pass.Boundary));
        if (pass.NameDropped > 0)
        {
            logger.LogWarning(
                "The Hacker News pass of source account {AccountId} dropped {Count} replies whose author name has no valid shape",
                account.Id, pass.NameDropped);
        }

        if (result.SkippedFirstRun > 0)
        {
            logger.LogInformation(
                "The Hacker News pass of source account {AccountId} skipped {Count} messages from before its backlog boundary",
                account.Id, result.SkippedFirstRun);
        }

        return result;
    }

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        if (!HackerNewsUserName.IsUserName(account.ExternalUserId)
            || !HackerNewsId.TryParseExternalId(messageRef.ExternalId, out var replyId, out var parentId))
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        NetworkCallResult<HackerNewsItem> result;
        try
        {
            result = await client.GetItemAsync(account.Id, replyId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        if (result.Kind == NetworkCallKind.Gone)
        {
            return new ChatStoredFetch(ChatStoredStatus.Gone);
        }

        if (result.Kind != NetworkCallKind.Ok || result.Value is not { } item)
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        var now = clock.UtcNow;
        if (HackerNewsItemMapper.ToReply(item, ParentStub(parentId), account.ExternalUserId, now) is not { } reply)
        {
            return new ChatStoredFetch(ChatStoredStatus.Gone);
        }

        return new ChatStoredFetch(
            ChatStoredStatus.Found,
            NotificationMessageMapper.ToMessage(
                reply, MessagePlatform.HackerNews, messageRef.ExternalId, messageRef.Subject,
                NotificationReadModeRule.StoredModeOf(account, messageRef.ExcludedFromAi), ChatBacklog.BoundaryOf(account, now)));
    }

    private static HackerNewsItem ParentStub(string parentId) => new(parentId, null, null, null, null, null, null, [], false, false);
}
