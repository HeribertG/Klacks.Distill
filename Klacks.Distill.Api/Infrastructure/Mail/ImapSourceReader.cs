// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using MailKit;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Reads new messages of one IMAP folder, or one stored message again by its UID. The folder is opened read-only, so nothing in the
/// mailbox changes, not even the seen flag. Transport encryption is mandatory. Without a stored position under the folder's UID
/// validity the read covers the last <see cref="ImapDefaults.InitialBackfillDays"/> days; with one it covers the UIDs above it. The
/// folder's top UID (taken when it is opened, before the search) is returned, so a pass that read nothing can store it as the position.
/// With a read-state request it asks, in the same session, once for UID and FLAGS of the new messages and of the stored notes to
/// check (<see cref="ImapReadStateReader"/>); that fetch changes nothing either, and its failure is logged by account id and
/// exception type and never fails the read. A checked stored note that just left the folder is then looked up in the trash folder by
/// its Message-ID (<see cref="ImapTrashLookup"/>, at most <see cref="ImapDefaults.MaxTrashLookupsPerPass"/> per pass), to tell a
/// deleted mail from a moved one; that lookup changes nothing either and never fails the read. <see cref="CheckReadStatesAsync"/> runs
/// the same flags fetch and trash lookup for stored notes only, without searching or reading any message (a recheck on the owner's
/// return); there a refused password login is reported as <see cref="MailboxLoginRejectedException"/> as well, so the recheck can
/// hold the account instead of trying again.
/// </summary>
/// <param name="connector">Opens the mailbox connection</param>
/// <param name="timeProvider">Clock for the first-run window</param>
/// <param name="logger">Logs an unreadable message by account id, UID and exception type, never by content</param>
public sealed class ImapSourceReader(ImapFolderConnector connector, TimeProvider timeProvider, ILogger<ImapSourceReader> logger) : ISourceReader
{
    private static readonly string MessageIdHeader = HeaderId.MessageId.ToHeaderName();

    public async Task<SourceFetchResult> FetchNewAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken, MailReadStateRequest? readState = null)
    {
        using var session = await connector.OpenReadOnlyAsync(account, credential, cancellationToken);
        var folder = session.Folder;

        var uidValidity = (long)folder.UidValidity;
        var folderTopUid = ImapFolderTop.Of(folder.UidNext);
        var resumeAfter = account.UidValidity == uidValidity ? account.LastSeenUid : null;
        SearchQuery query = resumeAfter is { } lastSeen
            ? SearchQuery.Uids(new UniqueIdRange(new UniqueId((uint)lastSeen + 1), UniqueId.MaxValue))
            : SearchQuery.DeliveredAfter(
                timeProvider.GetUtcNow().UtcDateTime.AddDays(-ImapDefaults.InitialBackfillDays));

        var uids = await folder.SearchAsync(query, cancellationToken);
        var wanted = uids
            .Where(uid => resumeAfter is null || uid.Id > resumeAfter)
            .OrderBy(uid => uid.Id)
            .Take(ImapDefaults.MaxMessagesPerPass)
            .ToList();

        var uidsById = wanted.ToDictionary(uid => uid.Id);
        var collected = await ImapMessageCollector.CollectAsync(
            wanted.Select(uid => uid.Id).ToList(),
            uidValidity,
            (id, token) => folder.GetMessageAsync(uidsById[id], token),
            cancellationToken);

        if (collected.UnreadableUid is { } unreadableUid)
        {
            logger.LogWarning(
                "Message {Uid} of source account {AccountId} could not be read: {ErrorType}",
                unreadableUid, account.Id, collected.UnreadableErrorType);
        }

        var states = await ReadStatesAsync(account, session, readState, uidValidity, collected.Messages, cancellationToken);
        var messages = states is null
            ? collected.Messages
            : ImapReadStateMapper.ApplyCaptured(collected.Messages, states.Captured, states.CapturedAnswered);

        if (states?.ConnectionLost != true)
        {
            await session.DisconnectAsync(cancellationToken);
        }

        return new SourceFetchResult(uidValidity, messages, collected.UnreadableUid, folderTopUid, states?.Checked, states?.CheckedAnswered);
    }

    public async Task<SourceFetchResult> CheckReadStatesAsync(
        SourceAccount account, MailboxCredential credential, MailReadStateRequest readState, CancellationToken cancellationToken)
    {
        using var session = await OpenForRecheckAsync(account, credential, cancellationToken);
        var uidValidity = (long)session.Folder.UidValidity;
        var states = await ReadStatesAsync(account, session, readState, uidValidity, [], cancellationToken);
        if (states?.ConnectionLost != true)
        {
            await session.DisconnectAsync(cancellationToken);
        }

        return new SourceFetchResult(uidValidity, [], null, null, states?.Checked, states?.CheckedAnswered);
    }

    private async Task<ImapFolderSession> OpenForRecheckAsync(
        SourceAccount account, MailboxCredential credential, CancellationToken cancellationToken)
    {
        try
        {
            return await connector.OpenReadOnlyAsync(account, credential, cancellationToken);
        }
        catch (AuthenticationException) when (!credential.IsAccessToken)
        {
            throw new MailboxLoginRejectedException();
        }
    }

    private async Task<ImapReadStateResult?> ReadStatesAsync(
        SourceAccount account,
        ImapFolderSession session,
        MailReadStateRequest? readState,
        long uidValidity,
        IReadOnlyList<SourceMessage> messages,
        CancellationToken cancellationToken)
    {
        if (readState is null)
        {
            return null;
        }

        var folder = session.Folder;
        var states = await ImapReadStateReader.ReadAsync(
            readState,
            uidValidity,
            messages.Select(message => message.Uid).ToList(),
            async (ids, token) => (await folder.FetchAsync(
                    ids.Select(id => new UniqueId((uint)id)).ToList(), ImapReadStateReader.FlagsOnly, token))
                .Select(ImapFlagAnswer.Of)
                .ToList(),
            cancellationToken);
        if (states.ErrorType is { } flagsError)
        {
            logger.LogWarning("Read state of source account {AccountId} could not be read: {ErrorType}", account.Id, flagsError);
            return states;
        }

        IMailFolder? trash = null;
        var resolved = await ImapTrashLookup.ResolveAsync(
            states,
            readState.TrashCheckMessageIds,
            ImapDefaults.MaxTrashLookupsPerPass,
            async token => (trash = await session.OpenTrashReadOnlyAsync(token)) is not null,
            async (messageId, token) => (await trash!.SearchAsync(SearchQuery.HeaderContains(MessageIdHeader, messageId), token)).Count > 0,
            cancellationToken);
        if (resolved.ErrorType is { } trashError)
        {
            logger.LogWarning(
                "Deleted mails of source account {AccountId} could not be looked up in the trash: {ErrorType}", account.Id, trashError);
        }

        return resolved;
    }

    public async Task<StoredMessageFetch> FetchStoredAsync(
        SourceAccount account, MailboxCredential credential, long uidValidity, long uid, CancellationToken cancellationToken)
    {
        using var session = await connector.OpenReadOnlyAsync(account, credential, cancellationToken);
        var folder = session.Folder;

        var lookup = await ImapStoredMessageLookup.FindAsync(
            uidValidity,
            uid,
            (long)folder.UidValidity,
            async (id, token) => (await folder.SearchAsync(SearchQuery.Uids([new UniqueId(id)]), token)).Count > 0,
            (id, token) => folder.GetMessageAsync(new UniqueId(id), token),
            cancellationToken);

        if (lookup.UnreadableErrorType is { } errorType)
        {
            logger.LogWarning("Stored message {Uid} of source account {AccountId} could not be read: {ErrorType}", uid, account.Id, errorType);
        }

        await session.DisconnectAsync(cancellationToken);
        return lookup.Fetch;
    }
}
