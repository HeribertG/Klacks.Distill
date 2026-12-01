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
/// Stores a new Mastodon account for a pasted access token. The instance text is reduced to the bare host by
/// <see cref="NetworkHostRule"/> first; a host the rule refuses, and a given name that is empty after cleaning, are refused before
/// anything is sent. The trimmed token is then checked at that host, outside every lock: a refused token, a scope problem (a
/// missing read scope, or a token whose application can write), a rate limit or an unusable instance store nothing, and neither
/// does an identity whose account id is not a <see cref="MastodonId"/> (the duplicate check and the unique index need it). Then,
/// under the application-wide creation lock shared with mailboxes (no network call under it), the account is inserted unless one
/// for the same instance host and account id exists; the unique index decides a race with another process. The token is encrypted
/// before it reaches the repository. The name defaults to the account name on the instance (<c>user@host</c>), then to the host. The
/// account is stored with the chosen processing mode (<see cref="SourceProcessingMode.Distill"/> when the input says nothing; an
/// undefined value, which validation already refuses, is stored as NotifyOnly: fail closed). Log lines carry the account id and a
/// kind only; never the token, the host, a name or an id of the instance.
/// </summary>
/// <param name="repository">Stores the account</param>
/// <param name="verifier">Checks the token at the instance</param>
/// <param name="protector">Encrypts the token</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="logger">Logs the result kind</param>
public sealed class CreateMastodonAccountCommandHandler(
    ISourceAccountRepository repository,
    IMastodonTokenVerifier verifier,
    ISecretProtector protector,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ILogger<CreateMastodonAccountCommandHandler> logger) : IRequestHandler<CreateMastodonAccountCommand, CreateMastodonAccountOutcome>
{
    private const char AtSign = '@';

    public async Task<CreateMastodonAccountOutcome> Handle(CreateMastodonAccountCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Input.DisplayName) && AccountDisplayNameRule.Normalize(request.Input.DisplayName).Length == 0)
        {
            return NotCreated(CreateMastodonAccountResult.InvalidName);
        }

        if (NetworkHostRule.Normalize(request.Input.Instance) is not { } host)
        {
            return NotCreated(CreateMastodonAccountResult.InvalidInstance);
        }

        var token = MastodonTokenRules.Normalize(request.Input.AccessToken);
        var check = await verifier.VerifyAsync(Guid.Empty, host, token, cancellationToken);
        if (check.Kind != MastodonTokenCheckKind.Valid || check.Identity is not { } identity)
        {
            logger.LogWarning("Mastodon account was not created: {Kind}", check.Kind);
            return Refusal(check);
        }

        if (!MastodonId.IsId(identity.AccountId))
        {
            return NotCreated(CreateMastodonAccountResult.ServerUnavailable);
        }

        var address = AddressOf(identity.Acct, host);
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Mastodon,
            AuthKind = SourceAuthKind.MastodonToken,
            DisplayName = DisplayNameFor(request.Input.DisplayName, address, host),
            Host = host,
            Port = MastodonDefaults.HttpsPort,
            UseSsl = true,
            UserName = TextSanitizer.Clean(address, FieldLimits.NameLength, allowLineBreaks: false),
            ProtectedSecret = protector.Protect(token),
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = Enum.IsDefined(request.Input.ProcessingMode) ? request.Input.ProcessingMode : SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = request.Input.NotifyPreviewEnabled,
            IncludeBotMessages = request.Input.IncludeBotMessages,
            IconKey = request.Input.IconKey,
            ExternalUserId = identity.AccountId,
            CreatedUtc = clock.UtcNow,
        };

        bool added;
        using (await creationLock.AcquireAsync(cancellationToken))
        {
            added = await repository.AddMastodonAsync(account, cancellationToken);
        }

        if (!added)
        {
            return NotCreated(CreateMastodonAccountResult.AlreadyExists);
        }

        logger.LogInformation("Mastodon account {AccountId} was created", account.Id);
        return new CreateMastodonAccountOutcome(
            CreateMastodonAccountResult.Created, new MastodonAccountCreated(account.Id, account.Host, account.UserName, check.ScopesProven), null, null);
    }

    private static string AddressOf(string acct, string host) =>
        acct.Length == 0 || acct.Contains(AtSign) ? acct : $"{acct}{AtSign}{host}";

    private static string DisplayNameFor(string? requested, string address, string host) =>
        new[] { requested, address, host }
            .Select(AccountDisplayNameRule.Normalize)
            .First(candidate => candidate.Length > 0);

    private CreateMastodonAccountOutcome NotCreated(CreateMastodonAccountResult result)
    {
        logger.LogWarning("Mastodon account was not created: {Result}", result);
        return new CreateMastodonAccountOutcome(result, null, null, null);
    }

    private static CreateMastodonAccountOutcome Refusal(MastodonTokenCheck check) => check.Kind switch
    {
        MastodonTokenCheckKind.Refused => new CreateMastodonAccountOutcome(CreateMastodonAccountResult.TokenRefused, null, null, null),
        MastodonTokenCheckKind.MissingScopes or MastodonTokenCheckKind.WritableToken => new CreateMastodonAccountOutcome(
            CreateMastodonAccountResult.ScopeProblem, null, new MastodonScopeProblem(check.MissingScopes, check.WritableScopes), null),
        MastodonTokenCheckKind.RateLimited => new CreateMastodonAccountOutcome(
            CreateMastodonAccountResult.RateLimited, null, null, check.RetryAfterSeconds),
        _ => new CreateMastodonAccountOutcome(CreateMastodonAccountResult.ServerUnavailable, null, null, null),
    };
}
