// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Signs the owner out on every device, this one included: revokes every session on the server.
/// </summary>
public sealed record SignOutEverywhereCommand : IRequest;
