// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Replaces every recovery code with a new set, shown once.
/// </summary>
/// <param name="SessionId">The session of the request</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
public sealed record RenewRecoveryCodesCommand(Guid SessionId, SignInDevice Device) : IRequest<SecondFactorOutcome>;