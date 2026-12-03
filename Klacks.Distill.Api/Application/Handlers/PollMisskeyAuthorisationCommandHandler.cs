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
/// Polls a pending Misskey authorisation and, once its token was fetched, proven and its owner identified, stores the result. An
/// attempt that is unknown, ended or cancelled answers null. An authorised attempt is first taken out of the pending set
/// (<see cref="IMisskeyAuthorisation.Complete"/>: only when it was still pending is anything stored, so a cancelled attempt can never
/// create an account); then a renewal replaces the token of the stored account only when host and Misskey user id are unchanged
/// (otherwise <see cref="MisskeyAuthorisationState.WrongAccount"/>, nothing written), and a new account is inserted under the
/// application-wide creation lock (no network call under it) unless one for the same host and user exists
/// (<see cref="MisskeyAuthorisationState.AlreadyExists"/>; the token stays unused on the server). The token arrives already
/// protected. Once the attempt is consumed the storage runs with <see cref="CancellationToken.None"/>: the token was issued once
/// and cannot be fetched again, so a closed dialog must not lose it. The name defaults to the host (never to a name the server sent: it would reach the assistant). An
/// undefined mode is stored as NotifyOnly (fail closed). Log lines carry the account id and a state only; never the token, the host,
/// a name or a user name.
/// </summary>
/// <param name="repository">Stores the account or the renewed token</param>
/// <param name="authorisation">Polls the attempt</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="logger">Logs the state</param>
public sealed class PollMisskeyAuthorisationCommandHandler(
    ISourceAccountRepository repository,
    IMisskeyAuthorisation authorisation,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ILogger<PollMisskeyAuthorisationCommandHandler> logger) : IRequestHandler<PollMisskeyAuthorisationCommand, MisskeyAuthorisationStatus?>
{
    public async Task<MisskeyAuthorisationStatus?> Handle(PollMisskeyAuthorisationCommand request, CancellationToken cancellationToken)
    {
        var outcome = await authorisation.PollAsync(request.AttemptId, clock.UtcNow, cancellationToken);
        if (outcome is null)
        {
            return null;
        }

        if (outcome.Authorised is not { } attempt)
        {
            return new MisskeyAuthorisationStatus(MisskeyWireWords.StateOf(outcome.State), RetryAfterSeconds: outcome.RetryAfterSeconds);
        }

        if (!authorisation.Complete(attempt.AttemptId))
        {
            return null;
        }

        return attempt.RenewAccountId is { } renewId
            ? await RenewAsync(attempt, renewId)
            : await CreateAsync(attempt);
    }

    private async Task<MisskeyAuthorisationStatus> RenewAsync(MisskeyAuthorisedAttempt attempt, Guid accountId)
    {
        var renewed = await repository.SaveRenewedMisskeyTokenAsync(
            accountId, attempt.Host, attempt.Identity.UserId, attempt.ProtectedToken, CancellationToken.None);
        var state = renewed ? MisskeyAuthorisationState.Renewed : MisskeyAuthorisationState.WrongAccount;
        logger.LogInformation("Misskey token of source account {AccountId} ended as {State}", accountId, state);
        return new MisskeyAuthorisationStatus(MisskeyWireWords.StateOf(state), renewed ? accountId : null);
    }

    private async Task<MisskeyAuthorisationStatus> CreateAsync(MisskeyAuthorisedAttempt attempt)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Misskey,
            AuthKind = SourceAuthKind.MisskeyToken,
            DisplayName = new[] { attempt.Options.DisplayName, attempt.Host }
                .Select(AccountDisplayNameRule.Normalize)
                .First(name => name.Length > 0),
            Host = attempt.Host,
            Port = NetworkDefaults.HttpsPort,
            UseSsl = true,
            UserName = attempt.Identity.UserName,
            ProtectedSecret = attempt.ProtectedToken,
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = Enum.IsDefined(attempt.Options.ProcessingMode) ? attempt.Options.ProcessingMode : SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = attempt.Options.NotifyPreviewEnabled,
            IncludeBotMessages = true,
            IconKey = attempt.Options.IconKey,
            ExternalUserId = attempt.Identity.UserId,
            CreatedUtc = clock.UtcNow,
        };

        bool added;
        using (await creationLock.AcquireAsync(CancellationToken.None))
        {
            added = await repository.AddMisskeyAsync(account, CancellationToken.None);
        }

        if (!added)
        {
            logger.LogWarning("Misskey account was not created: {State}", MisskeyAuthorisationState.AlreadyExists);
            return new MisskeyAuthorisationStatus(MisskeyWireWords.StateAlreadyExists);
        }

        logger.LogInformation("Misskey account {AccountId} was created", account.Id);
        return new MisskeyAuthorisationStatus(MisskeyWireWords.StateCreated, account.Id, account.Host, account.UserName);
    }
}
