// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Enums;

public enum WebSearchAvailability
{
    NotAvailable = 0,
    Done = 1,
    SkippedBudget = 2,
    NotConfigured = 3,
    Failed = 4,
}
