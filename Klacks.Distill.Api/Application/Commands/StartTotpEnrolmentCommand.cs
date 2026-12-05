// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Starts an authenticator set-up for the session of the request: a new secret that waits for its confirming code.
/// </summary>
/// <param name="SessionId">The session of the request; the set-up is bound to it</param>
public sealed record StartTotpEnrolmentCommand(Guid SessionId) : IRequest<SecondFactorOutcome>;