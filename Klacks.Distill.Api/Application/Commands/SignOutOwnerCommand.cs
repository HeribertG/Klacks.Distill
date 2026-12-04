// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Signs this device out: revokes the session of the request on the server, so a copy of its cookie stops working too. Other devices
/// stay signed in.
/// </summary>
/// <param name="SessionId">The session of the request</param>
public sealed record SignOutOwnerCommand(Guid SessionId) : IRequest;
