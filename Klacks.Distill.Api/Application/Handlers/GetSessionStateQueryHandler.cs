// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Queries;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tells the sign-in page whether the first-start setup is still open, and whether the caller is signed in.
/// </summary>
/// <param name="repository">Reads the owner row</param>
public sealed class GetSessionStateQueryHandler(IOwnerAccountRepository repository)
    : IRequestHandler<GetSessionStateQuery, SessionStateResponse>
{
    public async Task<SessionStateResponse> Handle(GetSessionStateQuery request, CancellationToken cancellationToken)
    {
        var owner = await repository.FindAsync(cancellationToken);
        var state = owner is null ? SessionState.SetupRequired : request.IsAuthenticated ? SessionState.SignedIn : SessionState.SignedOut;
        return new SessionStateResponse(state, OwnerPasswordRules.MinLength, OwnerPasswordRules.MaxLength);
    }
}
