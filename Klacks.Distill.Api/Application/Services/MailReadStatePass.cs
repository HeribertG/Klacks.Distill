// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The read-state part of one mailbox's pass. Before the read it lists the notes to check (only while one of the account's two
/// step-back switches, read or answered, is on; with both off nothing is asked at all, design D17), and after the message loop it
/// stores what the mailbox answered, one write per state and one per answered flag, only on notes whose state or flag changes, and
/// sets the notes stored under another UID validity back to unknown (also with the switches off, so that stale facts never come
/// back). <see cref="RequestFor"/> builds the same request for a list of candidates, so a recheck of one note on the owner's return
/// asks exactly what a pass would ask about it. Neither step ever fails the mail read: a failure is logged with the account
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
        if (!AsksReadState(account))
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
            return RequestFor(uidValidity, candidates);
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

            var answeredChanged = await RecordAnsweredAsync(account.Id, fetch, now, cancellationToken);
            if (fetch.CheckedReadStates is not { Count: > 0 } states)
            {
                LogAnswered(account.Id, answeredChanged);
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
                    "Read state of source account {AccountId}: {Checked} checked, {Read} read, {Unread} unread, {Gone} gone, {Deleted} deleted, {Changed} changed",
                    account.Id, states.Count, CountOf(states, SourceReadState.Read), CountOf(states, SourceReadState.Unread),
                    CountOf(states, SourceReadState.Gone), CountOf(states, SourceReadState.Deleted), changed);
            }

            LogAnswered(account.Id, answeredChanged);
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The read state of source account {AccountId} could not be stored: {ErrorType}", account.Id, exception.GetType().Name);
        }
    }

    /// <param name="uidValidity">The UID validity the candidates were stored under</param>
    /// <param name="candidates">The notes to check</param>
    internal static MailReadStateRequest RequestFor(long uidValidity, IReadOnlyList<MailReadStateCandidate> candidates)
    {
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

    /// <param name="account">The mail account</param>
    /// <returns>True when one of the account's two step-back switches is on, so its mailbox is asked for the read state</returns>
    internal static bool AsksReadState(SourceAccount account) => account.StepBackWhenRead || account.StepBackWhenAnswered;

    private async Task<int> RecordAnsweredAsync(Guid accountId, SourceFetchResult fetch, DateTime now, CancellationToken cancellationToken)
    {
        if (fetch.CheckedAnswered is not { Count: > 0 } answered)
        {
            return 0;
        }

        var changed = 0;
        foreach (var group in answered.GroupBy(pair => pair.Value))
        {
            var externalIds = group.Select(pair => ExternalMessageId.Build(fetch.UidValidity, pair.Key)).ToList();
            changed += await repository.SaveAnsweredAsync(accountId, externalIds, group.Key, now, cancellationToken);
        }

        return changed;
    }

    private void LogAnswered(Guid accountId, int changed)
    {
        if (changed > 0)
        {
            logger.LogInformation("Answered flag of source account {AccountId}: {Changed} notes changed", accountId, changed);
        }
    }

    private static int CountOf(IReadOnlyDictionary<long, SourceReadState> states, SourceReadState state) =>
        states.Values.Count(value => value == state);
}
