// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the switch of the briefing sentence and the pause of the briefing; the sentence follows from the next distilled note on.
/// </summary>
/// <param name="Input">Validated switch and pause</param>
public sealed record UpdateBriefingSettingsCommand(BriefingSettingsInput Input) : IRequest;
