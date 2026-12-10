// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The read-state part of one Telegram or Slack pass (feature F37, owner decision of 2026-12-10), built like the mail one
/// (<see cref="MailReadStatePass"/>): before the read it lists the notes to check (only for a kind that answers,
/// <see cref="ChatReadStateKinds"/>, and only while one of the account's two step-back switches is on; with both off nothing is asked;
/// an empty list still asks the reader for the state of the messages it captures in this read),
/// and after the read it stores what the source said, one write per state and one for the answered flag, only on notes whose state or
/// flag changes. A chat source says only read or unread and only "answered", never "not answered" (<see cref="ChatReadStateCheck"/>).
/// Neither step ever fails the pass: a failure is logged with the account id and the exception type and writes nothing. Logs carry the
/// account id and counts only. A recheck on the owner's return stores its answer through <see cref="RecordAsync"/> as well.
/// </summary>
/// <param name="repository">Lists the notes to check and stores the answers</param>
/// <param name="clock">UTC now</param>
/// <param name="logger">The pipeline's logger</param>
internal sealed class ChatReadStatePass(IMailReadStateRepository repository, IDistillClock clock, ILogger logger)
{
    internal async Task<IReadOnlyList<ChatReadStateCandidate>?> PrepareAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        if (!AsksReadState(account))
        {
            return null;
        }

        try
        {
            var now = clock.UtcNow;
            var candidates = await repository.ListChatCheckCandidatesAsync(
                account.Id, now.AddDays(-ChatReadStateDefaults.CheckDays), now, ChatReadStateDefaults.MaxCandidatesPerPass, cancellationToken);
            return candidates;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The notes to check for the read state of source account {AccountId} could not be listed: {ErrorType}",
                account.Id, exception.GetType().Name);
            return null;
        }
    }

    internal async Task RecordAsync(Guid accountId, ChatReadStateCheck? check, CancellationToken cancellationToken)
    {
        if (check is null || check.SignInRequired || (check.ReadStates.Count == 0 && check.Answered.Count == 0))
        {
            return;
        }

        try
        {
            var now = clock.UtcNow;
            var changed = 0;
            foreach (var group in check.ReadStates.Where(pair => pair.Value is SourceReadState.Read or SourceReadState.Unread).GroupBy(pair => pair.Value))
            {
                changed += await repository.SaveReadStateAsync(accountId, group.Select(pair => pair.Key).ToList(), group.Key, now, cancellationToken);
            }

            var answered = await repository.SaveAnsweredAsync(accountId, check.Answered.ToList(), true, now, cancellationToken);
            if (changed > 0 || answered > 0)
            {
                logger.LogInformation(
                    "Read state of source account {AccountId}: {Checked} checked, {Changed} read states changed, {Answered} answered",
                    accountId, check.ReadStates.Count, changed, answered);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(
                "The read state of source account {AccountId} could not be stored: {ErrorType}", accountId, exception.GetType().Name);
        }
    }

    /// <param name="account">The account</param>
    /// <returns>True for a Telegram or Slack account with one of its two step-back switches on</returns>
    internal static bool AsksReadState(SourceAccount account) =>
        ChatReadStateKinds.Supports(account) && (account.StepBackWhenRead || account.StepBackWhenAnswered);
}
