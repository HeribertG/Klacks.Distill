// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Assistant.Greeting;

/// <summary>
/// Why a full greeting is a template although the owner allowed the model: no usable default model, the daily budget would not hold
/// the call (or the usage cannot be stored), the call ran into its time limit, the call failed or the model wrote nothing usable, the
/// answer broke a rule of the validator, or the daily limit of model calls was reached. Not set when the owner chose the template.
/// </summary>
public enum StartGreetingFallbackReason
{
    NoModel,
    BudgetUsedUp,
    Timeout,
    Failed,
    Rejected,
    DayLimit,
}
