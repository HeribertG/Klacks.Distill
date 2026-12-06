// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Commands;

/// <summary>
/// Stores the note language and the daily token budget; they apply from the next pass on. A session restricted to the recovery way
/// may not raise the budget (<see cref="Domain.Services.DailyTokenBudgetRules"/>); then nothing is stored.
/// </summary>
/// <param name="Input">Validated language code and budget</param>
/// <param name="RecoveryRestricted">Whether the session of the request is restricted to the recovery way (true without a session)</param>
public sealed record UpdateDistillSettingsCommand(DistillSettingsInput Input, bool RecoveryRestricted) : IRequest<UpdateDistillSettingsResult>;
