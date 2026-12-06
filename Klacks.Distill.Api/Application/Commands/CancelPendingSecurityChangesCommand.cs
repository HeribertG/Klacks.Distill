// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Cancels the recovery way from an unrestricted session (the route checks that): every announcement, the passkeys still in their
/// wait and the restricted sessions end.
/// </summary>
/// <param name="SessionId">The session of the request</param>
/// <param name="Method">How that session was opened</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
public sealed record CancelPendingSecurityChangesCommand(Guid SessionId, OwnerAuthMethod Method, SignInDevice Device) : IRequest<int>;
