// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Replaces the user token of a Slack account. An unknown account or one that is not a Slack account is refused before Slack is asked.
/// The trimmed token is checked at Slack; it must belong to the same workspace (team id) and the same Slack user as the stored account,
/// otherwise nothing changes (a wrong token never overwrites a working one) and the answer names no id of the other workspace. The
/// store is conditional on the same ids; it clears the "needs a new token" flag and the last error and keeps cursors, references and
/// notes.
/// </summary>
/// <param name="repository">Reads the account and stores the renewed token</param>
/// <param name="verifier">Checks the token at Slack</param>
/// <param name="protector">Encrypts the token</param>
/// <param name="logger">Logs the result kind and the account id</param>
public sealed class RenewSlackTokenCommandHandler(
    ISourceAccountRepository repository,
    ISlackTokenVerifier verifier,
    ISecretProtector protector,
    ILogger<RenewSlackTokenCommandHandler> logger) : IRequestHandler<RenewSlackTokenCommand, RenewSlackTokenOutcome>
{
    public async Task<RenewSlackTokenOutcome> Handle(RenewSlackTokenCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return Outcome(RenewSlackTokenResult.UnknownAccount);
        }

        if (account.Kind != SourceKind.Slack)
        {
            return Outcome(RenewSlackTokenResult.NotSlackAccount);
        }

        var token = SlackTokenRules.Normalize(request.UserToken);
        var check = await verifier.VerifyAsync(account.Id, token, cancellationToken);
        if (check.Kind != SlackTokenCheckKind.Valid || check.Identity is not { } identity)
        {
            logger.LogWarning("Slack token of source account {AccountId} was not renewed: {CheckKind}", account.Id, check.Kind);
            return Refusal(check);
        }

        if (string.IsNullOrWhiteSpace(account.ExternalTeamId)
            || string.IsNullOrWhiteSpace(account.ExternalUserId)
            || !string.Equals(identity.TeamId, account.ExternalTeamId, StringComparison.Ordinal)
            || !string.Equals(identity.UserId, account.ExternalUserId, StringComparison.Ordinal))
        {
            logger.LogWarning("Slack token of source account {AccountId} was not renewed: {Result}", account.Id, RenewSlackTokenResult.WrongAccount);
            return Outcome(RenewSlackTokenResult.WrongAccount);
        }

        var saved = await repository.SaveRenewedSlackTokenAsync(
            account.Id, identity.TeamId, identity.UserId, protector.Protect(token), cancellationToken);
        if (!saved)
        {
            return Outcome(RenewSlackTokenResult.UnknownAccount);
        }

        logger.LogInformation("Slack token of source account {AccountId} was renewed", account.Id);
        return Outcome(RenewSlackTokenResult.Renewed);
    }

    private static RenewSlackTokenOutcome Outcome(RenewSlackTokenResult result) => new(result, [], null);

    private static RenewSlackTokenOutcome Refusal(SlackTokenCheck check) => check.Kind switch
    {
        SlackTokenCheckKind.Refused => Outcome(RenewSlackTokenResult.TokenRefused),
        SlackTokenCheckKind.MissingScopes => new RenewSlackTokenOutcome(RenewSlackTokenResult.MissingScopes, check.MissingScopes, null),
        SlackTokenCheckKind.RateLimited => new RenewSlackTokenOutcome(RenewSlackTokenResult.RateLimited, [], check.RetryAfterSeconds),
        _ => Outcome(RenewSlackTokenResult.SlackUnavailable),
    };
}
