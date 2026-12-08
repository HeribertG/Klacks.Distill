// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Stores the owner's own Microsoft application id and makes it apply at once. The row is written first and the holder second, so a
/// failed write changes nothing. A malformed id is refused and nothing is written. The id is never logged.
/// </summary>
/// <param name="repository">Writes the single row</param>
/// <param name="own">The holder every consumer of the settings reads</param>
/// <param name="time">Names the time of the change</param>
/// <param name="logger">Notes that the id changed, without the id</param>
public sealed class SetMicrosoftSignInClientIdCommandHandler(
    IMicrosoftSignInSettingRepository repository,
    MicrosoftSignInOverride own,
    TimeProvider time,
    ILogger<SetMicrosoftSignInClientIdCommandHandler> logger)
    : IRequestHandler<SetMicrosoftSignInClientIdCommand, SetMicrosoftSignInClientIdResult>
{
    public async Task<SetMicrosoftSignInClientIdResult> Handle(SetMicrosoftSignInClientIdCommand request, CancellationToken cancellationToken)
    {
        var clientId = request.ClientId?.Trim();
        if (!MicrosoftSignInOptions.IsValidClientId(clientId))
        {
            return SetMicrosoftSignInClientIdResult.Invalid;
        }

        await repository.SetClientIdAsync(clientId!, time.GetUtcNow().UtcDateTime, cancellationToken);
        own.Set(clientId);
        logger.LogInformation("The owner set an own Microsoft application id");
        return SetMicrosoftSignInClientIdResult.Saved;
    }
}
