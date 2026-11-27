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
/// Stores a new Slack account for a pasted user token. The token (already shaped like a user token by model validation) is trimmed
/// and checked at Slack first, outside every lock: a refused token, missing scopes, a rate limit or an unusable Slack store nothing,
/// and neither does an identity without both a team id and a user id (the duplicate check and the unique index need both). Then,
/// under the application-wide creation lock shared with mailboxes (no network call under it), the account is inserted unless a Slack
/// account for the same workspace and Slack user exists; the unique index decides a race with another process. The token is
/// encrypted before it reaches the repository. The name is cleaned by <see cref="AccountDisplayNameRule"/> and defaults to the
/// workspace name when it is missing, empty or only white space; a given name that is empty after cleaning (for example only a
/// bidirectional override) is refused before Slack is asked. The account is stored with the chosen
/// processing mode (an undefined value, which validation already refuses, would be stored as NotifyOnly: fail closed). The workspace address for open links is stored
/// only when it passes <see cref="SlackWorkspaceUrlRule"/>. Log lines carry the account id and the result kind only.
/// </summary>
/// <param name="repository">Stores the account</param>
/// <param name="verifier">Checks the token at Slack</param>
/// <param name="protector">Encrypts the token</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="logger">Logs the result kind</param>
public sealed class CreateSlackAccountCommandHandler(
    ISourceAccountRepository repository,
    ISlackTokenVerifier verifier,
    ISecretProtector protector,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ILogger<CreateSlackAccountCommandHandler> logger) : IRequestHandler<CreateSlackAccountCommand, CreateSlackAccountOutcome>
{
    public async Task<CreateSlackAccountOutcome> Handle(CreateSlackAccountCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Input.DisplayName) && AccountDisplayNameRule.Normalize(request.Input.DisplayName).Length == 0)
        {
            logger.LogWarning("Slack account was not created: {Result}", CreateSlackAccountResult.InvalidName);
            return new CreateSlackAccountOutcome(CreateSlackAccountResult.InvalidName, null, [], null);
        }

        var token = SlackTokenRules.Normalize(request.Input.UserToken);
        var check = await verifier.VerifyAsync(Guid.Empty, token, cancellationToken);
        if (check.Kind != SlackTokenCheckKind.Valid || check.Identity is not { } identity)
        {
            logger.LogWarning("Slack account was not created: {CheckKind}", check.Kind);
            return Refusal(check);
        }

        if (string.IsNullOrWhiteSpace(identity.TeamId) || string.IsNullOrWhiteSpace(identity.UserId))
        {
            logger.LogWarning("Slack account was not created: {Result}", CreateSlackAccountResult.SlackUnavailable);
            return new CreateSlackAccountOutcome(CreateSlackAccountResult.SlackUnavailable, null, [], null);
        }

        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.Slack,
            AuthKind = SourceAuthKind.SlackUserToken,
            DisplayName = DisplayNameFor(request.Input.DisplayName, identity),
            Host = identity.WorkspaceDomain,
            UseSsl = true,
            UserName = TextSanitizer.Clean(identity.UserName, FieldLimits.NameLength, allowLineBreaks: false),
            ProtectedSecret = protector.Protect(token),
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = Enum.IsDefined(request.Input.ProcessingMode) ? request.Input.ProcessingMode : SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = request.Input.NotifyPreviewEnabled,
            IncludeBotMessages = request.Input.IncludeBotMessages,
            IconKey = request.Input.IconKey,
            ExternalTeamId = identity.TeamId,
            ExternalUserId = identity.UserId,
            SlackWorkspaceUrl = SlackWorkspaceUrlRule.Normalize(identity.WorkspaceUrl),
            CreatedUtc = clock.UtcNow,
        };

        bool added;
        using (await creationLock.AcquireAsync(cancellationToken))
        {
            added = await repository.AddSlackAsync(account, cancellationToken);
        }

        if (!added)
        {
            logger.LogWarning("Slack account was not created: {Result}", CreateSlackAccountResult.AlreadyExists);
            return new CreateSlackAccountOutcome(CreateSlackAccountResult.AlreadyExists, null, [], null);
        }

        logger.LogInformation("Slack account {AccountId} was created", account.Id);
        var created = new SlackAccountCreated(
            account.Id, TextSanitizer.Clean(identity.TeamName, FieldLimits.NameLength, allowLineBreaks: false), account.Host, account.UserName);
        return new CreateSlackAccountOutcome(CreateSlackAccountResult.Created, created, [], null);
    }

    private static string DisplayNameFor(string? requested, SlackIdentity identity)
    {
        var candidates = new[] { requested, identity.TeamName, identity.WorkspaceDomain, identity.TeamId };
        return candidates
            .Select(AccountDisplayNameRule.Normalize)
            .First(candidate => candidate.Length > 0);
    }

    private static CreateSlackAccountOutcome Refusal(SlackTokenCheck check) => check.Kind switch
    {
        SlackTokenCheckKind.Refused => new CreateSlackAccountOutcome(CreateSlackAccountResult.TokenRefused, null, [], null),
        SlackTokenCheckKind.MissingScopes => new CreateSlackAccountOutcome(CreateSlackAccountResult.MissingScopes, null, check.MissingScopes, null),
        SlackTokenCheckKind.RateLimited => new CreateSlackAccountOutcome(CreateSlackAccountResult.RateLimited, null, [], check.RetryAfterSeconds),
        _ => new CreateSlackAccountOutcome(CreateSlackAccountResult.SlackUnavailable, null, [], null),
    };
}
