// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The read-state part of one mailbox's pass. Before the read it lists the notes to check (only while the account's step-back switch
/// is on; with it off nothing is asked at all, design D17), and after the message loop it stores what the mailbox answered, one
/// write per state, only on notes whose state changes, and sets the notes stored under another UID validity back to unknown (also with
/// the switch off, so that stale facts never come back). Neither step ever fails the mail read: a failure is logged with the account
/// id and the exception type and writes nothing (design D10). Logs carry the account id and counts only (D13). Read, gone (moved)
/// and deleted are stored as three different states. A listed note not stored as gone yet hands its Message-ID on, so the reader can
/// look for it in the trash when it just left the folder.
/// </summary>
/// <param name="repository">Lists the notes to check and stores the answers</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">The pipeline's logger</param>
internal sealed class MailReadStatePass(IMailReadStateRepository repository, IDistillClock clock, ILogger logger)
{
    private static readonly MailReadStateRequest NothingStored = new(null, []);

    internal async Task<MailReadStateRequest?> PrepareAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!account.StepBackWhenRead)
        {
            return null;
        }

        if (account.UidValidity is not { } uidValidity)
        {
            return NothingStored;
        }

        try
        {
            var now = clock.UtcNow;
            var candidates = await repository.ListCheckCandidatesAsync(
                account.Id, uidValidity, now.AddDays(-MailReadStateDefaults.CheckDays), now, MailReadStateDefaults.MaxCheckUidsPerPass,
                cancellationToken);
            var uids = new List<long>();
            var trashChecks = new Dictionary<long, string>();
            foreach (var candidate in candidates)
            {
                if (ExternalMessageId.TryParse(candidate.ExternalId, out var validity, out var uid) && validity == uidValidity)
                {
                    uids.Add(uid);
                    if (candidate.SourceReadState != SourceReadState.Gone
                        && InternetMessageIdRule.Normalize(candidate.InternetMessageId) is { } messageId)
                    {
                        trashChecks[uid] = messageId;
                    }
                }
            }

            return new MailReadStateRequest(uidValidity, uids, trashChecks);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The notes to check for the read state of source account {AccountId} could not be listed: {ErrorType}",
                account.Id, exception.GetType().Name);
            return NothingStored;
        }
    }

    internal async Task RecordAsync(SourceAccount account, SourceFetchResult fetch, CancellationToken cancellationToken)
    {
        try
        {
            var now = clock.UtcNow;
            var forgotten = await repository.ForgetOtherUidValidityAsync(account.Id, fetch.UidValidity, now, cancellationToken);
            if (forgotten > 0)
            {
                logger.LogInformation(
                    "The UID validity of source account {AccountId} changed; {Count} notes went back to an unknown read state",
                    account.Id, forgotten);
            }

            if (fetch.CheckedReadStates is not { Count: > 0 } states)
            {
                return;
            }

            var changed = 0;
            foreach (var group in states.GroupBy(pair => pair.Value))
            {
                var externalIds = group.Select(pair => ExternalMessageId.Build(fetch.UidValidity, pair.Key)).ToList();
                changed += await repository.SaveReadStateAsync(account.Id, externalIds, group.Key, now, cancellationToken);
            }

            if (changed > 0)
            {
                logger.LogInformation(
                    "Read state of source account {AccountId}: {Answered} answered, {Read} read, {Unread} unread, {Gone} gone, {Deleted} deleted, {Changed} changed",
                    account.Id, states.Count, CountOf(states, SourceReadState.Read), CountOf(states, SourceReadState.Unread),
                    CountOf(states, SourceReadState.Gone), CountOf(states, SourceReadState.Deleted), changed);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The read state of source account {AccountId} could not be stored: {ErrorType}", account.Id, exception.GetType().Name);
        }
    }

    private static int CountOf(IReadOnlyDictionary<long, SourceReadState> states, SourceReadState state) =>
        states.Values.Count(value => value == state);
}
