// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Services;

internal enum DistillStep
{
    Distilled,
    AttemptUsed,
    AttemptsExhausted,
    BudgetUsedUp,
    ProviderUnavailable,
}
