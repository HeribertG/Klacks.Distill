// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Changes the port and the note of one approved private destination.
/// </summary>
/// <param name="Id">The id of the entry</param>
/// <param name="Input">The new port and note</param>
/// <param name="Device">The device and address of the request, for the sign-in log</param>
/// <param name="SessionId">The session of the request, or null</param>
public sealed record UpdatePrivateDestinationCommand(Guid Id, PrivateDestinationChangeInput Input, SignInDevice Device, Guid? SessionId)
    : IRequest<PrivateDestinationWriteResult>;
