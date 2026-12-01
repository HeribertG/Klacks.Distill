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
/// Replaces the access token of a Mastodon account. An unknown account or one that is not a Mastodon account is refused before the
/// instance is asked. The trimmed token is checked at the stored host (never at a host from the request); it must belong to the same
/// account id as the stored account, otherwise nothing changes (a wrong token never overwrites a working one) and the answer names
/// no id. The store is conditional on the same host and account id; it clears the "needs a new token" flag and the last error and
/// keeps cursors, references and notes. Log lines carry the account id and a kind only.
/// </summary>
/// <param name="repository">Reads the account and stores the renewed token</param>
/// <param name="verifier">Checks the token at the instance</param>
/// <param name="protector">Encrypts the token</param>
/// <param name="logger">Logs the result kind and the account id</param>
public sealed class RenewMastodonTokenCommandHandler(
    ISourceAccountRepository repository,
    IMastodonTokenVerifier verifier,
    ISecretProtector protector,
    ILogger<RenewMastodonTokenCommandHandler> logger) : IRequestHandler<RenewMastodonTokenCommand, RenewMastodonTokenOutcome>
{
    public async Task<RenewMastodonTokenOutcome> Handle(RenewMastodonTokenCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return Outcome(RenewMastodonTokenResult.UnknownAccount);
        }

        if (account.Kind != SourceKind.Mastodon)
        {
            return Outcome(RenewMastodonTokenResult.NotMastodonAccount);
        }

        var token = MastodonTokenRules.Normalize(request.AccessToken);
        var check = await verifier.VerifyAsync(account.Id, account.Host, token, cancellationToken);
        if (check.Kind != MastodonTokenCheckKind.Valid || check.Identity is not { } identity)
        {
            logger.LogWarning("Mastodon token of source account {AccountId} was not renewed: {Kind}", account.Id, check.Kind);
            return Refusal(check);
        }

        if (string.IsNullOrWhiteSpace(account.ExternalUserId)
            || !string.Equals(identity.AccountId, account.ExternalUserId, StringComparison.Ordinal))
        {
            logger.LogWarning(
                "Mastodon token of source account {AccountId} was not renewed: {Result}", account.Id, RenewMastodonTokenResult.WrongAccount);
            return Outcome(RenewMastodonTokenResult.WrongAccount);
        }

        var saved = await repository.SaveRenewedMastodonTokenAsync(
            account.Id, account.Host, account.ExternalUserId, protector.Protect(token), cancellationToken);
        if (!saved)
        {
            return Outcome(RenewMastodonTokenResult.UnknownAccount);
        }

        logger.LogInformation("Mastodon token of source account {AccountId} was renewed", account.Id);
        return Outcome(RenewMastodonTokenResult.Renewed);
    }

    private static RenewMastodonTokenOutcome Outcome(RenewMastodonTokenResult result) => new(result, null, null);

    private static RenewMastodonTokenOutcome Refusal(MastodonTokenCheck check) => check.Kind switch
    {
        MastodonTokenCheckKind.Refused => Outcome(RenewMastodonTokenResult.TokenRefused),
        MastodonTokenCheckKind.MissingScopes or MastodonTokenCheckKind.WritableToken => new RenewMastodonTokenOutcome(
            RenewMastodonTokenResult.ScopeProblem, new MastodonScopeProblem(check.MissingScopes, check.WritableScopes), null),
        MastodonTokenCheckKind.RateLimited => new RenewMastodonTokenOutcome(RenewMastodonTokenResult.RateLimited, null, check.RetryAfterSeconds),
        _ => Outcome(RenewMastodonTokenResult.ServerUnavailable),
    };
}
