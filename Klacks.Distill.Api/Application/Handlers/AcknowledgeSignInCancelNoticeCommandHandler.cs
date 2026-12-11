// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Deletes the notice of what the sign-in of the asking session cancelled; a session without one changes nothing.
/// </summary>
/// <param name="notices">The notices per session</param>
public sealed class AcknowledgeSignInCancelNoticeCommandHandler(ISignInCancelNoticeRepository notices)
    : IRequestHandler<AcknowledgeSignInCancelNoticeCommand, int>
{
    public Task<int> Handle(AcknowledgeSignInCancelNoticeCommand request, CancellationToken cancellationToken) =>
        notices.AcknowledgeAsync(request.SessionId, cancellationToken);
}
