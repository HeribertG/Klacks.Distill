// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Lifts every lock and every counter of the sign-in brake (login design §7.2). Only a session whose owner was proved by a passkey within
/// the freshness time may send it; the route's policy checks that. A session opened with a recovery code is refused (false).
/// </summary>
/// <param name="SessionId">The session of the request</param>
/// <param name="SessionAuthMethod">How that session was opened</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
public sealed record LiftSignInLocksCommand(Guid SessionId, OwnerAuthMethod SessionAuthMethod, SignInDevice Device) : IRequest<bool>;
