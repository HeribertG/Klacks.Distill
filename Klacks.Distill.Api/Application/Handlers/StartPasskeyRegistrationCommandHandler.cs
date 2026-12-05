// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Starts the registration of a new passkey for a signed-in session (the route needs a fresh sign-in): the options exclude the owner's
/// passkeys, so an authenticator that holds one already is not registered twice. At <see cref="PasskeyDefaults.MaxPasskeys"/> passkeys
/// no new one starts.
/// </summary>
/// <param name="passkeys">Reads the owner's passkeys</param>
/// <param name="starter">Starts the ceremony</param>
public sealed class StartPasskeyRegistrationCommandHandler(IOwnerPasskeyRepository passkeys, PasskeyCeremonyStarter starter)
    : IRequestHandler<StartPasskeyRegistrationCommand, PasskeyOutcome>
{
    public async Task<PasskeyOutcome> Handle(StartPasskeyRegistrationCommand request, CancellationToken cancellationToken)
    {
        var stored = await passkeys.ListAsync(cancellationToken);
        if (stored.Count >= PasskeyDefaults.MaxPasskeys)
        {
            return new PasskeyOutcome(PasskeyResult.LimitReached);
        }

        var ceremony = starter.StartRegistration(request.SessionId, stored.Select(passkey => passkey.CredentialId).ToList());
        return new PasskeyOutcome(PasskeyResult.Done, Ceremony: ceremony);
    }
}
