// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells the sign-in page whether the first-start setup is still open, and whether the caller is signed in. Only for a signed-in
/// session it reads whether a profile picture is stored and names its version (its time in Unix milliseconds); any other answer
/// never reads the picture and always says none. While the setup is open in the internet mode it says that the setup needs the
/// one-time code.
/// </summary>
/// <param name="repository">Reads the owner row</param>
/// <param name="pictures">Reads the time of the stored profile picture</param>
/// <param name="setupCode">Tells whether the setup needs the one-time code</param>
public sealed class GetSessionStateQueryHandler(IOwnerAccountRepository repository, IProfilePictureRepository pictures, ISetupCodeGate setupCode)
    : IRequestHandler<GetSessionStateQuery, SessionStateResponse>
{
    public async Task<SessionStateResponse> Handle(GetSessionStateQuery request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        var state = owner is null ? SessionState.SetupRequired : request.IsAuthenticated ? SessionState.SignedIn : SessionState.SignedOut;
        var pictureSaved = state == SessionState.SignedIn ? await pictures.FindUpdatedUtcAsync(cancellationToken) : null;
        return new SessionStateResponse(
            state,
            OwnerPasswordRules.MinLength,
            OwnerPasswordRules.MaxLength,
            pictureSaved is not null,
            pictureSaved is { } saved ? new DateTimeOffset(DateTime.SpecifyKind(saved, DateTimeKind.Utc)).ToUnixTimeMilliseconds() : null,
            state == SessionState.SetupRequired && setupCode.IsRequired);
    }
}
