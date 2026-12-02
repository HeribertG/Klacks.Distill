// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores a new Hacker News account for a user name. A given name that is empty after cleaning, and a user name outside
/// <see cref="HackerNewsUserName"/>, are refused before anything is sent. The trimmed name (case kept) is then checked at the public
/// API, outside every lock: a name the API does not know (also an account without any comment or story) or an unusable API store
/// nothing. Then, under the application-wide creation lock (no network call under it), the account is inserted unless one for the
/// same user name exists; the unique index decides a race with another process. The account holds no secret, no host and never
/// needs a sign-in. The name defaults to the user name. The account is stored with the chosen processing mode
/// (<see cref="SourceProcessingMode.Distill"/> when the input says nothing; an undefined value, which validation already refuses,
/// is stored as NotifyOnly: fail closed). Log lines carry the account id and a kind only; never the user name.
/// </summary>
/// <param name="repository">Stores the account</param>
/// <param name="lookup">Checks the user name at the API</param>
/// <param name="clock">Creation time</param>
/// <param name="creationLock">Serialises the duplicate check and the insert with every other account creation</param>
/// <param name="logger">Logs the result kind</param>
public sealed class CreateHackerNewsAccountCommandHandler(
    ISourceAccountRepository repository,
    IHackerNewsUserLookup lookup,
    IDistillClock clock,
    IMailboxCreationLock creationLock,
    ILogger<CreateHackerNewsAccountCommandHandler> logger) : IRequestHandler<CreateHackerNewsAccountCommand, CreateHackerNewsAccountOutcome>
{
    public async Task<CreateHackerNewsAccountOutcome> Handle(CreateHackerNewsAccountCommand request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(request.Input.DisplayName) && AccountDisplayNameRule.Normalize(request.Input.DisplayName).Length == 0)
        {
            return NotCreated(CreateHackerNewsAccountResult.InvalidName);
        }

        if (HackerNewsUserName.Normalize(request.Input.UserName) is not { } userName)
        {
            return NotCreated(CreateHackerNewsAccountResult.InvalidUserName);
        }

        var check = await lookup.CheckAsync(Guid.Empty, userName, cancellationToken);
        if (check != HackerNewsUserCheckKind.Found)
        {
            return NotCreated(check == HackerNewsUserCheckKind.NotFound
                ? CreateHackerNewsAccountResult.UserNotFound
                : CreateHackerNewsAccountResult.ServerUnavailable);
        }

        var account = new SourceAccount
        {
            Id = Guid.NewGuid(),
            Kind = SourceKind.HackerNews,
            AuthKind = SourceAuthKind.PublicProfile,
            DisplayName = new[] { request.Input.DisplayName, userName }.Select(AccountDisplayNameRule.Normalize).First(name => name.Length > 0),
            Host = string.Empty,
            Port = 0,
            UseSsl = false,
            UserName = userName,
            ProtectedSecret = string.Empty,
            Folder = string.Empty,
            IsEnabled = true,
            ProcessingMode = Enum.IsDefined(request.Input.ProcessingMode) ? request.Input.ProcessingMode : SourceProcessingMode.NotifyOnly,
            NotifyPreviewEnabled = request.Input.NotifyPreviewEnabled,
            IncludeBotMessages = true,
            IconKey = request.Input.IconKey,
            ExternalUserId = userName,
            CreatedUtc = clock.UtcNow,
        };

        bool added;
        using (await creationLock.AcquireAsync(cancellationToken))
        {
            added = await repository.AddHackerNewsAsync(account, cancellationToken);
        }

        if (!added)
        {
            return NotCreated(CreateHackerNewsAccountResult.AlreadyExists);
        }

        logger.LogInformation("Hacker News account {AccountId} was created", account.Id);
        return new CreateHackerNewsAccountOutcome(CreateHackerNewsAccountResult.Created, new HackerNewsAccountCreated(account.Id, userName));
    }

    private CreateHackerNewsAccountOutcome NotCreated(CreateHackerNewsAccountResult result)
    {
        logger.LogWarning("Hacker News account was not created: {Result}", result);
        return new CreateHackerNewsAccountOutcome(result, null);
    }
}
