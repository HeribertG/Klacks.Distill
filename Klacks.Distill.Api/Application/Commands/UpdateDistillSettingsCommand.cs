// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the note language and the daily token budget; they apply from the next pass on.
/// </summary>
/// <param name="Input">Validated language code and budget</param>
public sealed record UpdateDistillSettingsCommand(DistillSettingsInput Input) : IRequest;
