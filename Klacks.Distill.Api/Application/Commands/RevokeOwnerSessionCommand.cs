// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Signs one device out from the device list. The answer is false when no active session has this id.
/// </summary>
/// <param name="Id">The row id of the session from the device list</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
public sealed record RevokeOwnerSessionCommand(Guid Id, SignInDevice Device) : IRequest<bool>;
