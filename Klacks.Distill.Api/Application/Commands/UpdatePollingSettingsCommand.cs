// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the switch and the interval of the automatic reading; the timer picks them up at its next check, without a restart.
/// </summary>
/// <param name="Input">Validated switch and interval</param>
public sealed record UpdatePollingSettingsCommand(PollingSettingsInput Input) : IRequest;
