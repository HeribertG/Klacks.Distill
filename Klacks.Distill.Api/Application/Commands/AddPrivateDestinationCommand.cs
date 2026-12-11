// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Approves a private address or network as a destination of the internet mode.
/// </summary>
/// <param name="Input">The address or network, the port and the note</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record AddPrivateDestinationCommand(PrivateDestinationInput Input, SignInDevice Device, Guid? SessionId)
    : IRequest<PrivateDestinationWriteResult>;
