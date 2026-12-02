// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Network;

namespace Klacks.Distill.Api.Infrastructure.Mastodon;

/// <summary>
/// Reads what is addressed to the owner in one Mastodon account, read-only: a mention, a reply to him and a direct message, each as one
/// message (<see cref="NotificationMessageMapper"/>); every other notification is noise and leaves no trace. The list is asked with
/// <c>types[]=mention</c>, one request per page of <see cref="MastodonDefaults.PageLimit"/>, at most
/// <see cref="MastodonDefaults.MaxPagesPerPass"/> pages per pass. A page whose answer is too large or nested too deep is asked again
/// with the same cursor and the smaller page sizes of <see cref="MastodonDefaults.TooLargeRetryLimits"/>; if even one notification
/// is too large the pass stops with <see cref="SourceAccountErrors.MastodonItemTooLarge"/> and the cursor stays. A first read (no stored notification id) walks back from the newest
/// with <c>max_id</c> until a page is empty or an item is older than the account's window; a later read asks with <c>min_id</c> of the
/// stored id and goes on with the newest id of a full page. At most <see cref="MastodonDefaults.MaxNewMessagesPerPass"/> messages leave
/// a pass; <see cref="MastodonPass"/> decides which and where the cursor moves. The pass never asks the instance for anything but the
/// notification list and, for a stored message, that one notification; the instance host is the one stored with the account and is
/// checked again by the client on every call, so an account whose host is not in its normalised form makes no request at all. A
/// failure is a result, never an exception: a refused token asks for a new one, a rate limit, a page that reported no calls left, any
/// other failure and a cancellation (the time limit of the account's pass; the pass re-throws the caller's own) stop the read and keep
/// what was read. Only <see cref="SourceProcessingMode.Distill"/> hands the text on; a notify-only account gets the preview or nothing.
/// A message has no context lines and no thread. A stored message is read again by its notification id and found only while the
/// instance still answers that same id with a mention. Log lines carry the account id and counts only, never a host, an id, a name or a text.
/// </summary>
/// <param name="client">The read-only Mastodon client</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">Logs counts without content</param>
public sealed class MastodonChatReader(MastodonApiClient client, IDistillClock clock, ILogger<MastodonChatReader> logger) : IChatSourceKindReader
{
    public SourceKind Kind => SourceKind.Mastodon;

    public async Task<ChatFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, SourceProcessingMode mode, IReadOnlyList<ChatCursor> cursors,
        IReadOnlySet<string> knownExternalIds, IReadOnlySet<string> aiExcludedExternalIds, CancellationToken cancellationToken)
    {
        if (!MastodonId.IsId(account.ExternalUserId))
        {
            logger.LogWarning("Mastodon source account {AccountId} has no valid own account id; nothing was read", account.Id);
            return Unchanged(cursors, SourceAccountErrors.MastodonUnavailable);
        }

        var pass = new MastodonPass(account, credential.Secret, mode, cursors, knownExternalIds, clock.UtcNow);
        try
        {
            await (pass.IsFirstRead ? ReadFirstAsync(pass, cancellationToken) : ReadLaterAsync(pass, cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            pass.StopForTimeLimit();
            logger.LogWarning("Reading Mastodon source account {AccountId} reached its time limit; what was read is kept", account.Id);
        }

        if (pass.SignInRequired)
        {
            return new ChatFetchResult([], cursors, SourceAccountErrors.SignInRequired, true, 0);
        }

        if (pass.Stopped && pass.PagesRead == 0)
        {
            return Unchanged(cursors, pass.LastError);
        }

        var selection = pass.Select();
        var messages = selection.Taken.Select(notification => ToMessage(pass, notification)).ToList();
        if (pass.Dropped > 0)
        {
            logger.LogWarning(
                "The Mastodon pass of source account {AccountId} dropped {Count} malformed notifications", account.Id, pass.Dropped);
        }

        if (selection.Skipped > 0)
        {
            logger.LogInformation(
                "The Mastodon pass of source account {AccountId} skipped {Count} messages from before its backlog boundary",
                account.Id, selection.Skipped);
        }

        return new ChatFetchResult(
            messages, pass.CursorSet(selection), pass.LastError, false, selection.Skipped, pass.BacklogWalked);
    }

    public async Task<ChatStoredFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, MessageRef messageRef, IReadOnlySet<string> aiExcludedExternalIds,
        CancellationToken cancellationToken)
    {
        if (!MastodonId.IsId(account.ExternalUserId) || !MastodonId.TryParseExternalId(messageRef.ExternalId, out var notificationId, out _))
        {
            return new ChatStoredFetch(ChatStoredStatus.Failed);
        }

        NetworkCallResult<AddressedNotification> result;
        try
        {
            result = await client.GetNotificationAsync(
                account.Id, account.Host, credential.Secret, notificationId, account.ExternalUserId, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new ChatStoredFetch(ChatStoredStatus.Unavailable);
        }

        switch (result.Kind)
        {
            case NetworkCallKind.Ok when result.Value is { } notification && string.Equals(notification.Id, notificationId, StringComparison.Ordinal):
                var mode = messageRef.ExcludedFromAi ? SourceProcessingMode.NotifyOnly : NotificationReadModeRule.StricterMode(SourceProcessingMode.Distill, account);
                var readMode = NotificationReadModeRule.ReadModeOf(mode, account);
                var boundary = ChatBacklog.BoundaryOf(account, clock.UtcNow);
                return new ChatStoredFetch(
                    ChatStoredStatus.Found,
                    NotificationMessageMapper.ToMessage(
                        notification, MessagePlatform.Mastodon, messageRef.ExternalId, messageRef.Subject, readMode, boundary));
            case NetworkCallKind.Ok or NetworkCallKind.Gone:
                return new ChatStoredFetch(ChatStoredStatus.Gone);
            case NetworkCallKind.SignInRequired:
                return new ChatStoredFetch(ChatStoredStatus.SignInRequired);
            case NetworkCallKind.RateLimited:
                return new ChatStoredFetch(ChatStoredStatus.Unavailable);
            default:
                return new ChatStoredFetch(ChatStoredStatus.Failed);
        }
    }

    private static ChatFetchResult Unchanged(IReadOnlyList<ChatCursor> cursors, string? error) =>
        new([], cursors, error, false, 0);

    private static SourceMessage ToMessage(MastodonPass pass, AddressedNotification notification) =>
        NotificationMessageMapper.ToMessage(
            notification,
            MessagePlatform.Mastodon,
            MastodonPass.ExternalIdOf(notification),
            notification.Kind == NetworkNotificationKind.DirectMessage ? string.Empty : pass.Account.Host,
            pass.ReadMode,
            pass.Boundary);

    private async Task ReadFirstAsync(MastodonPass pass, CancellationToken cancellationToken)
    {
        string? maxId = null;
        for (var index = 0; index < MastodonDefaults.MaxPagesPerPass; index++)
        {
            var result = await ListAsync(pass, null, maxId, cancellationToken);
            if (!pass.Accept(result))
            {
                return;
            }

            var page = result.Value!;
            if (page.RawCount == 0 || page.Items.Any(item => item.CreatedUtc < pass.WindowStart))
            {
                pass.WalkEnded = true;
                return;
            }

            if (pass.Stopped || page.OldestId is null)
            {
                return;
            }

            maxId = page.OldestId;
        }
    }

    private async Task ReadLaterAsync(MastodonPass pass, CancellationToken cancellationToken)
    {
        var minId = pass.StoredId!;
        for (var index = 0; index < MastodonDefaults.MaxPagesPerPass; index++)
        {
            var result = await ListAsync(pass, minId, null, cancellationToken);
            if (!pass.Accept(result))
            {
                return;
            }

            var page = result.Value!;
            if (pass.Stopped
                || page.RawCount < MastodonDefaults.PageLimit
                || page.NewestId is null
                || NotificationCursorRule.CompareIds(page.NewestId, minId) <= 0)
            {
                return;
            }

            minId = page.NewestId;
        }
    }

    private async Task<NetworkCallResult<MastodonNotificationPage>> ListAsync(
        MastodonPass pass, string? minId, string? maxId, CancellationToken cancellationToken)
    {
        var result = await AskAsync(pass, minId, maxId, MastodonDefaults.PageLimit, cancellationToken);
        foreach (var limit in MastodonDefaults.TooLargeRetryLimits)
        {
            if (result.Kind != NetworkCallKind.TooLarge)
            {
                break;
            }

            result = await AskAsync(pass, minId, maxId, limit, cancellationToken);
        }

        return result;
    }

    private Task<NetworkCallResult<MastodonNotificationPage>> AskAsync(
        MastodonPass pass, string? minId, string? maxId, int limit, CancellationToken cancellationToken) =>
        client.ListMentionsAsync(
            pass.Account.Id, pass.Account.Host, pass.Token, minId, maxId, pass.Account.ExternalUserId!, limit, cancellationToken);
}
