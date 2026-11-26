// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Ends the owner session on the server by replacing the security stamp, which invalidates every cookie issued so far.
/// </summary>
public sealed record SignOutOwnerCommand : IRequest;
