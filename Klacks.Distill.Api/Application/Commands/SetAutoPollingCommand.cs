// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Switches automatic reading on or off and changes nothing else; returns the owner's switch before the change.
/// </summary>
/// <param name="AutoPollingEnabled">The new switch</param>
public sealed record SetAutoPollingCommand(bool AutoPollingEnabled) : IRequest<bool>;
