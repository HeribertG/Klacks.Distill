// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Polls a pending Discourse authorisation and, once its key was collected and its owner identified, stores the result. An attempt
/// that is unknown, ended or cancelled answers null. An authorised attempt is first taken out of the pending set
/// (<see cref="IDiscourseAuthorisation.Complete"/>: only when it was still pending is anything stored, so a cancelled attempt can
/// never create an account); then a renewal replaces the key of the stored account only when host, forum user id and client id are
/// unchanged (otherwise <see cref="DiscourseAuthorisationState.WrongAccount"/>, nothing written), and a new account is inserted
/// under the application-wide creation lock (no network call under it) unless one for the same host and forum user exists
/// (<see cref="DiscourseAuthorisationState.AlreadyExists"/>; the key stays unused on the forum). The key arrives already protected.
/// Once the attempt is consumed the storage runs with <see cref="CancellationToken.None"/>: the key was already collected from the
/// forum and cannot be fetched again, so a closed dialog must not lose it. The name defaults to the forum title, then to the host.
/// An undefined mode is stored as NotifyOnly (fail closed). Log lines carry the account id and a state only; never the key, the
/// host, a name or a user name.
/// </summary>
/// <param name="repository">Stores the account or the renewed key</param>
/// <param name="authorisation">Polls the attempt</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="logger">Logs the state</param>
public sealed class PollDiscourseAuthorisationCommandHandler(
    ISourceAccountRepository repository,
    IDiscourseAuthorisation authorisation,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ILogger<PollDiscourseAuthorisationCommandHandler> logger) : IRequestHandler<PollDiscourseAuthorisationCommand, DiscourseAuthorisationStatus?>
{
    public async Task<DiscourseAuthorisationStatus?> Handle(PollDiscourseAuthorisationCommand request, CancellationToken cancellationToken)
    {
        var outcome = await authorisation.PollAsync(request.AttemptId, clock.UtcNow, cancellationToken);
        if (outcome is null)
        {
            return null;
        }

        if (outcome.Authorised is not { } attempt)
        {
            return new DiscourseAuthorisationStatus(DiscourseWireWords.StateOf(outcome.State), RetryAfterSeconds: outcome.RetryAfterSeconds);
        }

        if (!authorisation.Complete(attempt.AttemptId))
        {
            return null;
        }

        return attempt.RenewAccountId is { } renewId
            ? await RenewAsync(attempt, renewId)
            : await CreateAsync(attempt);
    }

    private async Task<DiscourseAuthorisationStatus> RenewAsync(DiscourseAuthorisedAttempt attempt, Guid accountId)
    {
        var renewed = await repository.SaveRenewedDiscourseKeyAsync(
            accountId, attempt.Host, attempt.Identity.UserId, attempt.ClientId, attempt.ProtectedKey, CancellationToken.None);
        var state = renewed ? DiscourseAuthorisationState.Renewed : DiscourseAuthorisationState.WrongAccount;
        logger.LogInformation("Discourse key of source account {AccountId} ended as {State}", accountId, state);
        return new DiscourseAuthorisationStatus(DiscourseWireWords.StateOf(state), renewed ? accountId : null);
    }

    private async Task<DiscourseAuthorisationStatus> CreateAsync(DiscourseAuthorisedAttempt attempt)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Discourse,
            AuthKind = SourceAuthKind.DiscourseUserApiKey,
            DisplayName = new[] { attempt.Options.DisplayName, attempt.ForumTitle, attempt.Host }
                .Select(AccountDisplayNameRule.Normalize)
                .First(name => name.Length > 0),
            Host = attempt.Host,
            Port = NetworkDefaults.HttpsPort,
            UseSsl = true,
            UserName = attempt.Identity.UserName,
            ProtectedSecret = attempt.ProtectedKey,
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = Enum.IsDefined(attempt.Options.ProcessingMode) ? attempt.Options.ProcessingMode : SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = attempt.Options.NotifyPreviewEnabled,
            IncludeBotMessages = true,
            IconKey = attempt.Options.IconKey,
            ExternalUserId = attempt.Identity.UserId,
            ExternalTeamId = attempt.ClientId,
            CreatedUtc = clock.UtcNow,
        };

        bool added;
        using (await creationLock.AcquireAsync(CancellationToken.None))
        {
            added = await repository.AddDiscourseAsync(account, CancellationToken.None);
        }

        if (!added)
        {
            logger.LogWarning("Discourse account was not created: {State}", DiscourseAuthorisationState.AlreadyExists);
            return new DiscourseAuthorisationStatus(DiscourseWireWords.StateAlreadyExists);
        }

        logger.LogInformation("Discourse account {AccountId} was created", account.Id);
        return new DiscourseAuthorisationStatus(
            DiscourseWireWords.StateCreated, account.Id, account.Host, account.UserName);
    }
}
